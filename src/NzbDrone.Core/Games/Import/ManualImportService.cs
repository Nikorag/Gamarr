using System.Collections.Generic;
using System.Linq;
using System.Net;
using NLog;
using NzbDrone.Common.Exceptions;
using NzbDrone.Common.Extensions;
using NzbDrone.Common.Instrumentation.Extensions;
using NzbDrone.Core.Download.TrackedDownloads;
using NzbDrone.Core.Exceptions;
using NzbDrone.Core.Games.Components;
using NzbDrone.Core.Games.Releases;
using NzbDrone.Core.Messaging.Commands;
using NzbDrone.Core.Messaging.Events;
using NzbDrone.Core.Platforms;

namespace NzbDrone.Core.Games.Import
{
    // Imports a download (or any folder) that a person points at a platform release: downloads Gamarr would not
    // import on its own, games other applications downloaded, or copies the automatic import skipped.
    public class ManualImportCommand : Command
    {
        public ManualImportCommand()
        {
            SetNames = new List<string>();
        }

        public string DownloadId { get; set; }
        public string SourcePath { get; set; }
        public int PlatformReleaseId { get; set; }

        // Import the sets as this component (the base game or a DLC); null reads it from the names.
        public int? ComponentId { get; set; }
        public List<string> SetNames { get; set; }
        public ImportTransfer Transfer { get; set; }

        public override bool SendUpdatesToClient => true;
        public override bool RequiresDiskAccess => true;

        // Set by the import, so the command list says what was and wasn't imported.
        public string ImportSummary { get; set; }
        public override string CompletionMessage => ImportSummary;
    }

    public class ManualImportSource
    {
        public string SourcePath { get; set; }
        public string DownloadId { get; set; }
        public string Title { get; set; }

        // The platform release the download was grabbed or matched for, when known.
        public PlatformRelease PlatformRelease { get; set; }
        public ImportPreview Preview { get; set; }
    }

    public interface IManualImportService
    {
        ManualImportSource GetSource(string downloadId, string folder, int? platformReleaseId);
    }

    public class ManualImportService : IManualImportService, IExecute<ManualImportCommand>
    {
        private readonly IGameImportService _importService;
        private readonly ITrackedDownloadService _trackedDownloadService;
        private readonly IPlatformReleaseService _platformReleaseService;
        private readonly IGameService _gameService;
        private readonly IGameFileRepository _gameFileRepository;
        private readonly IGameReleaseParser _releaseParser;
        private readonly IGameComponentService _componentService;
        private readonly IGameComponentResolver _componentResolver;
        private readonly IPlatformRegistry _platformRegistry;
        private readonly IEventAggregator _eventAggregator;
        private readonly Logger _logger;

        public ManualImportService(IGameImportService importService,
                                   ITrackedDownloadService trackedDownloadService,
                                   IPlatformReleaseService platformReleaseService,
                                   IGameService gameService,
                                   IGameFileRepository gameFileRepository,
                                   IGameReleaseParser releaseParser,
                                   IGameComponentService componentService,
                                   IGameComponentResolver componentResolver,
                                   IPlatformRegistry platformRegistry,
                                   IEventAggregator eventAggregator,
                                   Logger logger)
        {
            _importService = importService;
            _trackedDownloadService = trackedDownloadService;
            _platformReleaseService = platformReleaseService;
            _gameService = gameService;
            _gameFileRepository = gameFileRepository;
            _releaseParser = releaseParser;
            _componentService = componentService;
            _componentResolver = componentResolver;
            _platformRegistry = platformRegistry;
            _eventAggregator = eventAggregator;
            _logger = logger;
        }

