using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NLog;
using NzbDrone.Common.Disk;
using NzbDrone.Common.EnvironmentInfo;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.Configuration;
using NzbDrone.Core.Download;
using NzbDrone.Core.Games.Components;
using NzbDrone.Core.Games.Import.Archives;
using NzbDrone.Core.Games.LibraryScan;
using NzbDrone.Core.Games.Releases;
using NzbDrone.Core.MediaFiles;
using NzbDrone.Core.Messaging.Events;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.Platforms;
using NzbDrone.Core.VirusScanning;

namespace NzbDrone.Core.Games.Import
{
    public enum ImportTransfer
    {
        // Move, unless the download client still needs the files (seeding): then hardlink or copy.
        Auto = 0,
        Move = 1,
        Copy = 2
    }

    public class ImportRequest
    {
        public ImportRequest()
        {
            SetNames = new List<string>();
        }

        // A file or folder: a finished download's output, or a folder chosen for manual import.
        public string SourcePath { get; set; }
        public PlatformRelease PlatformRelease { get; set; }
        public Game Game { get; set; }
        public RemoteGame RemoteGame { get; set; }

        // The component (base game, update or DLC) a person chose; otherwise the download's, or read from the names.
        public GameComponent Component { get; set; }
        public DownloadClientItem DownloadItem { get; set; }
        public string DownloadId { get; set; }
        public ImportTransfer Transfer { get; set; }

        // Import only these sets (by name); empty imports every set that belongs to the game.
        public List<string> SetNames { get; set; }

        // A person chose these sets, so sets whose title differs from the game's are imported too.
        public bool IsManual { get; set; }
    }

    public class ImportResult
    {
        public ImportResult()
        {
            Imported = new List<GameFile>();
            Problems = new List<string>();
        }

        public List<GameFile> Imported { get; set; }
        public List<string> Problems { get; set; }

        // Files the virus scan found infected; nothing is imported when there are any.
        public List<VirusScanFinding> Infected { get; set; } = new List<VirusScanFinding>();
        public bool Success => Imported.Any() && Problems.Empty();
    }

    // What a source holds, before anything is written: used to show a manual import and to check an automatic one.
    public class ImportPreview
    {
        public ImportPreview()
        {
            Sets = new List<ImportPreviewSet>();
            Problems = new List<string>();
            IgnoredFiles = new List<string>();
        }

        public List<ImportPreviewSet> Sets { get; set; }
        public List<string> Problems { get; set; }
        public List<string> IgnoredFiles { get; set; }
    }

    public class ImportPreviewSet
    {
        public ImportPreviewSet()
        {
            Problems = new List<string>();
        }

        public GameFileSet Set { get; set; }
        public string Title { get; set; }

        // Archive the set comes from, when it is extracted on import; null for loose files or a kept archive.
        public string FromArchive { get; set; }
        public bool MatchesGame { get; set; }

        // What the set would be imported as, read from its name: "Base game", "Update 1.2.3" or "DLC: <name>".
        public string ImportsAs { get; set; }
        public List<string> Problems { get; set; }

        // Library copies importing this set would replace (an upgrade), by file name.
        public List<string> Replaces { get; set; } = new List<string>();
    }

    public interface IGameImportService
    {
        ImportPreview Preview(string sourcePath, PlatformDefinition platform, Game game);
        ImportResult Import(ImportRequest request);
    }

    public class GameImportService : IGameImportService
    {
        private const string StagingFolderName = ".gamarr-staging";

        // Files that come with downloads and are never part of a game.
        private static readonly HashSet<string> JunkExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".nfo", ".txt", ".sfv", ".md5", ".sha1", ".url", ".jpg", ".jpeg", ".png", ".gif", ".db", ".diz", ".log", ".par2", ".torrent", ".nzb"
        };

        private readonly IDiskProvider _diskProvider;
        private readonly IDiskTransferService _diskTransferService;
        private readonly IGameArchiveService _archiveService;
        private readonly IGamePathBuilder _pathBuilder;
        private readonly IPlatformRegistry _platformRegistry;
        private readonly IGameFileRepository _gameFileRepository;
        private readonly IPlatformReleaseService _platformReleaseService;
        private readonly IGameReleaseParser _releaseParser;
        private readonly IRecycleBinProvider _recycleBinProvider;
        private readonly IFileHasher _fileHasher;
        private readonly IGameComponentService _componentService;
        private readonly IGameComponentResolver _componentResolver;
        private readonly IConfigService _configService;
        private readonly IVirusScanService _virusScanService;
        private readonly IEventAggregator _eventAggregator;
        private readonly Logger _logger;

