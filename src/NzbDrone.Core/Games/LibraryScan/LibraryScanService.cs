using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using NLog;
using NzbDrone.Common.Cache;
using NzbDrone.Common.Disk;
using NzbDrone.Common.Extensions;
using NzbDrone.Common.Instrumentation.Extensions;
using NzbDrone.Core.Exceptions;
using NzbDrone.Core.GameMetadata;
using NzbDrone.Core.Games.Commands;
using NzbDrone.Core.Messaging.Commands;
using NzbDrone.Core.Platforms;
using NzbDrone.Core.Profiles.Qualities;
using NzbDrone.Core.RootFolders;

namespace NzbDrone.Core.Games.LibraryScan
{
    public interface ILibraryScanService
    {
        LibraryScanReport Scan(string rootFolderPath);
        LibraryScanReport GetReport(string rootFolderPath);
    }

    // Finds games already on disk under a root folder laid out as <root>/<platform>/<game>, as EmuDeck,
    // RetroArch and most ROM collections are (RomM's <root>/roms/<platform> and <root>/<platform>/roms too).
    // A scan only reads and matches; nothing is added until the person imports the candidates they choose.
    public class LibraryScanService : ILibraryScanService, IExecute<LibraryScanCommand>, IExecute<LibraryImportCommand>
    {
        private const int MaxSuggestions = 5;

        private static readonly HashSet<string> PlaylistExtensions = new(StringComparer.OrdinalIgnoreCase) { ".m3u" };
        private static readonly HashSet<string> CueExtensions = new(StringComparer.OrdinalIgnoreCase) { ".cue", ".gdi", ".ccd" };
        private static readonly HashSet<string> DiscImageExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".iso", ".chd", ".cso", ".rvz", ".gcz", ".wbfs", ".wia", ".pbp", ".img", ".bin", ".ecm", ".mdf", ".nrg", ".cdi"
        };

        private static readonly HashSet<string> TrackExtensions = new(StringComparer.OrdinalIgnoreCase) { ".bin", ".raw", ".wav", ".img", ".sub" };

        // Folders that frontends and emulators keep beside ROMs; never games.
        private static readonly HashSet<string> IgnoredFolders = new(StringComparer.OrdinalIgnoreCase)
        {
            "media", "images", "videos", "manuals", "screenshots", "covers", "boxart", "snap", "snaps", "titles",
            "saves", "states", "savestates", "bios", "cheats", "downloaded_images", "downloaded_media", "@eadir", "#recycle"
        };

        private readonly IDiskProvider _diskProvider;
        private readonly IPlatformRegistry _platformRegistry;
        private readonly IGameLookupService _lookupService;
        private readonly IGameMetadataSourceFactory _sourceFactory;
        private readonly IGameService _gameService;
        private readonly IPlatformReleaseService _platformReleaseService;
        private readonly IGameFileRepository _gameFileRepository;
        private readonly IAddGameService _addGameService;
        private readonly IRootFolderService _rootFolderService;
        private readonly IQualityProfileService _qualityProfileService;
        private readonly IManageCommandQueue _commandQueueManager;
        private readonly ICached<LibraryScanReport> _reports;
        private readonly Logger _logger;

        public LibraryScanService(IDiskProvider diskProvider,
                                  IPlatformRegistry platformRegistry,
                                  IGameLookupService lookupService,
                                  IGameMetadataSourceFactory sourceFactory,
                                  IGameService gameService,
                                  IPlatformReleaseService platformReleaseService,
                                  IGameFileRepository gameFileRepository,
                                  IAddGameService addGameService,
                                  IRootFolderService rootFolderService,
                                  IQualityProfileService qualityProfileService,
                                  IManageCommandQueue commandQueueManager,
                                  ICacheManager cacheManager,
                                  Logger logger)
        {
            _diskProvider = diskProvider;
            _platformRegistry = platformRegistry;
            _lookupService = lookupService;
            _sourceFactory = sourceFactory;
            _gameService = gameService;
            _platformReleaseService = platformReleaseService;
            _gameFileRepository = gameFileRepository;
            _addGameService = addGameService;
            _rootFolderService = rootFolderService;
            _qualityProfileService = qualityProfileService;
            _commandQueueManager = commandQueueManager;
            _reports = cacheManager.GetCache<LibraryScanReport>(GetType(), "reports");
            _logger = logger;
        }