        public ManualImportSource GetSource(string downloadId, string folder, int? platformReleaseId)
        {
            var source = new ManualImportSource();

            if (downloadId.IsNotNullOrWhiteSpace())
            {
                var trackedDownload = _trackedDownloadService.Find(downloadId) ??
                                      throw new NzbDroneClientException(HttpStatusCode.NotFound, "Download {0} is not in the queue", downloadId);

                source.DownloadId = downloadId;
                source.Title = trackedDownload.DownloadItem.Title;
                source.SourcePath = (trackedDownload.ImportItem ?? trackedDownload.DownloadItem).OutputPath.FullPath;
                source.PlatformRelease = trackedDownload.RemoteGame?.PlatformRelease;
            }
            else if (folder.IsNotNullOrWhiteSpace())
            {
                source.SourcePath = folder;
                source.Title = System.IO.Path.GetFileName(folder.TrimEnd('/', '\\'));
            }
            else
            {
                throw new NzbDroneClientException(HttpStatusCode.BadRequest, "Give a download id or a folder");
            }

            if (platformReleaseId.HasValue)
            {
                source.PlatformRelease = _platformReleaseService.Get(platformReleaseId.Value);
            }

            if (source.SourcePath.IsNullOrWhiteSpace())
            {
                throw new NzbDroneClientException(HttpStatusCode.BadRequest, "The download client hasn't reported where {0} is", source.Title);
            }

            // Which files are games depends on the platform, so the files are only listed once one is chosen.
            if (source.PlatformRelease != null)
            {
                var platform = _platformRegistry.Find(source.PlatformRelease.PlatformId);
                var game = _gameService.GetGame(source.PlatformRelease.GameId);

                source.Preview = _importService.Preview(source.SourcePath, platform, game);

                // The same rule the import applies, so the person sees what an import would remove.
                var existing = _gameFileRepository.GetByPlatformReleaseId(source.PlatformRelease.Id);

                foreach (var set in source.Preview.Sets)
                {
                    var parsed = _releaseParser.Parse(set.Set.Name);
                    var resolved = _componentResolver.Resolve(parsed, null, game, source.PlatformRelease);
                    var component = resolved.Component;

                    if (component == null)
                    {
                        set.ImportsAs = resolved.Problem;
                        continue;
                    }

                    // A DLC or update of this game is named for the DLC or the update, not only the game.
                    set.MatchesGame |= !component.IsBase;
                    set.ImportsAs = Describe(component);
                    set.Replaces = GameVariants.CompetingFiles(source.PlatformRelease, parsed, existing.Where(component.Holds))
                        .Select(f => System.IO.Path.GetFileName(f.RelativePath))
                        .ToList();
                }
            }

            return source;
        }

        private GameComponent ChosenComponent(ManualImportCommand message, PlatformRelease release)
        {
            if (!message.ComponentId.HasValue)
            {
                return null;
            }

            var component = _componentService.GetByPlatformReleaseId(release.Id).FirstOrDefault(c => c.Id == message.ComponentId.Value);

            return component ?? throw new NzbDroneClientException(HttpStatusCode.BadRequest, "Component {0} is not part of {1}", message.ComponentId.Value, release);
        }

        private static string Describe(GameComponent component)
        {
            return component.Type switch
            {
                GameComponentType.Update => $"Update {component.Key}",
                GameComponentType.Dlc => $"DLC: {component.Title}",
                _ => "Base game"
            };
        }

        public void Execute(ManualImportCommand message)
        {
            var release = _platformReleaseService.Get(message.PlatformReleaseId);
            var game = _gameService.GetGame(release.GameId);
            var trackedDownload = message.DownloadId.IsNotNullOrWhiteSpace() ? _trackedDownloadService.Find(message.DownloadId) : null;
            var sourcePath = message.SourcePath;

            if (trackedDownload != null && sourcePath.IsNullOrWhiteSpace())
            {
                sourcePath = (trackedDownload.ImportItem ?? trackedDownload.DownloadItem).OutputPath.FullPath;
            }

            var result = _importService.Import(new ImportRequest
            {
                SourcePath = sourcePath,
                PlatformRelease = release,
                Game = game,

                // The grab's details (quality, release name) only apply when the person kept the grabbed release.
                RemoteGame = trackedDownload?.RemoteGame?.PlatformRelease?.Id == release.Id ? trackedDownload.RemoteGame : null,
                Component = ChosenComponent(message, release),
                DownloadItem = trackedDownload?.ImportItem ?? trackedDownload?.DownloadItem,
                DownloadId = trackedDownload?.DownloadItem.DownloadId,
                Transfer = message.Transfer,
                SetNames = message.SetNames,
                IsManual = true
            });

            if (trackedDownload != null && result.Imported.Any())
            {
                trackedDownload.State = TrackedDownloadState.Imported;

                _eventAggregator.PublishEvent(new DownloadImportedEvent
                {
                    Game = game,
                    PlatformRelease = release,
                    ImportedFiles = result.Imported,
                    DownloadClientInfo = trackedDownload.DownloadItem.DownloadClientInfo,
                    DownloadId = trackedDownload.DownloadItem.DownloadId,
                    SourceTitle = trackedDownload.DownloadItem.Title
                });
            }

            if (result.Imported.Empty())
            {
                throw new GameImportException(string.Join("; ", result.Problems));
            }

            var summary = $"Imported {result.Imported.Count} {(result.Imported.Count == 1 ? "copy" : "copies")} of {game.Title}";

            if (result.Problems.Any())
            {
                _logger.Warn("{0}; not imported: {1}", summary, string.Join("; ", result.Problems));
                message.ImportSummary = $"{summary}. Not imported: {string.Join("; ", result.Problems)}";
            }
            else
            {
                _logger.ProgressInfo(summary);
                message.ImportSummary = summary;
            }
        }
    }

    public class GameImportException : NzbDroneException
    {
        public GameImportException(string message)
            : base(message)
        {
        }
    }
}