        public GameImportService(IDiskProvider diskProvider,
                                 IDiskTransferService diskTransferService,
                                 IGameArchiveService archiveService,
                                 IGamePathBuilder pathBuilder,
                                 IPlatformRegistry platformRegistry,
                                 IGameFileRepository gameFileRepository,
                                 IPlatformReleaseService platformReleaseService,
                                 IGameReleaseParser releaseParser,
                                 IRecycleBinProvider recycleBinProvider,
                                 IFileHasher fileHasher,
                                 IGameComponentService componentService,
                                 IGameComponentResolver componentResolver,
                                 IConfigService configService,
                                 IVirusScanService virusScanService,
                                 IEventAggregator eventAggregator,
                                 Logger logger)
        {
            _diskProvider = diskProvider;
            _diskTransferService = diskTransferService;
            _archiveService = archiveService;
            _pathBuilder = pathBuilder;
            _platformRegistry = platformRegistry;
            _gameFileRepository = gameFileRepository;
            _platformReleaseService = platformReleaseService;
            _releaseParser = releaseParser;
            _recycleBinProvider = recycleBinProvider;
            _fileHasher = fileHasher;
            _componentService = componentService;
            _componentResolver = componentResolver;
            _configService = configService;
            _virusScanService = virusScanService;
            _eventAggregator = eventAggregator;
            _logger = logger;
        }

        public ImportPreview Preview(string sourcePath, PlatformDefinition platform, Game game)
        {
            var preview = new ImportPreview();
            var source = ReadSource(sourcePath, platform, preview.IgnoredFiles);

            if (source == null)
            {
                preview.Problems.Add($"'{sourcePath}' does not exist");
                return preview;
            }

            var sourceName = SourceName(sourcePath);

            foreach (var set in BuildSets(platform, source.BasePath, sourceName, source.GameFiles, _diskProvider.GetFileSize))
            {
                preview.Sets.Add(DescribeSet(set, null, game, ValidateSet(set, source.BasePath, platform)));
            }

            foreach (var archive in source.Archives)
            {
                var plan = PlanArchive(archive, platform);

                if (plan.Problem != null)
                {
                    preview.Problems.Add(plan.Problem);
                    continue;
                }

                if (plan.Keep)
                {
                    preview.Sets.Add(DescribeSet(KeptArchiveSet(source.BasePath, archive), null, game, new List<string>()));
                    continue;
                }

                // Describe what extraction would produce from the archive's directory, without writing anything.
                var virtualBase = Path.Combine(Path.GetDirectoryName(archive), Path.GetFileNameWithoutExtension(archive));
                var entries = plan.Inspection.Entries
                    .Where(e => GameFileSets.IsGameFile(platform, e.Path))
                    .ToDictionary(e => Path.Combine(virtualBase, e.Path.Replace('/', Path.DirectorySeparatorChar)), e => e.Size);

                if (entries.Empty())
                {
                    preview.IgnoredFiles.Add(source.BasePath.GetRelativePath(archive));
                    continue;
                }

                foreach (var set in BuildSets(platform, virtualBase, sourceName, entries.Keys, f => entries[f]))
                {
                    preview.Sets.Add(DescribeSet(set, source.BasePath.GetRelativePath(archive), game, new List<string>()));
                }
            }

            if (preview.Sets.Empty() && preview.Problems.Empty())
            {
                preview.Problems.Add($"No {platform.Name} game files were found");
            }

            return preview;
        }

        public ImportResult Import(ImportRequest request)
        {
            var result = new ImportResult();
            var release = request.PlatformRelease;
            var platform = _platformRegistry.Find(release.PlatformId);

            if (platform == null)
            {
                result.Problems.Add($"Unknown platform '{release.PlatformId}'");
                return result;
            }

            var ignored = new List<string>();
            var source = ReadSource(request.SourcePath, platform, ignored);

            if (source == null)
            {
                result.Problems.Add($"'{request.SourcePath}' does not exist");
                return result;
            }

            var stagingFolder = GetStagingFolder(release);
            var stagedSources = new List<SourceFiles>();
            var keptArchives = new List<string>();

            try
            {
                foreach (var archive in source.Archives)
                {
                    var plan = PlanArchive(archive, platform);

                    if (plan.Problem != null)
                    {
                        result.Problems.Add(plan.Problem);
                        continue;
                    }

                    if (plan.Keep)
                    {
                        keptArchives.Add(archive);
                        continue;
                    }

                    var spaceProblem = CheckFreeSpace(release.RootFolderPath, plan.Inspection.UncompressedSize, Path.GetFileName(archive));

                    if (spaceProblem != null)
                    {
                        result.Problems.Add(spaceProblem);
                        continue;
                    }

                    var target = Path.Combine(stagingFolder, Guid.NewGuid().ToString("N"));
                    _logger.Debug("Extracting {0} to {1}", archive, target);

                    var staged = new SourceFiles { BasePath = target, Staged = true };
                    stagedSources.Add(staged);

                    var extracted = _archiveService.Extract(archive, target, ArchiveLimits.Default);

                    // Archives inside archives are not opened: one level is what ROM sets use. On folder-game
                    // platforms they are part of the game.
                    staged.GameFiles = extracted.Where(f => GameFileSets.IsGameFile(platform, f) && (platform.FolderGames || !_archiveService.IsArchive(f))).ToList();
                }

                if (result.Problems.Any())
                {
                    return result;
                }

                var candidates = new List<(GameFileSet Set, string BasePath, bool Staged)>();

                var sourceName = SourceName(request.SourcePath);

                candidates.AddRange(BuildSets(platform, source.BasePath, sourceName, source.GameFiles, _diskProvider.GetFileSize).Select(s => (s, source.BasePath, false)));
                candidates.AddRange(keptArchives.Select(a => (KeptArchiveSet(source.BasePath, a), source.BasePath, false)));

                foreach (var staged in stagedSources)
                {
                    candidates.AddRange(BuildSets(platform, staged.BasePath, sourceName, staged.GameFiles, _diskProvider.GetFileSize).Select(s => (s, staged.BasePath, true)));
                }

                var selected = SelectSets(candidates, request, result);

                if (BlockedByVirusScan(selected, result))
                {
                    return result;
                }

                foreach (var (set, basePath, staged) in selected)
                {
                    var problems = ValidateSet(set, basePath, platform);

                    if (problems.Any())
                    {
                        result.Problems.AddRange(problems.Select(p => $"{set.Name}: {p}"));
                        continue;
                    }

                    try
                    {
                        result.Imported.Add(ImportSet(request, platform, set, basePath, staged));
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or DestinationAlreadyExistsException or ImportComponentException)
                    {
                        _logger.Warn(ex, "Couldn't import {0}", set.Name);
                        result.Problems.Add($"{set.Name}: {ex.Message}");
                    }
                }

                if (result.Imported.Empty() && result.Problems.Empty())
                {
                    result.Problems.Add($"No {platform.Name} game files were found");
                }

                return result;
            }
            catch (ArchiveRejectedException ex)
            {
                result.Problems.Add(ex.Message);
                return result;
            }
            finally
            {
                CleanStaging(stagingFolder, stagedSources.Select(s => s.BasePath));
            }
        }

