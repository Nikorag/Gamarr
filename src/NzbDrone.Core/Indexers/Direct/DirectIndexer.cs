using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using FluentValidation.Results;
using NLog;
using NzbDrone.Common.Http;
using NzbDrone.Core.Configuration;
using NzbDrone.Core.IndexerSearch.Definitions;
using NzbDrone.Core.Localization;
using NzbDrone.Core.Parser.Model;

namespace NzbDrone.Core.Indexers.Direct
{
    // STUB: an indexer for sources the Direct download client fetches from. Every method only writes to the
    // console and returns nothing found; fill them in to search your own source.
    //
    // A result should be a ReleaseInfo with Title (the name Gamarr parses and matches), DownloadUrl (what the
    // Direct download client is handed), Size, PublishDate and a unique Guid. CleanupReleases sets the indexer
    // and the Direct protocol.
    public class DirectIndexer : IndexerBase<DirectIndexerSettings>
    {
        public DirectIndexer(IIndexerStatusService indexerStatusService, IConfigService configService, Logger logger, ILocalizationService localizationService)
            : base(indexerStatusService, configService, logger, localizationService)
        {
        }

        public override string Name => "Direct (stub)";
        public override DownloadProtocol Protocol => DownloadProtocol.Direct;
        public override bool SupportsRss => true;
        public override bool SupportsSearch => true;

        // RSS sync: the newest items at the source.
        public override Task<IList<ReleaseInfo>> FetchRecent()
        {
            Console.WriteLine($"[DirectIndexer] FetchRecent from '{Settings.BaseUrl}'");

            return Task.FromResult(CleanupReleases(new List<ReleaseInfo>()));
        }

        // A search for one platform release. searchCriteria.Queries holds the search terms, most specific first;
        // searchCriteria.Platform, Game, PlatformRelease and ComponentType say what is wanted.
        public override Task<IList<ReleaseInfo>> Fetch(GameSearchCriteria searchCriteria)
        {
            Console.WriteLine($"[DirectIndexer] Search {searchCriteria} at '{Settings.BaseUrl}'");

            return Task.FromResult(CleanupReleases(new List<ReleaseInfo>()));
        }

        // Only used by Usenet and torrent clients to fetch an .nzb or .torrent; the Direct client gets the
        // release's DownloadUrl itself.
        public override HttpRequest GetDownloadRequest(string link)
        {
            Console.WriteLine($"[DirectIndexer] GetDownloadRequest '{link}'");

            return new HttpRequest(link);
        }

        // Settings > Indexers > Test. Add a failure to report a problem.
        protected override Task Test(List<ValidationFailure> failures)
        {
            Console.WriteLine($"[DirectIndexer] Test '{Settings.BaseUrl}'");

            return Task.CompletedTask;
        }
    }
}
