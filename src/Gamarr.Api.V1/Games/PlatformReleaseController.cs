using System.Collections.Generic;
using System.Linq;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using NzbDrone.Core.Datastore.Events;
using NzbDrone.Core.Games;
using NzbDrone.Core.Messaging.Events;
using NzbDrone.Core.Validation;
using NzbDrone.Core.Validation.Paths;
using NzbDrone.SignalR;
using Sonarr.Http;
using Sonarr.Http.REST;
using Sonarr.Http.REST.Attributes;

namespace Gamarr.Api.V1.Games
{
    [V1ApiController("platformrelease")]
    public class PlatformReleaseController : RestControllerWithSignalR<PlatformReleaseResource, PlatformRelease>,
                                             IHandle<PlatformReleaseUpdatedEvent>
    {
        private readonly IPlatformReleaseService _platformReleaseService;
        private readonly IGameResourceBuilder _resourceBuilder;

        public PlatformReleaseController(IBroadcastSignalRMessage signalRBroadcaster,
                                         IPlatformReleaseService platformReleaseService,
                                         IGameResourceBuilder resourceBuilder,
                                         QualityProfileExistsValidator qualityProfileExistsValidator,
                                         RootFolderExistsValidator rootFolderExistsValidator)
            : base(signalRBroadcaster)
        {
            _platformReleaseService = platformReleaseService;
            _resourceBuilder = resourceBuilder;

            SharedValidator.RuleFor(r => r.QualityProfileId).ValidId().SetValidator(qualityProfileExistsValidator);
            SharedValidator.RuleFor(r => r.RootFolderPath).NotEmpty().IsValidPath().SetValidator(rootFolderExistsValidator);
        }

        [HttpGet]
        [Produces("application/json")]
        public List<PlatformReleaseResource> GetPlatformReleases(int? gameId = null)
        {
            var releases = gameId.HasValue ? _platformReleaseService.GetByGameId(gameId.Value) : _platformReleaseService.GetAll();

            return releases.Select(_resourceBuilder.Build).ToList();
        }

        protected override PlatformReleaseResource GetResourceById(int id)
        {
            return _resourceBuilder.Build(_platformReleaseService.Get(id));
        }

        [RestPutById]
        [Consumes("application/json")]
        [Produces("application/json")]
        public ActionResult<PlatformReleaseResource> UpdatePlatformRelease([FromBody] PlatformReleaseResource resource)
        {
            var release = _platformReleaseService.Get(resource.Id);
            var edition = string.IsNullOrWhiteSpace(resource.Edition) ? null : resource.Edition.Trim();
            var clash = _platformReleaseService.Find(release.GameId, release.PlatformId, edition);

            if (clash != null && clash.Id != release.Id)
            {
                throw new ValidationException(new[] { new FluentValidation.Results.ValidationFailure("Edition", "This game already has that edition on this platform") });
            }

            resource.ApplyTo(release);
            _platformReleaseService.Update(release);

            return Accepted(release.Id);
        }

        [HttpPut("monitor")]
        [Consumes("application/json")]
        public IActionResult SetMonitored([FromBody] PlatformReleaseMonitorResource resource)
        {
            _platformReleaseService.SetMonitored(resource.Ids ?? new List<int>(), resource.Monitored);

            return Accepted();
        }

        [RestDeleteById]
        public void DeletePlatformRelease(int id, bool deleteFiles = false)
        {
            _platformReleaseService.Delete(id, deleteFiles);
        }

        [NonAction]
        public void Handle(PlatformReleaseUpdatedEvent message) => BroadcastResourceChange(ModelAction.Updated, message.PlatformRelease.Id);
    }
}