        // Every file about to be imported, extracted ones included, is scanned before any is copied. An infected
        // file blocks the whole import; a file that couldn't be scanned holds it unless set to import anyway.
        private bool BlockedByVirusScan(List<(GameFileSet Set, string BasePath, bool Staged)> selected, ImportResult result)
        {
            if (!_virusScanService.Enabled || selected.Empty())
            {
                return false;
            }

            var paths = selected.SelectMany(s => s.Set.Parts.Select(p => Path.Combine(s.BasePath, p.RelativePath))).ToList();
            var report = _virusScanService.Scan(paths);

            if (report.Infected.Any())
            {
                result.Infected.AddRange(report.Infected);
                result.Problems.AddRange(report.Infected.Select(f => $"{Path.GetFileName(f.Path)}: virus found ({f.Detail})"));

                return true;
            }

            if (report.Failed.Empty())
            {
                return false;
            }

            if (_virusScanService.FailureAction == VirusScanFailureAction.ImportAnyway)
            {
                _logger.Warn("Importing {0} file(s) that couldn't be scanned for viruses", report.Failed.Count);

                return false;
            }

            result.Problems.AddRange(report.Failed.Select(f => $"{Path.GetFileName(f.Path)}: couldn't be scanned for viruses ({f.Detail})"));

            return true;
        }

        private List<(GameFileSet Set, string BasePath, bool Staged)> SelectSets(List<(GameFileSet Set, string BasePath, bool Staged)> candidates, ImportRequest request, ImportResult result)
        {
            if (request.SetNames.Any())
            {
                var chosen = candidates.Where(c => request.SetNames.Contains(c.Set.Name, StringComparer.OrdinalIgnoreCase)).ToList();

                foreach (var missing in request.SetNames.Where(n => !chosen.Any(c => c.Set.Name.Equals(n, StringComparison.OrdinalIgnoreCase))))
                {
                    result.Problems.Add($"{missing}: not found in {request.SourcePath}");
                }

                return chosen;
            }

            // A download for one release usually holds one copy. Several copies are only imported automatically
            // when each is named for this game; otherwise a person picks.
            if (candidates.Count <= 1 || request.IsManual)
            {
                return candidates;
            }

            var matching = candidates.Where(c => TitleMatches(c.Set.Name, request.Game)).ToList();

            if (matching.Empty())
            {
                result.Problems.Add($"Found {candidates.Count} games, none named like {request.Game.Title}; import them manually");
            }
            else if (matching.Count < candidates.Count)
            {
                _logger.Info("Skipping {0} file sets in {1} that are not named like {2}", candidates.Count - matching.Count, request.SourcePath, request.Game.Title);
            }

            return matching;
        }

