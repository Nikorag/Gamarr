using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NLog;
using SharpCompress.Archives;
using SharpCompress.Common;
using SharpCompress.Readers;

namespace NzbDrone.Core.Games.Import.Archives
{
    public class GameArchiveService : IGameArchiveService
    {
        private const int BufferSize = 81920;

        private readonly Logger _logger;

        public GameArchiveService(Logger logger)
        {
            _logger = logger;
        }

        public bool IsArchive(string path)
        {
            return ArchiveVolumes.IsArchive(path);
        }

        public List<string> GetVolumes(string path)
        {
            return ArchiveVolumes.GetVolumes(path);
        }

        public ArchiveInspection Inspect(string path, ArchiveLimits limits)
        {
            limits ??= ArchiveLimits.Default;

            var inspection = new ArchiveInspection();

            try
            {
                var volumes = GetVolumes(path);
                inspection.CompressedSize = volumes.Sum(v => new FileInfo(v).Length);

                using (var archive = OpenArchive(volumes))
                {
                    var rules = new ArchiveEntryRules(archive.Type, limits);

                    foreach (var entry in archive.Entries)
                    {
                        var relativePath = rules.Check(entry);

                        if (relativePath != null)
                        {
                            inspection.Entries.Add(new ArchiveEntryInfo
                            {
                                Path = relativePath,
                                Size = entry.Size,
                                Crc32 = entry.Crc != 0 || entry.Size == 0 ? entry.Crc : null
                            });
                        }
                    }

                    rules.CheckRatio(rules.UncompressedSize, inspection.CompressedSize);

                    inspection.UncompressedSize = rules.UncompressedSize;
                }

                inspection.IsSafe = true;
            }
            catch (ArchiveRejectedException ex)
            {
                Reject(inspection, path, ex.Message);
            }
            catch (Exception ex)
            {
                Reject(inspection, path, "Archive could not be read: " + ex.Message);
            }

            return inspection;
        }

        public List<string> Extract(string path, string destinationFolder, ArchiveLimits limits)
        {
            limits ??= ArchiveLimits.Default;

            if (string.IsNullOrWhiteSpace(destinationFolder))
            {
                throw new ArchiveRejectedException("No destination folder given");
            }

            var destination = Path.GetFullPath(destinationFolder);

            if (File.Exists(destination))
            {
                throw new ArchiveRejectedException($"Destination '{destination}' is a file");
            }

            var destinationExisted = Directory.Exists(destination);

            if (destinationExisted && Directory.EnumerateFileSystemEntries(destination).Any())
            {
                throw new ArchiveRejectedException($"Destination '{destination}' is not empty");
            }

            var inspection = Inspect(path, limits);

            if (!inspection.IsSafe)
            {
                throw new ArchiveRejectedException(inspection.Problem);
            }

            var extracted = new List<string>();

            try
            {
                Directory.CreateDirectory(destination);

                var expected = new HashSet<string>(inspection.Entries.Select(e => e.Path), StringComparer.Ordinal);
                var volumes = GetVolumes(path);

                using (var archive = OpenArchive(volumes))
                {
                    var rules = new ArchiveEntryRules(archive.Type, limits);
                    var written = new Counter();

                    void WriteEntry(IEntry entry, Func<Stream> openStream)
                    {
                        var relativePath = rules.Check(entry);

                        if (relativePath == null)
                        {
                            var folder = ArchiveEntryRules.NormalisePath(entry.Key);

                            if (folder.Length > 0)
                            {
                                Directory.CreateDirectory(ResolveTarget(destination, folder, entry.Key));
                            }

                            return;
                        }

                        var target = ResolveTarget(destination, relativePath, entry.Key);

                        if (!expected.Remove(relativePath))
                        {
                            throw new ArchiveRejectedException($"Entry '{entry.Key}' was not in the archive's directory");
                        }

                        Directory.CreateDirectory(Path.GetDirectoryName(target));
                        extracted.Add(target);

                        using (var input = openStream())
                        using (var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None, BufferSize))
                        {
                            Copy(input, output, entry, limits, written, inspection.CompressedSize);
                        }
                    }

                    if (archive.IsSolid || archive.Type == ArchiveType.SevenZip)
                    {
                        using (var reader = archive.ExtractAllEntries())
                        {
                            while (reader.MoveToNextEntry())
                            {
                                WriteEntry(reader.Entry, reader.OpenEntryStream);
                            }
                        }
                    }
                    else
                    {
                        foreach (var entry in archive.Entries)
                        {
                            WriteEntry(entry, entry.OpenEntryStream);
                        }
                    }

                    if (expected.Any())
                    {
                        throw new ArchiveRejectedException($"Entry '{expected.First()}' was listed but not extracted");
                    }

                    rules.CheckRatio(written.Value, inspection.CompressedSize);
                }

                _logger.Debug("Extracted {0} file(s) from '{1}' to '{2}'", extracted.Count, path, destination);

                return extracted;
            }
            catch (Exception ex)
            {
                CleanUp(destination, destinationExisted);

                if (ex is ArchiveRejectedException)
                {
                    _logger.Warn("Extraction of '{0}' rejected: {1}", path, ex.Message);
                    throw;
                }

                _logger.Warn(ex, "Extraction of '{0}' failed", path);
                throw new ArchiveRejectedException("Archive could not be extracted: " + ex.Message, ex);
            }
        }

