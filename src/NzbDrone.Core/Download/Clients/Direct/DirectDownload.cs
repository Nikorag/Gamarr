using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using FluentValidation.Results;
using NLog;
using NzbDrone.Common.Disk;
using NzbDrone.Core.Configuration;
using NzbDrone.Core.Indexers;
using NzbDrone.Core.Localization;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.RemotePathMappings;

namespace NzbDrone.Core.Download.Clients.Direct
{
    // STUB: the download client for Direct releases (from the Direct indexer). Every method only writes to the
    // console; fill them in to fetch files from your own source.
    //
    // How Gamarr uses a download client:
    // - Download is called on a grab and returns an id for the download.
    // - GetItems is polled about once a minute and reports every download with that id: its status, sizes and,
    //   once Completed, OutputPath (the file or folder in DownloadFolder). Gamarr imports completed items.
    // - RemoveItem is called after import when "Remove Completed" is on, or when a download is removed from the
    //   queue.
    public class DirectDownload : DownloadClientBase<DirectDownloadSettings>
    {
        public const string Category = "gamarr";

        public DirectDownload(IConfigService configService,
                              IDiskProvider diskProvider,
                              IRemotePathMappingService remotePathMappingService,
                              Logger logger,
                              ILocalizationService localizationService)
            : base(configService, diskProvider, remotePathMappingService, logger, localizationService)
        {
        }

        public override string Name => "Direct Download (stub)";
        public override DownloadProtocol Protocol => DownloadProtocol.Direct;

        // remoteGame.Release.DownloadUrl is what the Direct indexer put there; remoteGame.Release.Title its name.
        public override Task<string> Download(RemoteGame remoteGame, IIndexer indexer)
        {
            var id = Guid.NewGuid().ToString("N");

            Console.WriteLine($"[DirectDownload] Download '{remoteGame.Release.Title}' from '{remoteGame.Release.DownloadUrl}' to '{Settings.DownloadFolder}' as {id}");

            return Task.FromResult(id);
        }

        // Report each download as a DownloadClientItem: DownloadClientInfo = DownloadClientItemClientInfo
        // .FromDownloadClient(this, false), DownloadId (the id Download returned), Category, Title, TotalSize,
        // RemainingSize, Status (Queued, Downloading, Completed, Failed...), OutputPath and CanMoveFiles.
        public override IEnumerable<DownloadClientItem> GetItems()
        {
            Console.WriteLine($"[DirectDownload] GetItems in '{Settings.DownloadFolder}'");

            return Array.Empty<DownloadClientItem>();
        }

        public override void RemoveItem(DownloadClientItem item, bool deleteData)
        {
            Console.WriteLine($"[DirectDownload] RemoveItem '{item.Title}' ({item.DownloadId}), deleteData: {deleteData}");
        }

        public override DownloadClientInfo GetStatus()
        {
            Console.WriteLine("[DirectDownload] GetStatus");

            return new DownloadClientInfo
            {
                IsLocalhost = true,
                OutputRootFolders = new List<OsPath> { new(Settings.DownloadFolder) }
            };
        }

        // Settings > Download Clients > Test. Add a failure to report a problem.
        protected override void Test(List<ValidationFailure> failures)
        {
            Console.WriteLine($"[DirectDownload] Test '{Settings.DownloadFolder}'");
        }
    }
}