        private GameFile ImportSet(ImportRequest request, PlatformDefinition platform, GameFileSet set, string sourceBase, bool staged)
        {
            var release = request.PlatformRelease;
            var basePath = _pathBuilder.GetReleaseBasePath(release);

            var parsed = request.RemoteGame?.ParsedRelease ?? _releaseParser.Parse(set.Name);
            var existingFiles = _gameFileRepository.GetByPlatformReleaseId(release.Id);
            var component = ComponentFor(request, set);

            // A folder game always gets its own folder and keeps its layout inside it. Updates and DLC go in the
            // game's folder, under update/ and dlc/, which is where RomM looks for them.
            var inFolder = set.IsMultiFile || platform.FolderGames || !component.IsBase;
            var setFolderName = inFolder ? _pathBuilder.GetSetFolderName(set.Name) : string.Empty;

            if (inFolder && setFolderName.IsNullOrWhiteSpace())
            {
                throw new IOException($"'{set.Name}' can't be used as a folder name");
            }

            var setFolder = component.IsBase ? setFolderName : Path.Combine(GameFolder(request, existingFiles), ComponentFolder(component), setFolderName);

            if (component.Id == 0)
            {
                component = _componentService.GetOrAddUpdate(release, component.Key);
            }

            // Only copies of the same component are replaced: a DLC never replaces the game.
            var replaced = GameVariants.CompetingFiles(release, parsed, existingFiles.Where(component.Holds));

            // Each part keeps its file name; a set's parts sit together, so cue sheets still find their tracks.
            var targets = set.Parts.Select(part => new
            {
                Part = part,
                Source = Path.Combine(sourceBase, part.RelativePath),
                Relative = Path.Combine(setFolder, platform.FolderGames ? part.RelativePath : Path.GetFileName(part.RelativePath))
            }).ToList();

            var duplicate = targets.GroupBy(t => t.Relative, StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1);

            if (duplicate != null)
            {
                throw new IOException($"More than one file is named '{Path.GetFileName(duplicate.Key)}'");
            }

            var replacedPaths = replaced.SelectMany(f => f.Parts.Select(p => p.RelativePath)).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var otherFiles = existingFiles.Except(replaced).ToList();

            foreach (var target in targets)
            {
                var destination = Path.Combine(basePath, target.Relative);

                // Relative paths: PathEquals only accepts rooted paths.
                if (otherFiles.Any(f => f.Parts.Any(p => string.Equals(p.RelativePath, target.Relative, StringComparison.OrdinalIgnoreCase))))
                {
                    throw new DestinationAlreadyExistsException($"'{target.Relative}' is already in the library as another copy");
                }

                if (_diskProvider.FileExists(destination) && !replacedPaths.Contains(target.Relative))
                {
                    throw new DestinationAlreadyExistsException($"A file not in the library already exists at '{destination}'");
                }
            }

            // Extracted files are already on the destination's volume, so moving them takes no more space.
            // Checked before old copies are recycled, so a copy that doesn't fit never costs the one in the library.
            if (!staged)
            {
                var spaceProblem = CheckFreeSpace(basePath, set.Parts.Sum(p => p.Size), set.Name);

                if (spaceProblem != null)
                {
                    throw new IOException(spaceProblem);
                }
            }

            // Old copies are recycled before the new files move in, because they can share names.
            foreach (var old in replaced)
            {
                RecycleFile(basePath, old);
            }

            var mode = TransferModeFor(request, staged);

            var importedParts = new List<GameFilePart>();

            foreach (var target in targets)
            {
                var destination = Path.Combine(basePath, target.Relative);

                var folder = Path.GetDirectoryName(destination);

                if (!_diskProvider.FolderExists(folder))
                {
                    _diskProvider.CreateFolder(folder);
                    SetFolderPermissions(folder);
                }

                _diskTransferService.TransferFile(target.Source, destination, mode);
                SetFilePermissions(destination, mode);

                // Checksums are for DAT checks, which folder games don't have; hashing a whole PC game is slow.
                var hashes = platform.FolderGames ? new FileHashes() : _fileHasher.Hash(destination);

                importedParts.Add(new GameFilePart
                {
                    RelativePath = target.Relative,
                    Size = target.Part.Size,
                    Role = target.Part.Role,
                    DiscNumber = target.Part.DiscNumber,
                    Crc32 = hashes.Crc32,
                    Md5 = hashes.Md5,
                    Sha1 = hashes.Sha1
                });
            }

            AddPlaylist(platform, set, basePath, setFolder, importedParts);

            var entryPoint = platform.FolderGames ? GameFileSets.FolderEntryPoint(importedParts) : GameFileSets.EntryPoint(importedParts);
            var gameFile = new GameFile
            {
                GameId = release.GameId,
                PlatformReleaseId = release.Id,
                ComponentId = component.Id,
                RelativePath = entryPoint.RelativePath,
                Parts = importedParts,
                Regions = set.Regions.Any() ? set.Regions : parsed.Regions,
                Languages = request.RemoteGame?.Languages ?? parsed.Languages,
                Revision = set.Revision ?? parsed.Revision,
                Edition = parsed.Edition,
                Flags = set.Flags | parsed.Flags,
                ReleaseName = request.RemoteGame?.Release?.Title ?? set.Name,
                ReleaseGroup = parsed.ReleaseGroup,
                OriginalFilePath = Path.Combine(sourceBase, set.RelativePath),
                Quality = request.RemoteGame?.Quality ?? RomQualityParser.Parse(_releaseParser.Parse(set.Name), release.PlatformId, importedParts),
                IndexerFlags = request.RemoteGame?.Release?.IndexerFlags ?? 0,
                Verification = VerificationStatus.NotChecked,
                DateAdded = DateTime.UtcNow
            };

            _gameFileRepository.Insert(gameFile);

            if (release.Path.IsNullOrWhiteSpace())
            {
                release.Path = basePath;
                _platformReleaseService.Update(release);
            }

            _logger.Info("Imported {0} to {1}", set.Name, Path.Combine(basePath, gameFile.RelativePath));

            _eventAggregator.PublishEvent(new GameImportedEvent
            {
                GameFile = gameFile,
                Game = request.Game,
                PlatformRelease = release,
                ReplacedFiles = replaced,
                RemoteGame = request.RemoteGame,
                DownloadClientInfo = request.DownloadItem?.DownloadClientInfo,
                DownloadId = request.DownloadId,
                SourcePath = request.SourcePath
            });

            if (component.Type == GameComponentType.Update)
            {
                RemoveOldUpdates(release, basePath);
            }

            return gameFile;
        }

