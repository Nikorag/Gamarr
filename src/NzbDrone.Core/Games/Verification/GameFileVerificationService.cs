using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NLog;
using NzbDrone.Common.Disk;
using NzbDrone.Common.Extensions;
using NzbDrone.Common.Instrumentation.Extensions;
using NzbDrone.Core.Games.Import;
using NzbDrone.Core.Games.Import.Archives;
using NzbDrone.Core.Messaging.Commands;
using NzbDrone.Core.Messaging.Events;
using NzbDrone.Core.Platforms;

namespace NzbDrone.Core.Games.Verification
{
    // Checks library files against the DATs of their platform. With no platform ids or game ids, every file is checked.
    public class VerifyGameFilesCommand : Command
    {
        public VerifyGameFilesCommand()
        {
            PlatformIds = new List<string>();
            GameIds = new List<int>();
        }

        public List<string> PlatformIds { get; set; }
        public List<int> GameIds { get; set; }

        public override bool SendUpdatesToClient => true;
        public override bool RequiresDiskAccess => true;
        public override bool UpdateScheduledTask => PlatformIds.Empty() && GameIds.Empty();
    }

    public interface IGameFileVerificationService
    {
        void Verify(GameFile file, PlatformRelease release, bool hashMissing);
    }

    // The result labels the file; it never blocks an import or removes anything.
    public class GameFileVerificationService : IGameFileVerificationService,
                                               IExecute<VerifyGameFilesCommand>,
                                               IHandle<GameImportedEvent>,
                                               IHandle<DatFilesChangedEvent>
    {
        // Compressed disc formats: DATs list the raw tracks, so these can't be compared.
        private static readonly HashSet<string> CompressedImageExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".chd", ".rvz", ".gcz", ".wia", ".cso", ".zso", ".pbp", ".ecm", ".wbfs", ".nsz", ".xcz"
        };

        private readonly IDatFileRepository _datFileRepository;
        private readonly IDatRomRepository _datRomRepository;
        private readonly IGameFileRepository _gameFileRepository;
        private readonly IPlatformReleaseService _platformReleaseService;
        private readonly IPlatformRegistry _platformRegistry;
        private readonly IGameArchiveService _archiveService;
        private readonly IFileHasher _fileHasher;
        private readonly IGamePathBuilder _pathBuilder;
        private readonly IDiskProvider _diskProvider;
        private readonly IManageCommandQueue _commandQueueManager;
        private readonly Logger _logger;

        public GameFileVerificationService(IDatFileRepository datFileRepository,
                                           IDatRomRepository datRomRepository,
                                           IGameFileRepository gameFileRepository,
                                           IPlatformReleaseService platformReleaseService,
                                           IPlatformRegistry platformRegistry,
                                           IGameArchiveService archiveService,
                                           IFileHasher fileHasher,
                                           IGamePathBuilder pathBuilder,
                                           IDiskProvider diskProvider,
                                           IManageCommandQueue commandQueueManager,
                                           Logger logger)
        {
            _datFileRepository = datFileRepository;
            _datRomRepository = datRomRepository;
            _gameFileRepository = gameFileRepository;
            _platformReleaseService = platformReleaseService;
            _platformRegistry = platformRegistry;
            _archiveService = archiveService;
            _fileHasher = fileHasher;
            _pathBuilder = pathBuilder;
            _diskProvider = diskProvider;
            _commandQueueManager = commandQueueManager;
            _logger = logger;
        }

        public void Verify(GameFile file, PlatformRelease release, bool hashMissing)
        {
            var result = Check(file, release, hashMissing);

            file.Verification = result.Status;
            file.VerifiedAgainst = result.Detail;

            _gameFileRepository.SetFields(file, f => f.Verification, f => f.VerifiedAgainst, f => f.Parts);
        }

        public void Handle(GameImportedEvent message)
        {
            try
            {
                Verify(message.GameFile, message.PlatformRelease, false);
            }
            catch (Exception ex)
            {
                // A failed check leaves the file "not checked"; it never undoes the import.
                _logger.Warn(ex, "Couldn't check {0} against DATs", message.GameFile);
            }
        }

        public void Handle(DatFilesChangedEvent message)
        {
            if (message.PlatformIds.Any())
            {
                _commandQueueManager.Push(new VerifyGameFilesCommand { PlatformIds = message.PlatformIds });
            }
        }