        public LibraryScanReport GetReport(string rootFolderPath)
        {
            return rootFolderPath.IsNullOrWhiteSpace() ? null : _reports.Find(ReportKey(rootFolderPath));
        }

        public LibraryScanReport Scan(string rootFolderPath)
        {
            var rootFolder = GetRootFolder(rootFolderPath);

            if (_sourceFactory.SearchEnabled().Empty())
            {
                throw new GameMetadataException("No metadata source is enabled for search. Add one under Settings > Metadata Sources.");
            }

            var report = new LibraryScanReport { RootFolderPath = rootFolder, Scanned = DateTime.UtcNow };
            var library = new LibraryIndex(_gameService.GetAllGames(), _platformReleaseService.GetAll(), _gameFileRepository.All().ToList());
            var platformFolders = FindPlatformFolders(rootFolder, report);

            foreach (var (platform, folder) in platformFolders)
            {
                _logger.ProgressInfo("Scanning {0} in {1}", platform.Name, folder);

                foreach (var candidate in FindCandidates(platform, folder))
                {
                    Match(candidate, library);
                    report.Candidates.Add(candidate);
                }
            }

            _reports.Set(ReportKey(rootFolder), report);

            _logger.ProgressInfo("Library scan of {0} found {1} games on {2} platforms: {3} matched, {4} need a choice, {5} already in the library",
                rootFolder,
                report.Candidates.Count,
                platformFolders.Count,
                report.Candidates.Count(c => c.Status == LibraryScanCandidateStatus.Matched),
                report.Candidates.Count(c => c.Status is LibraryScanCandidateStatus.Ambiguous or LibraryScanCandidateStatus.Unmatched),
                report.Candidates.Count(c => c.Status == LibraryScanCandidateStatus.AlreadyInLibrary));

            return report;
        }

        public void Execute(LibraryScanCommand message)
        {
            Scan(message.RootFolderPath);
        }

        public void Execute(LibraryImportCommand message)
        {
            var rootFolder = GetRootFolder(message.RootFolderPath);
            var report = GetReport(rootFolder) ?? throw new NzbDroneClientException(HttpStatusCode.BadRequest, "Scan {0} before importing from it", rootFolder);

            if (!_qualityProfileService.Exists(message.QualityProfileId))
            {
                throw new NzbDroneClientException(HttpStatusCode.BadRequest, "Quality profile {0} does not exist", message.QualityProfileId);
            }

            var addedGameIds = new List<int>();
            var imported = 0;

            foreach (var item in message.Items)
            {
                var candidate = report.Find(item.CandidateId);

                if (candidate == null)
                {
                    _logger.Warn("Library scan candidate {0} is not in the last scan of {1}; skipped", item.CandidateId, rootFolder);
                    continue;
                }

                if (candidate.Status is LibraryScanCandidateStatus.AlreadyInLibrary or LibraryScanCandidateStatus.Imported)
                {
                    continue;
                }

                try
                {
                    var gameId = Import(candidate, item, message, rootFolder);
                    addedGameIds.Add(gameId);
                    imported++;
                }
                catch (Exception ex) when (ex is NzbDroneClientException or GameMetadataException)
                {
                    _logger.Warn("Could not import {0} ({1}): {2}", candidate.Title, candidate.PlatformId, ex.Message);
                    candidate.Status = LibraryScanCandidateStatus.ImportFailed;
                    candidate.Message = ex.Message;
                }
            }

            _reports.Set(ReportKey(rootFolder), report);

            if (addedGameIds.Any())
            {
                _commandQueueManager.Push(new RefreshGameCommand(addedGameIds.Distinct().ToList()));
            }

            _logger.ProgressInfo("Imported {0} of {1} games from {2}", imported, message.Items.Count, rootFolder);
        }