        private GameComponent ComponentFor(ImportRequest request, GameFileSet set)
        {
            if (request.Component != null)
            {
                return request.Component;
            }

            if (request.RemoteGame?.ComponentProblem != null)
            {
                throw new ImportComponentException(request.RemoteGame.ComponentProblem);
            }

            if (request.RemoteGame?.Component != null)
            {
                return request.RemoteGame.Component;
            }

            // No download to go by: the set's own name says whether it is an update or a DLC.
            var resolved = _componentResolver.Resolve(_releaseParser.Parse(set.Name), null, request.Game, request.PlatformRelease);

            return resolved.Component ?? throw new ImportComponentException(resolved.Problem);
        }

        private static string CommonFolder(string left, string right)
        {
            while (left.IsNotNullOrWhiteSpace() && !IsWithin(right, left))
            {
                left = Path.GetDirectoryName(left);
            }

            return left ?? string.Empty;
        }

        // folder is parent or the same folder as path (relative paths).
        private static bool IsWithin(string path, string folder)
        {
            return path.Equals(folder, StringComparison.OrdinalIgnoreCase) ||
                   path.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        }

        private static IEnumerable<string> Ancestors(string folder)
        {
            while (folder.IsNotNullOrWhiteSpace())
            {
                yield return folder;
                folder = Path.GetDirectoryName(folder);
            }
        }

        private static string ComponentFolder(GameComponent component)
        {
            return component.Type == GameComponentType.Update ? "update" : "dlc";
        }

        // The base game's folder, when it is in one; otherwise a folder named for the game.
        private string GameFolder(ImportRequest request, List<GameFile> existingFiles)
        {
            var baseFiles = _componentService.BaseFiles(existingFiles);
            var inFolder = baseFiles.SelectMany(f => f.Parts).Select(p => p.RelativePath)
                .Select(p => p.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))
                .FirstOrDefault(p => p.Length > 1);

            if (inFolder != null)
            {
                return inFolder[0];
            }

            var folder = _pathBuilder.GetSetFolderName(request.PlatformRelease.Title ?? request.Game.Title);

