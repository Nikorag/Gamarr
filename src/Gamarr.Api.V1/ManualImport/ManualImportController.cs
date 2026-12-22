using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using NzbDrone.Core.Games;
using NzbDrone.Core.Games.Import;
using NzbDrone.Core.Messaging.Commands;
using Sonarr.Http;

namespace Gamarr.Api.V1.ManualImport
{
    public class ManualImportResource
    {
        public string SourcePath { get; set; }
        public string DownloadId { get; set; }
        public string Title { get; set; }
        public int? PlatformReleaseId { get; set; }
        public int? GameId { get; set; }
        public string PlatformId { get; set; }
        public List<ManualImportSetResource> Sets { get; set; }
        public List<string> Problems { get; set; }
        public List<string> IgnoredFiles { get; set; }
    }

    public class ManualImportSetResource
    {
        public string Name { get; set; }
        public string Title { get; set; }
        public string RelativePath { get; set; }
        public string FromArchive { get; set; }
        public long Size { get; set; }
        public int FileCount { get; set; }
        public int Discs { get; set; }
        public List<Region> Regions { get; set; }
        public bool MatchesGame { get; set; }
        public string ImportsAs { get; set; }
        public List<string> Problems { get; set; }
        public List<string> Replaces { get; set; }
    }

    public class ManualImportRequestResource
    {
        public string DownloadId { get; set; }
        public string SourcePath { get; set; }
        public int PlatformReleaseId { get; set; }
        public int? ComponentId { get; set; }
        public List<string> SetNames { get; set; }
        public ImportTransfer Transfer { get; set; }
    }

    // Lists what a queued download or a folder holds for a chosen platform release, and starts its import.
    [V1ApiController("manualimport")]
    public class ManualImportController : Controller
    {
        private readonly IManualImportService _manualImportService;
        private readonly IManageCommandQueue _commandQueueManager;

        public ManualImportController(IManualImportService manualImportService, IManageCommandQueue commandQueueManager)
        {
            _manualImportService = manualImportService;
            _commandQueueManager = commandQueueManager;
        }

        [HttpGet]
        [Produces("application/json")]
        public ManualImportResource Get(string downloadId, string folder, int? platformReleaseId)
        {
            var source = _manualImportService.GetSource(downloadId, folder, platformReleaseId);

            return new ManualImportResource
            {
                SourcePath = source.SourcePath,
                DownloadId = source.DownloadId,
                Title = source.Title,
                PlatformReleaseId = source.PlatformRelease?.Id,
                GameId = source.PlatformRelease?.GameId,
                PlatformId = source.PlatformRelease?.PlatformId,
                Sets = source.Preview?.Sets.Select(s => new ManualImportSetResource
                {
                    Name = s.Set.Name,
                    Title = s.Title,
                    RelativePath = s.Set.RelativePath,
                    FromArchive = s.FromArchive,
                    Size = s.Set.Parts.Sum(p => p.Size),
                    FileCount = s.Set.Parts.Count,
                    Discs = s.Set.Parts.Where(p => p.DiscNumber > 0).Select(p => p.DiscNumber).Distinct().Count(),
                    Regions = s.Set.Regions,
                    MatchesGame = s.MatchesGame,
                    ImportsAs = s.ImportsAs,
                    Problems = s.Problems,
                    Replaces = s.Replaces
                }).ToList() ?? new List<ManualImportSetResource>(),
                Problems = source.Preview?.Problems ?? new List<string>(),
                IgnoredFiles = source.Preview?.IgnoredFiles ?? new List<string>()
            };
        }

        [HttpPost]
        [Consumes("application/json")]
        public ActionResult<object> Import([FromBody] ManualImportRequestResource request)
        {
            var importCommand = new ManualImportCommand
            {
                DownloadId = request.DownloadId,
                SourcePath = request.SourcePath,
                PlatformReleaseId = request.PlatformReleaseId,
                ComponentId = request.ComponentId,
                SetNames = request.SetNames ?? new List<string>(),
                Transfer = request.Transfer
            };

            var command = _commandQueueManager.Push(importCommand, trigger: CommandTrigger.Manual);

            return Accepted(new { commandId = command.Id });
        }
    }
}