        private int Import(LibraryScanCandidate candidate, LibraryImportItem item, LibraryImportCommand message, string rootFolder)
        {
            var source = item.Source.IsNotNullOrWhiteSpace() ? item.Source : candidate.Match?.Source;
            var sourceId = item.SourceId.IsNotNullOrWhiteSpace() ? item.SourceId : candidate.Match?.SourceId;

            if (source.IsNullOrWhiteSpace() || sourceId.IsNullOrWhiteSpace())
            {
                throw new NzbDroneClientException(HttpStatusCode.BadRequest, "Choose a match for {0} before importing it", candidate.Title);
            }

            var release = FindExistingRelease(source, sourceId, candidate.PlatformId);

            if (release == null)
            {
                var result = _addGameService.AddGame(new AddGameOptions
                {
                    Source = source,
                    SourceId = sourceId,
                    Platforms = new List<AddPlatformReleaseOptions> { new() { PlatformId = candidate.PlatformId } },
                    Monitored = message.Monitored,
                    QualityProfileId = message.QualityProfileId,
                    RootFolderPath = rootFolder,
                    VariantMonitoring = message.VariantMonitoring,
                    PreferredRegions = message.PreferredRegions.Any() ? message.PreferredRegions : new List<Region> { Region.Usa, Region.Europe, Region.World, Region.Japan }
                });

                release = result.PlatformReleases.Single();
            }
            else if (release.Path.IsNotNullOrWhiteSpace() && !release.Path.PathEquals(candidate.Path))
            {
                throw new NzbDroneClientException(HttpStatusCode.Conflict, "{0} is already in the library on {1}, in {2}", candidate.Title, candidate.PlatformId, release.Path);
            }

            release.Path = candidate.Path;
            _platformReleaseService.Update(release);

            var existingPaths = _gameFileRepository.GetByPlatformReleaseId(release.Id).Select(f => f.RelativePath).ToHashSet(StringComparer.OrdinalIgnoreCase);

            foreach (var fileSet in candidate.FileSets.Where(f => !existingPaths.Contains(f.RelativePath)))
            {
                _gameFileRepository.Insert(new GameFile
                {
                    GameId = release.GameId,
                    PlatformReleaseId = release.Id,
                    RelativePath = fileSet.RelativePath,
                    Parts = fileSet.Parts,
                    Regions = fileSet.Regions,
                    Revision = fileSet.Revision,
                    Flags = fileSet.Flags,
                    ReleaseName = fileSet.Name,
                    OriginalFilePath = Path.Combine(candidate.Path, fileSet.RelativePath),
                    Verification = VerificationStatus.NotChecked,
                    DateAdded = DateTime.UtcNow
                });
            }

            candidate.Status = LibraryScanCandidateStatus.Imported;
            candidate.GameId = release.GameId;
            candidate.Message = null;

            _logger.Info("Imported {0} on {1} from {2} ({3} file sets)", candidate.Title, candidate.PlatformId, candidate.Path, candidate.FileSets.Count);

            return release.GameId;
        }

        private PlatformRelease FindExistingRelease(string source, string sourceId, string platformId)
        {
            var game = _gameService.FindByMetadataId(source, sourceId);

            return game == null ? null : _platformReleaseService.Find(game.Id, platformId, null);
        }

        private string GetRootFolder(string rootFolderPath)
        {
            if (rootFolderPath.IsNullOrWhiteSpace())
            {
                throw new NzbDroneClientException(HttpStatusCode.BadRequest, "Choose a root folder to scan");
            }

            var rootFolder = _rootFolderService.All().FirstOrDefault(r => r.Path.PathEquals(rootFolderPath));

            if (rootFolder == null)
            {
                throw new NzbDroneClientException(HttpStatusCode.BadRequest, "{0} is not a root folder", rootFolderPath);
            }

            if (!_diskProvider.FolderExists(rootFolder.Path))
            {
                throw new NzbDroneClientException(HttpStatusCode.BadRequest, "Root folder {0} does not exist", rootFolder.Path);
            }

            return rootFolder.Path;
        }