            return folder.IsNotNullOrWhiteSpace() ? folder : throw new IOException($"'{request.Game.Title}' can't be used as a folder name");
        }

        // Keeps the newest updates, as many as Media Management says; older ones go to the recycle bin.
        private void RemoveOldUpdates(PlatformRelease release, string basePath)
        {
            var keep = _configService.UpdatesToKeep;

            if (keep <= 0)
            {
                return;
            }

            var files = _gameFileRepository.GetByPlatformReleaseId(release.Id);
            var updates = _componentService.GetByPlatformReleaseId(release.Id)
                .Where(c => c.Type == GameComponentType.Update && files.Any(c.Holds))
                .OrderByDescending(c => c.Key, Comparer<string>.Create(UpdateVersion.Compare))
                .ToList();

            foreach (var old in updates.Skip(keep))
            {
                _logger.Info("Removing update {0} of {1}: only the newest {2} are kept", old.Key, release, keep);

                foreach (var file in files.Where(old.Holds))
                {
                    RecycleFile(basePath, file, GameFileDeleteReason.OldUpdate);
                }

                _componentService.Delete(old);
            }
        }

        // Multi-disc sets for platforms that load playlists get an m3u listing each disc, unless they shipped one.
        private void AddPlaylist(PlatformDefinition platform, GameFileSet set, string basePath, string setFolder, List<GameFilePart> parts)
        {
            if (platform.MultiDisc != MultiDiscConvention.M3uPlaylist ||
                parts.Any(p => p.Role == GameFilePartRole.Playlist) ||
                parts.Where(p => p.DiscNumber > 0).Select(p => p.DiscNumber).Distinct().Count() < 2)
            {
                return;
            }

            var relative = Path.Combine(setFolder, _pathBuilder.GetSetFolderName(set.Name) + ".m3u");
            var path = Path.Combine(basePath, relative);
            var content = DiscSheets.BuildPlaylist(parts, setFolder);

            _diskProvider.WriteAllText(path, content);
            SetFilePermissions(path, TransferMode.Copy);

            var hashes = _fileHasher.Hash(path);

            parts.Insert(0, new GameFilePart
            {
                RelativePath = relative,
                Size = _diskProvider.GetFileSize(path),
                Role = GameFilePartRole.Playlist,
                Crc32 = hashes.Crc32,
                Md5 = hashes.Md5,
                Sha1 = hashes.Sha1
            });
        }

        // Null when there is room: the import must leave the configured minimum free.
        private string CheckFreeSpace(string path, long bytes, string name)
        {
            if (_configService.SkipFreeSpaceCheckWhenImporting)
            {
                return null;
            }

            try
            {
                var folder = path;

                while (folder.IsNotNullOrWhiteSpace() && !_diskProvider.FolderExists(folder))
                {
                    folder = Path.GetDirectoryName(folder);
                }

                var available = folder.IsNullOrWhiteSpace() ? null : _diskProvider.GetAvailableSpace(folder);

                if (!available.HasValue)
                {
                    _logger.Debug("Free space of {0} is unknown; importing {1} anyway", path, name);
                    return null;
                }

                var minimum = _configService.MinimumFreeSpaceWhenImporting * 1024L * 1024L;

                if (available.Value - bytes < minimum)
                {
                    return $"{name} needs {bytes.SizeSuffix()} and would leave less than {minimum.SizeSuffix()} free on {folder} ({available.Value.SizeSuffix()} free)";
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or DirectoryNotFoundException)
            {
                _logger.Debug(ex, "Couldn't read the free space of {0}", path);
            }

            return null;
        }

        private void SetFolderPermissions(string folder)
        {
            if (OsInfo.IsNotWindows && _configService.SetPermissionsLinux)
            {
                try
                {
                    _diskProvider.SetPermissions(folder, _configService.ChmodFolder, _configService.ChownGroup);
                }
                catch (Exception ex)
                {
                    _logger.Warn(ex, "Couldn't set permissions on {0}", folder);
                }
            }
        }

        private void SetFilePermissions(string path, TransferMode mode)
        {
            try
            {
                if (OsInfo.IsWindows)
                {
                    // A moved file keeps the download folder's permissions; take the library folder's instead.
                    if (mode == TransferMode.Move)
                    {
                        _diskProvider.InheritFolderPermissions(path);
                    }
                }
                else if (_configService.SetPermissionsLinux)
                {
                    _diskProvider.SetPermissions(path, _configService.ChmodFolder, _configService.ChownGroup);
                }
            }
            catch (Exception ex)
            {
                _logger.Warn(ex, "Couldn't set permissions on {0}", path);
            }
        }

        private void RecycleFile(string basePath, GameFile old, GameFileDeleteReason reason = GameFileDeleteReason.Upgrade)
        {
            foreach (var part in old.Parts)
            {
                var path = Path.Combine(basePath, part.RelativePath);

                if (_diskProvider.FileExists(path))
                {
                    _recycleBinProvider.DeleteFile(path);
                }
            }

            // When the copy's parts share a folder (a set's folder, an installed game), the folders it leaves empty
            // go too: its sub-folders, its own folder, and the folders above it inside the release's folder (an
            // update/ folder once its last version goes). Parts in unrelated folders leave every folder alone.
            var partFolders = old.Parts.Select(p => Path.GetDirectoryName(p.RelativePath) ?? string.Empty).ToList();
            var shared = partFolders.Aggregate(CommonFolder);
            var folders = shared.IsNullOrWhiteSpace()
                ? Enumerable.Empty<string>()
                : partFolders.SelectMany(Ancestors)
                    .Where(f => IsWithin(f, shared) || IsWithin(shared, f))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderByDescending(f => f.Length);

            foreach (var folder in folders)
            {
                var full = Path.Combine(basePath, folder);

                if (_diskProvider.FolderExists(full) && _diskProvider.FolderEmpty(full))
                {
                    _diskProvider.DeleteFolder(full, false);
                }
            }

            _gameFileRepository.Delete(old);
            _eventAggregator.PublishEvent(new GameFileDeletedEvent(old, reason));
        }

        private TransferMode TransferModeFor(ImportRequest request, bool staged)
        {
            if (staged)
            {
                return TransferMode.Move;
            }

            switch (request.Transfer)
            {
                case ImportTransfer.Move:
                    return TransferMode.Move;
                case ImportTransfer.Copy:
                    return _configService.CopyUsingHardlinks ? TransferMode.HardLinkOrCopy : TransferMode.Copy;
                default:
                    if (request.DownloadItem != null && !request.DownloadItem.CanMoveFiles)
                    {
                        return _configService.CopyUsingHardlinks ? TransferMode.HardLinkOrCopy : TransferMode.Copy;
                    }

                    return TransferMode.Move;
            }
        }

        private ArchivePlan PlanArchive(string archive, PlatformDefinition platform)
        {
            var name = Path.GetFileName(archive);
            var inspection = _archiveService.Inspect(archive, ArchiveLimits.Default);

            if (!inspection.IsSafe)
            {
                return new ArchivePlan { Problem = $"{name} was not imported: {inspection.Problem}" };
            }

            // On romset platforms (arcade, Neo Geo) the archive is the game: emulators load the set as it is, and its
            // contents are not separate ROMs. It is kept whole whatever the archive setting.
            if (platform.FileExtensions.Contains(Path.GetExtension(archive), StringComparer.OrdinalIgnoreCase))
            {
                return new ArchivePlan { Keep = true, Inspection = inspection };
            }

            var gameEntries = inspection.Entries.Where(e => GameFileSets.IsGameFile(platform, e.Path)).ToList();
            var loadable = platform.ArchiveExtensions.Contains(Path.GetExtension(archive), StringComparer.OrdinalIgnoreCase);

            // Emulators that read archives expect one ROM inside; disc images, cue sheets and several files are extracted.
            var singleRom = gameEntries.Count == 1 &&
                            platform.FileExtensions.Contains(Path.GetExtension(gameEntries[0].Path), StringComparer.OrdinalIgnoreCase) &&
                            GameFileSets.PartRole(Path.GetExtension(gameEntries[0].Path), false) == GameFilePartRole.Rom;

            switch (_configService.ArchiveHandling)
            {
                case ArchiveHandling.AlwaysExtract:
                    return new ArchivePlan { Inspection = inspection };
                case ArchiveHandling.NeverExtract:
                    return loadable
                        ? new ArchivePlan { Keep = true, Inspection = inspection }
                        : new ArchivePlan { Problem = $"{name} needs extracting for {platform.Name}, and archive extraction is turned off" };
                default:
                    return new ArchivePlan { Keep = loadable && singleRom, Inspection = inspection };
            }
        }

        private static GameFileSet KeptArchiveSet(string basePath, string archive)
        {
            var name = Path.GetFileNameWithoutExtension(archive);
            var parsed = RomFileNameParser.Parse(name);

            return new GameFileSet
            {
                Name = parsed.SetName.IsNotNullOrWhiteSpace() ? parsed.SetName : name,
                RelativePath = basePath.GetRelativePath(archive),
                Regions = parsed.Regions,
                Revision = parsed.Revision,
                Flags = parsed.Flags,
                Parts = new List<GameFilePart>
                {
                    new() { RelativePath = basePath.GetRelativePath(archive), Size = new FileInfo(archive).Length, Role = GameFilePartRole.Rom }
                }
            };
        }

        // Problems that would leave an unplayable copy in the library.
        private List<string> ValidateSet(GameFileSet set, string basePath, PlatformDefinition platform)
        {
            var problems = new List<string>();
            var names = set.Parts.Select(p => p.RelativePath).ToHashSet(StringComparer.OrdinalIgnoreCase);

            foreach (var part in set.Parts)
            {
                var path = Path.Combine(basePath, part.RelativePath);

                // Installed games have empty files of their own.
                if (part.Size == 0 && !platform.FolderGames)
                {
                    problems.Add($"{Path.GetFileName(part.RelativePath)} is empty");
                }

                if (part.Role is not (GameFilePartRole.CueSheet or GameFilePartRole.Playlist))
                {
                    continue;
                }

                if (DiscSheets.IsTooLargeForSheet(part.Size))
                {
                    problems.Add($"{Path.GetFileName(part.RelativePath)} is too large to be a {Path.GetExtension(path)} sheet");
                    continue;
                }

                var folder = Path.GetDirectoryName(part.RelativePath) ?? string.Empty;

                foreach (var reference in DiscSheets.ReadReferences(path, _diskProvider.ReadAllText))
                {
                    if (!DiscSheets.IsSafeReference(reference))
                    {
                        problems.Add($"{Path.GetFileName(part.RelativePath)} points outside its folder ({reference})");
                        continue;
                    }

                    var referenced = Path.Combine(folder, reference.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar));

                    if (!names.Contains(referenced))
                    {
                        problems.Add($"{Path.GetFileName(part.RelativePath)} refers to {reference}, which is missing");
                    }
                }
            }

            var discs = set.Parts.Where(p => p.DiscNumber > 0).Select(p => p.DiscNumber).Distinct().OrderBy(d => d).ToList();

            if (discs.Any())
            {
                var missing = Enumerable.Range(1, discs.Max()).Except(discs).ToList();

                if (missing.Any())
                {
                    problems.Add($"Disc {string.Join(", ", missing)} of {discs.Max()} is missing");
                }
            }

            if (!set.Parts.Any(p => p.Role is GameFilePartRole.Rom or GameFilePartRole.DiscImage or GameFilePartRole.Track))
            {
                problems.Add($"Holds no {platform.Name} game file, only sheets or playlists");
            }

            return problems;
        }

        private ImportPreviewSet DescribeSet(GameFileSet set, string fromArchive, Game game, List<string> problems)
        {
            var title = RomFileNameParser.Parse(set.Name).Title;

            return new ImportPreviewSet
            {
                Set = set,
                Title = title,
                FromArchive = fromArchive,
                MatchesGame = game != null && TitleMatches(set.Name, game),
                Problems = problems
            };
        }

        private static bool TitleMatches(string setName, Game game)
        {
            var clean = GameTitleNormalizer.Clean(RomFileNameParser.Parse(setName).Title);

            return clean.IsNotNullOrWhiteSpace() &&
                   (clean == game.CleanTitle ||
                    clean == GameTitleNormalizer.Clean(game.Title) ||
                    game.AlternativeTitles.Any(t => clean == (t.CleanTitle ?? GameTitleNormalizer.Clean(t.Title))));
        }

        private static List<GameFileSet> BuildSets(PlatformDefinition platform, string basePath, string name, IEnumerable<string> files, Func<string, long> getSize)
        {
            if (!platform.FolderGames)
            {
                return GameFileSets.Build(basePath, files, getSize);
            }

            var list = files.ToList();

            return list.Any() ? new List<GameFileSet> { GameFileSets.BuildFolder(basePath, name, list, getSize) } : new List<GameFileSet>();
        }

        // The download's name: its folder, or a single file without its extension.
        private string SourceName(string sourcePath)
        {
            var trimmed = sourcePath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

            return _diskProvider.FileExists(trimmed) ? Path.GetFileNameWithoutExtension(trimmed) : Path.GetFileName(trimmed);
        }

        private SourceFiles ReadSource(string sourcePath, PlatformDefinition platform, List<string> ignored)
        {
            if (_diskProvider.FileExists(sourcePath))
            {
                var basePath = Path.GetDirectoryName(sourcePath);

                return Classify(basePath, new List<string> { sourcePath }, platform, ignored);
            }

            if (!_diskProvider.FolderExists(sourcePath))
            {
                return null;
            }

            var files = _diskProvider.GetFiles(sourcePath, true)
                .Where(f => !f.Split(Path.DirectorySeparatorChar).Any(segment => segment.Equals("__MACOSX", StringComparison.OrdinalIgnoreCase) || segment.Equals(StagingFolderName, StringComparison.OrdinalIgnoreCase)))
                .ToList();

            return Classify(sourcePath, files, platform, ignored);
        }

        private SourceFiles Classify(string basePath, List<string> files, PlatformDefinition platform, List<string> ignored)
        {
            var source = new SourceFiles { BasePath = basePath };
            var archiveVolumes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var file in files.Where(f => _archiveService.IsArchive(f)))
            {
                source.Archives.Add(file);
                archiveVolumes.UnionWith(_archiveService.GetVolumes(file));
            }

            // A folder game delivered as an archive is extracted; archives beside other game files are the game's own.
            if (platform.FolderGames && files.Any(f => !archiveVolumes.Contains(f) && !_archiveService.IsArchive(f) && GameFileSets.IsGameFile(platform, f)))
            {
                source.Archives.Clear();
                archiveVolumes.Clear();
            }

            foreach (var file in files.Where(f => !archiveVolumes.Contains(f)))
            {
                // Zip and 7z are also ROM extensions on platforms whose emulators load them, but they are handled above.
                if (GameFileSets.IsGameFile(platform, file))
                {
                    source.GameFiles.Add(file);
                }
                else if (!JunkExtensions.Contains(Path.GetExtension(file)))
                {
                    ignored.Add(basePath.GetRelativePath(file));
                }
            }

            return source;
        }

        private string GetStagingFolder(PlatformRelease release)
        {
            // On the destination's volume, so the extracted files move into place instead of being copied again.
            return Path.Combine(release.RootFolderPath, StagingFolderName);
        }

        // Only this import's folders: another import can be extracting into the same staging folder.
        private void CleanStaging(string stagingFolder, IEnumerable<string> ownFolders)
        {
            try
            {
                foreach (var folder in ownFolders.Where(_diskProvider.FolderExists))
                {
                    _diskProvider.DeleteFolder(folder, true);
                }

                if (!_diskProvider.FolderExists(stagingFolder))
                {
                    return;
                }

                if (_diskProvider.FolderEmpty(stagingFolder))
                {
                    _diskProvider.DeleteFolder(stagingFolder, false);
                }
            }
            catch (Exception ex)
            {
                _logger.Warn(ex, "Couldn't clean up {0}", stagingFolder);
            }
        }

        private class SourceFiles
        {
            public SourceFiles()
            {
                Archives = new List<string>();
                GameFiles = new List<string>();
            }

            public string BasePath { get; set; }
            public List<string> Archives { get; set; }
            public List<string> GameFiles { get; set; }
            public bool Staged { get; set; }
        }

        private class ArchivePlan
        {
            public bool Keep { get; set; }
            public string Problem { get; set; }
            public ArchiveInspection Inspection { get; set; }
        }
    }
}