        public void Execute(VerifyGameFilesCommand message)
        {
            var releases = _platformReleaseService.GetAll()
                .Where(r => message.PlatformIds.Empty() || message.PlatformIds.Contains(r.PlatformId))
                .Where(r => message.GameIds.Empty() || message.GameIds.Contains(r.GameId))
                .ToList();

            var counts = new Dictionary<VerificationStatus, int>();
            var checkedFiles = 0;

            foreach (var release in releases)
            {
                foreach (var file in _gameFileRepository.GetByPlatformReleaseId(release.Id))
                {
                    try
                    {
                        Verify(file, release, true);
                        counts[file.Verification] = counts.GetValueOrDefault(file.Verification) + 1;
                        checkedFiles++;
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                    {
                        _logger.Warn(ex, "Couldn't read {0}", file);
                    }
                }
            }

            _logger.ProgressInfo("Checked {0} file(s): {1} verified, {2} bad or modified, {3} not in a DAT",
                checkedFiles,
                counts.GetValueOrDefault(VerificationStatus.Matched),
                counts.GetValueOrDefault(VerificationStatus.Mismatch),
                counts.GetValueOrDefault(VerificationStatus.NoReference));
        }

        private (VerificationStatus Status, string Detail) Check(GameFile file, PlatformRelease release, bool hashMissing)
        {
            var dats = _datFileRepository.GetByPlatform(release.PlatformId);
            var platform = _platformRegistry.Find(release.PlatformId);
            var platformName = platform?.Name ?? release.PlatformId;

            if (dats.Empty())
            {
                return (VerificationStatus.NotChecked, $"No DAT added for {platformName}");
            }

            var datIds = dats.Select(d => d.Id).ToList();
            var basePath = _pathBuilder.GetReleaseBasePath(release);

            var compressed = file.Parts.FirstOrDefault(p => CompressedImageExtensions.Contains(Path.GetExtension(p.RelativePath)));

            if (compressed != null)
            {
                return (VerificationStatus.NoReference, $"{Path.GetExtension(compressed.RelativePath)} images can't be compared with DATs, which list uncompressed tracks");
            }

            var checks = new List<PartCheck>();

            foreach (var part in file.Parts.Where(p => p.Role != GameFilePartRole.Playlist && p.Role != GameFilePartRole.Other))
            {
                var path = Path.Combine(basePath, part.RelativePath);

                // A kept archive is checked by the ROM inside it, whose CRC the archive records.
                if (platform != null && platform.ArchiveExtensions.Contains(Path.GetExtension(part.RelativePath), StringComparer.OrdinalIgnoreCase) && _diskProvider.FileExists(path))
                {
                    var inspection = _archiveService.Inspect(path, ArchiveLimits.Default);

                    foreach (var entry in inspection.Entries.Where(e => e.Crc32.HasValue))
                    {
                        checks.Add(new PartCheck
                        {
                            Name = Path.GetFileName(entry.Path),
                            Size = entry.Size,
                            Crc32 = entry.Crc32.Value.ToString("x8"),
                            Required = true
                        });
                    }

                    continue;
                }

                if (hashMissing && part.Sha1.IsNullOrWhiteSpace() && _diskProvider.FileExists(path))
                {
                    var hashes = _fileHasher.Hash(path);
                    part.Crc32 = hashes.Crc32;
                    part.Md5 = hashes.Md5;
                    part.Sha1 = hashes.Sha1;
                }

                checks.Add(new PartCheck
                {
                    Name = Path.GetFileName(part.RelativePath),
                    Size = part.Size,
                    Crc32 = part.Crc32,
                    Md5 = part.Md5,
                    Sha1 = part.Sha1,

                    // Cue and GDI sheets are often rewritten by tools; the tracks decide.
                    Required = part.Role != GameFilePartRole.CueSheet
                });
            }

            if (!checks.Any(c => c.Required))
            {
                return (VerificationStatus.NotChecked, "No game files to check");
            }

            if (checks.Any(c => c.Required && c.Sha1 == null && c.Md5 == null && c.Crc32 == null))
            {
                return (VerificationStatus.NotChecked, "Checksums not calculated yet");
            }

            // Strongest hash first; some DATs (often TOSEC) list only CRC32 or MD5.
            var bySha1 = _datRomRepository.FindBySha1(datIds, checks.Select(c => c.Sha1));
            var byMd5 = _datRomRepository.FindByMd5(datIds, checks.Select(c => c.Md5));
            var byCrc = _datRomRepository.FindByCrc32(datIds, checks.Select(c => c.Crc32));

            foreach (var check in checks)
            {
                check.Match = (check.Sha1 == null ? null : bySha1.FirstOrDefault(r => r.Sha1 == check.Sha1)) ??
                              (check.Md5 == null ? null : byMd5.FirstOrDefault(r => r.Md5 == check.Md5 && r.Sha1 == null)) ??
                              (check.Crc32 == null ? null : byCrc.FirstOrDefault(r => r.Crc32 == check.Crc32 && r.Size == check.Size && r.Sha1 == null && r.Md5 == null)) ??
                              (check.Sha1 == null && check.Md5 == null && check.Crc32 != null ? byCrc.FirstOrDefault(r => r.Crc32 == check.Crc32 && r.Size == check.Size) : null);
            }

            var required = checks.Where(c => c.Required).ToList();

            if (required.All(c => c.Match != null))
            {
                var games = required.Select(c => c.Match.GameName).Distinct().ToList();
                var datName = dats.First(d => d.Id == required[0].Match.DatFileId).Name;
                var detail = $"{datName}: {string.Join(", ", games)}";

                if (required.Any(c => c.Match.Status == DatRomStatus.BadDump))
                {
                    detail += " (listed as a bad dump)";
                }

                return (VerificationStatus.Matched, detail);
            }

            // A file named like a DAT entry whose checksum differs is a bad or modified dump.
            var unmatched = required.Where(c => c.Match == null).ToList();
            var named = _datRomRepository.FindByName(datIds, unmatched.Select(c => c.Name));

            if (named.Any())
            {
                return (VerificationStatus.Mismatch, $"Checksum differs from {string.Join(", ", named.Select(r => r.GameName).Distinct())}");
            }

            return (VerificationStatus.NoReference, $"Not in {string.Join(", ", dats.Select(d => d.Name))}");
        }

        private class PartCheck
        {
            public string Name { get; set; }
            public long Size { get; set; }
            public string Crc32 { get; set; }
            public string Md5 { get; set; }
            public string Sha1 { get; set; }
            public bool Required { get; set; }
            public DatRom Match { get; set; }
        }
    }
}
