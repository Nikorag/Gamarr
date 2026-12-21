using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using NLog;
using NzbDrone.Common.Disk;
using NzbDrone.Common.Extensions;
using NzbDrone.Common.Instrumentation.Extensions;
using NzbDrone.Common.Messaging;
using NzbDrone.Core.Configuration;
using NzbDrone.Core.Messaging.Commands;
using NzbDrone.Core.Messaging.Events;
using NzbDrone.Core.Platforms;

namespace NzbDrone.Core.Games.Verification
{
    public class RefreshDatFolderCommand : Command
    {
        public override bool SendUpdatesToClient => true;
    }

    // The DATs, or the platforms they cover, changed: files of those platforms are checked again.
    public class DatFilesChangedEvent : IEvent
    {
        public DatFilesChangedEvent(IEnumerable<string> platformIds)
        {
            PlatformIds = platformIds.Where(p => p != null).Distinct().ToList();
        }

        public List<string> PlatformIds { get; }
    }

    public interface IDatService
    {
        List<DatFile> All();
        DatFile Get(int id);
        List<DatFile> Add(Stream stream, string fileName);
        DatFile SetPlatform(int id, string platformId);
        void Delete(int id);
    }

    public class DatService : IDatService, IExecute<RefreshDatFolderCommand>
    {
        // Larger than any published DAT; stops a corrupt or hostile file from filling the database.
        private const long MaxDatBytes = 512L * 1024 * 1024;
        private const int MaxDatsPerArchive = 1000;
        private const int InsertBatchSize = 5000;

        private static readonly HashSet<string> DatExtensions = new(StringComparer.OrdinalIgnoreCase) { ".dat", ".xml" };

        private readonly IDatFileRepository _datFileRepository;
        private readonly IDatRomRepository _datRomRepository;
        private readonly IPlatformRegistry _platformRegistry;
        private readonly IDiskProvider _diskProvider;
        private readonly IConfigService _configService;
        private readonly IEventAggregator _eventAggregator;
        private readonly Logger _logger;

        public DatService(IDatFileRepository datFileRepository,
                          IDatRomRepository datRomRepository,
                          IPlatformRegistry platformRegistry,
                          IDiskProvider diskProvider,
                          IConfigService configService,
                          IEventAggregator eventAggregator,
                          Logger logger)
        {
            _datFileRepository = datFileRepository;
            _datRomRepository = datRomRepository;
            _platformRegistry = platformRegistry;
            _diskProvider = diskProvider;
            _configService = configService;
            _eventAggregator = eventAggregator;
            _logger = logger;
        }

        public List<DatFile> All() => _datFileRepository.All().OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase).ToList();

        public DatFile Get(int id) => _datFileRepository.Get(id);

        public List<DatFile> Add(Stream stream, string fileName)
        {
            var added = AddInternal(stream, fileName, null, null);

            _eventAggregator.PublishEvent(new DatFilesChangedEvent(added.Select(d => d.PlatformId)));

            return added;
        }

        public DatFile SetPlatform(int id, string platformId)
        {
            if (platformId.IsNotNullOrWhiteSpace() && _platformRegistry.Find(platformId) == null)
            {
                throw new ArgumentException($"Unknown platform '{platformId}'");
            }

            var dat = _datFileRepository.Get(id);
            var previous = dat.PlatformId;

            dat.PlatformId = platformId.IsNullOrWhiteSpace() ? null : platformId;
            _datFileRepository.SetFields(dat, d => d.PlatformId);

            _eventAggregator.PublishEvent(new DatFilesChangedEvent(new[] { previous, dat.PlatformId }));

            return dat;
        }

        public void Delete(int id)
        {
            var dat = _datFileRepository.Get(id);

            _datRomRepository.DeleteByDatFileId(id);
            _datFileRepository.Delete(id);

            _eventAggregator.PublishEvent(new DatFilesChangedEvent(new[] { dat.PlatformId }));
        }

