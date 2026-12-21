using System.Collections.Generic;
using System.Linq;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Mvc;
using NLog;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.Configuration;
using NzbDrone.Core.Datastore;
using NzbDrone.Core.DecisionEngine;
using NzbDrone.Core.Download;
using NzbDrone.Core.Indexers;
using NzbDrone.Core.Parser.Model;
using Sonarr.Http;
using Sonarr.Http.REST;

namespace Gamarr.Api.V1.Releases
{
    // Lets other tools hand Gamarr a release. It goes through the same matching and decisions as an RSS release,
    // so an ambiguous or low-confidence match is rejected rather than grabbed.
    [V1ApiController("release/push")]
    public class ReleasePushController : RestController<ReleaseResource>
    {
        private static readonly object PushLock = new();

        private readonly IMakeDownloadDecision _downloadDecisionMaker;
        private readonly IProcessDownloadDecisions _downloadDecisionProcessor;
        private readonly IIndexerFactory _indexerFactory;
        private readonly IDownloadClientFactory _downloadClientFactory;
        private readonly IConfigService _configService;
        private readonly Logger _logger;

        public ReleasePushController(IMakeDownloadDecision downloadDecisionMaker,
                                     IProcessDownloadDecisions downloadDecisionProcessor,
                                     IIndexerFactory indexerFactory,
                                     IDownloadClientFactory downloadClientFactory,
                                     IConfigService configService,
                                     Logger logger)
        {
            _downloadDecisionMaker = downloadDecisionMaker;
            _downloadDecisionProcessor = downloadDecisionProcessor;
            _indexerFactory = indexerFactory;
            _downloadClientFactory = downloadClientFactory;
            _configService = configService;
            _logger = logger;

            PostValidator.RuleFor(s => s.Title).NotEmpty();
            PostValidator.RuleFor(s => s.DownloadUrl).NotEmpty().When(s => s.MagnetUrl.IsNullOrWhiteSpace());
            PostValidator.RuleFor(s => s.MagnetUrl).NotEmpty().When(s => s.DownloadUrl.IsNullOrWhiteSpace());
            PostValidator.RuleFor(s => s.Protocol).NotEmpty();
            PostValidator.RuleFor(s => s.PublishDate).NotEmpty();
        }

        [NonAction]
        public override ActionResult<ReleaseResource> GetResourceByIdWithErrorHandler(int id)
        {
            return base.GetResourceByIdWithErrorHandler(id);
        }

        protected override ReleaseResource GetResourceById(int id)
        {
            throw new System.NotImplementedException();
        }

        [HttpPost]
        [Consumes("application/json")]
        public ActionResult<List<ReleaseResource>> Create([FromBody] ReleaseResource release)
        {
            _logger.Info("Release pushed: {0} - {1}", release.Title, release.DownloadUrl ?? release.MagnetUrl);

            ValidateResource(release);

            var info = release.ToModel();
            info.Guid = "PUSH-" + (info.DownloadUrl ?? release.MagnetUrl);

            ResolveIndexer(info);

            var downloadClientId = ResolveDownloadClientId(release);

            DownloadDecision decision;

            lock (PushLock)
            {
                decision = _downloadDecisionMaker.GetRssDecision(new List<ReleaseInfo> { info }, true).FirstOrDefault();
                _downloadDecisionProcessor.ProcessDecision(decision, downloadClientId).GetAwaiter().GetResult();
            }

            if (decision?.RemoteGame.ParsedRelease == null)
            {
                throw new ValidationException(new List<ValidationFailure> { new("Title", "Unable to parse", release.Title) });
            }

            return new List<ReleaseResource> { decision.ToResource(_configService.MatchConfidenceThreshold) };
        }

        private void ResolveIndexer(ReleaseInfo release)
        {
            if (release.IndexerId == 0 && release.Indexer.IsNotNullOrWhiteSpace())
            {
                var indexer = _indexerFactory.All().FirstOrDefault(v => v.Name.EqualsIgnoreCase(release.Indexer));

                if (indexer != null)
                {
                    release.IndexerId = indexer.Id;
                }
            }
            else if (release.IndexerId != 0 && release.Indexer.IsNullOrWhiteSpace())
            {
                try
                {
                    release.Indexer = _indexerFactory.Get(release.IndexerId).Name;
                }
                catch (ModelNotFoundException)
                {
                    _logger.Debug("Pushed release {0} names unknown indexer {1}", release.Title, release.IndexerId);
                    release.IndexerId = 0;
                }
            }
        }

        private int? ResolveDownloadClientId(ReleaseResource release)
        {
            if (release.DownloadClientId.GetValueOrDefault() == 0 && release.DownloadClient.IsNotNullOrWhiteSpace())
            {
                var downloadClient = _downloadClientFactory.All().FirstOrDefault(v => v.Name.EqualsIgnoreCase(release.DownloadClient));

                if (downloadClient != null)
                {
                    return downloadClient.Id;
                }
            }

            return release.DownloadClientId;
        }
    }
}