        private static string ReportKey(string rootFolderPath) => rootFolderPath.CleanFilePath().ToLowerInvariant();

        private List<(PlatformDefinition Platform, string Folder)> FindPlatformFolders(string rootFolder, LibraryScanReport report)
        {
            var found = new List<(PlatformDefinition, string)>();
            var searchFolders = new List<string> { rootFolder };
            var romsFolder = _diskProvider.GetDirectories(rootFolder).FirstOrDefault(d => Path.GetFileName(d).Equals("roms", StringComparison.OrdinalIgnoreCase));

            if (romsFolder != null)
            {
                searchFolders.Add(romsFolder);
            }

            foreach (var folder in searchFolders.SelectMany(f => _diskProvider.GetDirectories(f)).OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
            {
                var name = Path.GetFileName(folder);

                if ((romsFolder != null && folder.PathEquals(romsFolder)) || IsIgnoredFolder(name))
                {
                    continue;
                }

                var platform = FindPlatform(name);

                if (platform == null)
                {
                    report.UnrecognisedFolders.Add(rootFolder.GetRelativePath(folder));
                    continue;
                }

                // RomM's alternative layout keeps a platform's games in <platform>/roms.
                var nestedRoms = _diskProvider.GetDirectories(folder).FirstOrDefault(d => Path.GetFileName(d).Equals("roms", StringComparison.OrdinalIgnoreCase));

                found.Add((platform, nestedRoms ?? folder));
            }

            return found;
        }

        private PlatformDefinition FindPlatform(string folderName)
        {
            var clean = GameTitleNormalizer.Clean(folderName);

            return _platformRegistry.FindByName(folderName) ??
                   _platformRegistry.All().FirstOrDefault(p => GameTitleNormalizer.Clean(p.EmuDeckFolder) == clean || GameTitleNormalizer.Clean(p.RomMSlug) == clean);
        }

        private static bool IsIgnoredFolder(string name)
        {
            return IgnoredFolders.Contains(name) || name.StartsWith('.') || name.StartsWith('_');
        }

        private List<LibraryScanCandidate> FindCandidates(PlatformDefinition platform, string platformFolder)
        {
            var candidates = new List<LibraryScanCandidate>();

            // A sub-folder is one game: multi-disc sets and games shipped as several files live in their own folder.
            foreach (var gameFolder in _diskProvider.GetDirectories(platformFolder).OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
            {
                if (IsIgnoredFolder(Path.GetFileName(gameFolder)))
                {
                    continue;
                }

                var files = _diskProvider.GetFiles(gameFolder, true).Where(f => IsGameFile(platform, f)).ToList();

                if (files.Empty())
                {
                    continue;
                }

                var parsed = RomFileNameParser.Parse(Path.GetFileName(gameFolder));

                candidates.Add(new LibraryScanCandidate
                {
                    Id = CandidateId(platform, gameFolder),
                    PlatformId = platform.Id,
                    Title = parsed.Title,
                    Path = gameFolder,
                    IsGameFolder = true,
                    FileSets = BuildFileSets(gameFolder, files)
                });
            }

            // Loose files in the platform folder are grouped into games by title.
            var looseFiles = _diskProvider.GetFiles(platformFolder, false).Where(f => IsGameFile(platform, f)).ToList();

            foreach (var group in looseFiles.GroupBy(f => GameTitleNormalizer.Clean(RomFileNameParser.Parse(Path.GetFileNameWithoutExtension(f)).Title)))
            {
                if (group.Key.IsNullOrWhiteSpace())
                {
                    continue;
                }

                var title = RomFileNameParser.Parse(Path.GetFileNameWithoutExtension(group.OrderBy(f => f.Length).First())).Title;

                candidates.Add(new LibraryScanCandidate
                {
                    Id = CandidateId(platform, Path.Combine(platformFolder, group.Key)),
                    PlatformId = platform.Id,
                    Title = title,
                    Path = platformFolder,
                    IsGameFolder = false,
                    FileSets = BuildFileSets(platformFolder, group.ToList())
                });
            }

            return candidates;
        }

        private static string CandidateId(PlatformDefinition platform, string path)
        {
            var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{platform.Id}:{path.CleanFilePath().ToLowerInvariant()}"));

            return Convert.ToHexString(hash, 0, 8).ToLowerInvariant();
        }

        private static bool IsGameFile(PlatformDefinition platform, string path)
        {
            var extension = Path.GetExtension(path);

            return extension.IsNotNullOrWhiteSpace() &&
                   (platform.FileExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase) ||
                    platform.ArchiveExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase) ||
                    PlaylistExtensions.Contains(extension) ||
                    CueExtensions.Contains(extension) ||
                    (platform.MultiDisc != MultiDiscConvention.None && TrackExtensions.Contains(extension)));
        }