        public void Execute(RefreshDatFolderCommand message)
        {
            var folder = _configService.DatFolder;

            if (folder.IsNullOrWhiteSpace())
            {
                return;
            }

            if (!_diskProvider.FolderExists(folder))
            {
                throw new DirectoryNotFoundException($"DAT folder '{folder}' does not exist");
            }

            var files = _diskProvider.GetFiles(folder, true)
                .Where(f => DatExtensions.Contains(Path.GetExtension(f)) || Path.GetExtension(f).Equals(".zip", StringComparison.OrdinalIgnoreCase))
                .ToList();

            var existing = _datFileRepository.All().Where(d => d.SourcePath.IsNotNullOrWhiteSpace() && (d.SourcePath.PathEquals(folder) || folder.IsParentPath(d.SourcePath))).ToList();
            var changedPlatforms = new List<string>();
            var added = 0;

            foreach (var file in files)
            {
                var modified = _diskProvider.FileGetLastWrite(file);
                var previous = existing.Where(d => d.SourcePath.PathEquals(file)).ToList();

                if (previous.Any() && previous.All(d => d.SourceModified.HasValue && Math.Abs((d.SourceModified.Value - modified).TotalSeconds) < 1))
                {
                    continue;
                }

                try
                {
                    using var stream = _diskProvider.OpenReadStream(file);
                    var dats = AddInternal(stream, Path.GetFileName(file), file, modified);

                    // DATs that came from this file before and are no longer in it.
                    foreach (var stale in previous.Where(p => dats.All(d => d.Id != p.Id)))
                    {
                        RemoveRoms(stale);
                        changedPlatforms.Add(stale.PlatformId);
                    }

                    changedPlatforms.AddRange(dats.Select(d => d.PlatformId));
                    added += dats.Count;
                }
                catch (DatFormatException ex)
                {
                    _logger.Warn("Skipping {0}: {1}", file, ex.Message);
                }
            }

            // DATs whose file has been removed from the folder.
            foreach (var removed in existing.Where(d => !files.Any(f => f.PathEquals(d.SourcePath))))
            {
                RemoveRoms(removed);
                changedPlatforms.Add(removed.PlatformId);
            }

            _logger.ProgressInfo("Read {0} DAT(s) from {1}", added, folder);

            if (changedPlatforms.Any())
            {
                _eventAggregator.PublishEvent(new DatFilesChangedEvent(changedPlatforms));
            }
        }

        private void RemoveRoms(DatFile dat)
        {
            _datRomRepository.DeleteByDatFileId(dat.Id);
            _datFileRepository.Delete(dat.Id);
        }

        private List<DatFile> AddInternal(Stream stream, string fileName, string sourcePath, DateTime? sourceModified)
        {
            using var buffered = new BufferedStream(stream);
            var header = new byte[4];
            var read = buffered.Read(header, 0, 4);

            if (read == 4 && header[0] == 'P' && header[1] == 'K' && header[2] == 3 && header[3] == 4)
            {
                // ZipArchive needs a seekable stream; the zip is copied to memory within the size limit.
                using var memory = new MemoryStream();
                memory.Write(header, 0, 4);
                CopyLimited(buffered, memory, MaxDatBytes);
                memory.Position = 0;

                return AddFromZip(memory, fileName, sourcePath, sourceModified);
            }

            using var rest = new PrefixedStream(header, read, buffered);

            return new List<DatFile> { Store(ParseLimited(rest), fileName, sourcePath, sourceModified) };
        }

        private List<DatFile> AddFromZip(Stream zipStream, string fileName, string sourcePath, DateTime? sourceModified)
        {
            var added = new List<DatFile>();

            using var zip = new ZipArchive(zipStream, ZipArchiveMode.Read);
            var entries = zip.Entries.Where(e => DatExtensions.Contains(Path.GetExtension(e.FullName)) && !e.FullName.EndsWith("/")).ToList();

            if (entries.Empty())
            {
                throw new DatFormatException($"{fileName} holds no .dat or .xml files");
            }

            if (entries.Count > MaxDatsPerArchive)
            {
                throw new DatFormatException($"{fileName} holds more than {MaxDatsPerArchive} DATs");
            }

            foreach (var entry in entries)
            {
                using var entryStream = entry.Open();

                try
                {
                    added.Add(Store(ParseLimited(entryStream), $"{fileName}/{entry.FullName}", sourcePath, sourceModified));
                }
                catch (DatFormatException ex)
                {
                    _logger.Warn("Skipping {0} in {1}: {2}", entry.FullName, fileName, ex.Message);
                }
            }

            if (added.Empty())
            {
                throw new DatFormatException($"{fileName} holds no readable DATs");
            }

            return added;
        }