        private static IArchive OpenArchive(List<string> volumes)
        {
            var options = new ReaderOptions { LookForHeader = false };

            var archive = volumes.Count == 1
                ? ArchiveFactory.OpenArchive(new FileInfo(volumes[0]), options)
                : ArchiveFactory.OpenArchive(volumes.Select(v => new FileInfo(v)).ToList(), options);

            if (!ArchiveEntryRules.IsSupported(archive.Type))
            {
                archive.Dispose();
                throw new ArchiveRejectedException($"Archive type {archive.Type} is not supported");
            }

            try
            {
                if (archive.IsEncrypted)
                {
                    throw new ArchiveRejectedException("Archive is encrypted");
                }
            }
            catch
            {
                archive.Dispose();
                throw;
            }

            return archive;
        }

        private static string ResolveTarget(string destination, string relativePath, string key)
        {
            var root = destination.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            var target = Path.GetFullPath(Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar)));

            if (!target.StartsWith(root, StringComparison.Ordinal) || target.Length == root.Length)
            {
                throw new ArchiveRejectedException($"Entry '{key}' escapes the archive");
            }

            return target;
        }

        private static void Copy(Stream input, Stream output, IEntry entry, ArchiveLimits limits, Counter written, long compressedSize)
        {
            var buffer = new byte[BufferSize];
            long entryBytes = 0;
            int read;

            while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
            {
                entryBytes += read;
                written.Value += read;

                if (entryBytes > entry.Size)
                {
                    throw new ArchiveRejectedException($"Entry '{entry.Key}' is larger than its declared size of {entry.Size} bytes");
                }

                if (written.Value > limits.MaxUncompressedBytes)
                {
                    throw new ArchiveRejectedException($"Archive expands to more than {limits.MaxUncompressedBytes} bytes");
                }

                if (written.Value > limits.RatioCheckMinBytes && (double)written.Value / Math.Max(1, compressedSize) > limits.MaxCompressionRatio)
                {
                    throw new ArchiveRejectedException($"Archive compression ratio exceeds the limit of {limits.MaxCompressionRatio}");
                }

                output.Write(buffer, 0, read);
            }

            if (entryBytes != entry.Size)
            {
                throw new ArchiveRejectedException($"Entry '{entry.Key}' is {entryBytes} bytes but declared {entry.Size} bytes");
            }
        }

        private void CleanUp(string destination, bool destinationExisted)
        {
            try
            {
                if (!Directory.Exists(destination))
                {
                    return;
                }

                if (!destinationExisted)
                {
                    Directory.Delete(destination, true);
                    return;
                }

                foreach (var file in Directory.EnumerateFiles(destination))
                {
                    File.Delete(file);
                }

                foreach (var folder in Directory.EnumerateDirectories(destination))
                {
                    Directory.Delete(folder, true);
                }
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Unable to clean up partial extraction in '{0}'", destination);
            }
        }

        private void Reject(ArchiveInspection inspection, string path, string problem)
        {
            _logger.Debug("Archive '{0}' rejected: {1}", path, problem);

            inspection.IsSafe = false;
            inspection.Problem = problem;
            inspection.Entries = new List<ArchiveEntryInfo>();
            inspection.UncompressedSize = 0;
        }

        private class Counter
        {
            public long Value { get; set; }
        }
    }
}