        private List<LibraryScanFileSet> BuildFileSets(string basePath, List<string> files)
        {
            var sets = new List<LibraryScanFileSet>();

            foreach (var group in files.GroupBy(f => RomFileNameParser.Parse(Path.GetFileNameWithoutExtension(f)).SetName, StringComparer.OrdinalIgnoreCase))
            {
                var hasCue = group.Any(f => CueExtensions.Contains(Path.GetExtension(f)));
                var parts = group.Select(f =>
                {
                    var parsed = RomFileNameParser.Parse(Path.GetFileNameWithoutExtension(f));

                    return new GameFilePart
                    {
                        RelativePath = basePath.GetRelativePath(f),
                        Size = _diskProvider.GetFileSize(f),
                        Role = PartRole(Path.GetExtension(f), hasCue),
                        DiscNumber = parsed.DiscNumber
                    };
                }).OrderBy(p => p.DiscNumber).ThenBy(p => p.RelativePath, StringComparer.OrdinalIgnoreCase).ToList();

                var name = RomFileNameParser.Parse(group.Key);

                sets.Add(new LibraryScanFileSet
                {
                    Name = group.Key,
                    RelativePath = EntryPoint(parts).RelativePath,
                    Regions = name.Regions,
                    Revision = name.Revision,
                    Flags = name.Flags,
                    Parts = parts
                });
            }

            return sets.OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase).ToList();
        }

        private static GameFilePartRole PartRole(string extension, bool setHasCue)
        {
            if (PlaylistExtensions.Contains(extension))
            {
                return GameFilePartRole.Playlist;
            }

            if (CueExtensions.Contains(extension))
            {
                return GameFilePartRole.CueSheet;
            }

            if (setHasCue && TrackExtensions.Contains(extension))
            {
                return GameFilePartRole.Track;
            }

            return DiscImageExtensions.Contains(extension) ? GameFilePartRole.DiscImage : GameFilePartRole.Rom;
        }

        // What an emulator should load: the playlist, else the first disc's cue sheet, else the first disc or ROM.
        private static GameFilePart EntryPoint(List<GameFilePart> parts)
        {
            return parts.FirstOrDefault(p => p.Role == GameFilePartRole.Playlist) ??
                   parts.FirstOrDefault(p => p.Role == GameFilePartRole.CueSheet) ??
                   parts.FirstOrDefault(p => p.Role is GameFilePartRole.DiscImage or GameFilePartRole.Rom) ??
                   parts.First();
        }

        private void Match(LibraryScanCandidate candidate, LibraryIndex library)
        {
            var cleanTitle = GameTitleNormalizer.Clean(candidate.Title);
            var existingRelease = library.FindRelease(candidate.PlatformId, candidate.Path, candidate.FileSets.Select(f => f.RelativePath), cleanTitle, candidate.IsGameFolder);

            if (existingRelease != null)
            {
                var game = library.GetGame(existingRelease.GameId);
                candidate.GameId = existingRelease.GameId;

                // Added from search with no files yet: the files on disk are this release's, so offer to link them.
                if (existingRelease.Path.IsNullOrWhiteSpace() && !library.HasFiles(existingRelease.Id))
                {
                    candidate.Status = LibraryScanCandidateStatus.Matched;
                    candidate.Match = new LibraryScanMatch { Source = game.MetadataSource, SourceId = game.MetadataId, Title = game.Title, Year = game.Year };
                    candidate.Message = "In the library with no files: importing links these files to it";
                }
                else
                {
                    candidate.Status = LibraryScanCandidateStatus.AlreadyInLibrary;
                }

                return;
            }

            List<GameMetadataResult> results;

            try
            {
                results = _lookupService.Search(candidate.Title, candidate.PlatformId);
            }
            catch (GameMetadataException ex)
            {
                candidate.Status = LibraryScanCandidateStatus.LookupFailed;
                candidate.Message = ex.Message;
                return;
            }

            var onPlatform = results.Where(r => r.Platforms.Any(p => p.PlatformId == candidate.PlatformId)).ToList();

            // Only an exact title (or alternative title) match counts: "Super Mario 64" never matches "Super Mario 64 DS".
            var exact = onPlatform.Where(r => GameTitleNormalizer.Clean(r.Title) == cleanTitle ||
                                              r.AlternativeTitles.Any(t => t.CleanTitle == cleanTitle))
                                  .ToList();

            if (exact.Count == 1)
            {
                candidate.Status = LibraryScanCandidateStatus.Matched;
                candidate.Match = ToMatch(exact[0]);
            }
            else if (exact.Count > 1)
            {
                candidate.Status = LibraryScanCandidateStatus.Ambiguous;
                candidate.Message = $"{exact.Count} games called {candidate.Title} on this platform";
                candidate.Suggestions = exact.Take(MaxSuggestions).Select(ToMatch).ToList();
            }
            else
            {
                candidate.Status = LibraryScanCandidateStatus.Unmatched;
                candidate.Suggestions = onPlatform.Concat(results.Except(onPlatform)).Take(MaxSuggestions).Select(ToMatch).ToList();
            }

            // A game already in the library under this metadata id gains the platform rather than a duplicate.
            if (candidate.Match != null)
            {
                candidate.GameId = library.FindGame(candidate.Match.Source, candidate.Match.SourceId)?.Id;
            }
        }

        private static LibraryScanMatch ToMatch(GameMetadataResult result)
        {
            return new LibraryScanMatch { Source = result.Source, SourceId = result.SourceId, Title = result.Title, Year = result.Year };
        }

        private sealed class LibraryIndex
        {
            private readonly Dictionary<int, Game> _games;
            private readonly List<PlatformRelease> _releases;
            private readonly ILookup<int, GameFile> _filesByRelease;

            public LibraryIndex(List<Game> games, List<PlatformRelease> releases, List<GameFile> files)
            {
                _games = games.ToDictionary(g => g.Id);
                _releases = releases;
                _filesByRelease = files.ToLookup(f => f.PlatformReleaseId);
            }

            public Game GetGame(int id) => _games[id];

            public bool HasFiles(int releaseId) => _filesByRelease[releaseId].Any();

            public Game FindGame(string source, string sourceId)
            {
                return _games.Values.FirstOrDefault(g => g.MetadataSource == source && g.MetadataId == sourceId);
            }

            // In the library already when a release on this platform holds these files, or (for a game's own
            // folder) lives in it, or has no files yet but is the same game by title.
            public PlatformRelease FindRelease(string platformId, string path, IEnumerable<string> relativePaths, string cleanTitle, bool isGameFolder)
            {
                var onPlatform = _releases.Where(r => r.PlatformId == platformId).ToList();
                var paths = relativePaths.ToHashSet(StringComparer.OrdinalIgnoreCase);

                return onPlatform.FirstOrDefault(r => r.Path.IsNotNullOrWhiteSpace() && r.Path.PathEquals(path) &&
                                                      (isGameFolder || _filesByRelease[r.Id].Any(f => paths.Contains(f.RelativePath)))) ??
                       onPlatform.FirstOrDefault(r => _games.TryGetValue(r.GameId, out var game) &&
                                                      (game.CleanTitle == cleanTitle || game.AlternativeTitles.Any(t => t.CleanTitle == cleanTitle)));
            }
        }
    }
}