        private static ParsedDat ParseLimited(Stream stream)
        {
            using var limited = new LimitedStream(stream, MaxDatBytes);

            return DatParser.Parse(limited);
        }

        private DatFile Store(ParsedDat parsed, string fileName, string sourcePath, DateTime? sourceModified)
        {
            if (parsed.Roms.Empty())
            {
                throw new DatFormatException("The DAT lists no ROMs");
            }

            var name = parsed.Name.IsNotNullOrWhiteSpace() ? parsed.Name : Path.GetFileNameWithoutExtension(fileName);

            // A newer copy of a DAT replaces the older one, keeping a platform chosen by hand.
            var previous = _datFileRepository.All().FirstOrDefault(d => d.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            var platformId = previous?.PlatformId ?? DatPlatformMatcher.Match(name, _platformRegistry.All());

            if (previous != null)
            {
                RemoveRoms(previous);
            }

            var dat = new DatFile
            {
                Name = name,
                Description = parsed.Description,
                Version = parsed.Version,
                Author = parsed.Author,
                Homepage = parsed.Homepage ?? parsed.Url,
                Source = DetectSource(parsed),
                PlatformId = platformId,
                FileName = fileName,
                SourcePath = sourcePath,
                SourceModified = sourceModified,
                GameCount = parsed.GameCount,
                RomCount = parsed.Roms.Count,
                Added = DateTime.UtcNow
            };

            _datFileRepository.Insert(dat);

            foreach (var batch in parsed.Roms.Chunk(InsertBatchSize))
            {
                foreach (var rom in batch)
                {
                    rom.DatFileId = dat.Id;
                }

                _datRomRepository.InsertMany(batch);
            }

            _logger.Info("Added DAT {0} ({1} games, {2} ROMs) for {3}", dat.Name, dat.GameCount, dat.RomCount, platformId ?? "no platform yet");

            return dat;
        }

        private static DatSource DetectSource(ParsedDat dat)
        {
            var text = string.Join(" ", dat.Homepage, dat.Url, dat.Author, dat.Name, dat.Description).ToLowerInvariant();

            if (text.Contains("no-intro"))
            {
                return DatSource.NoIntro;
            }

            if (text.Contains("redump"))
            {
                return DatSource.Redump;
            }

            return text.Contains("tosec") ? DatSource.Tosec : DatSource.Other;
        }

        private static void CopyLimited(Stream source, Stream destination, long limit)
        {
            var buffer = new byte[81920];
            long total = 0;
            int read;

            while ((read = source.Read(buffer, 0, buffer.Length)) > 0)
            {
                total += read;

                if (total > limit)
                {
                    throw new DatFormatException($"The file is larger than {limit / (1024 * 1024)} MiB");
                }

                destination.Write(buffer, 0, read);
            }
        }

        private sealed class LimitedStream : Stream
        {
            private readonly Stream _inner;
            private readonly long _limit;
            private long _read;

            public LimitedStream(Stream inner, long limit)
            {
                _inner = inner;
                _limit = limit;
            }

            public override bool CanRead => true;
            public override bool CanSeek => false;
            public override bool CanWrite => false;
            public override long Length => throw new NotSupportedException();
            public override long Position { get => _read; set => throw new NotSupportedException(); }

            public override int Read(byte[] buffer, int offset, int count)
            {
                var read = _inner.Read(buffer, offset, count);
                _read += read;

                if (_read > _limit)
                {
                    throw new DatFormatException($"The DAT is larger than {_limit / (1024 * 1024)} MiB");
                }

                return read;
            }

            public override void Flush()
            {
            }

            public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
            public override void SetLength(long value) => throw new NotSupportedException();
            public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        }
    }
}
