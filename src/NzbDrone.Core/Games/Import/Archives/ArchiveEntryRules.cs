using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using SharpCompress.Common;

namespace NzbDrone.Core.Games.Import.Archives
{
    // The per-entry and whole-archive safety rules, shared by inspection and extraction.
    internal class ArchiveEntryRules
    {
        private const int UnixFileTypeMask = 0xF000;
        private const int UnixSymbolicLink = 0xA000;
        private const int SevenZipUnixExtension = 0x8000;
        private const int WindowsReparsePoint = 0x400;

        private static readonly Regex DriveLetterRegex = new Regex(@"^[A-Za-z]:", RegexOptions.Compiled);

        private readonly ArchiveType _type;
        private readonly ArchiveLimits _limits;
        private readonly HashSet<string> _files = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public ArchiveEntryRules(ArchiveType type, ArchiveLimits limits)
        {
            _type = type;
            _limits = limits;
        }

        public int EntryCount { get; private set; }
        public long UncompressedSize { get; private set; }

        public static bool IsSupported(ArchiveType type)
        {
            return type == ArchiveType.Zip || type == ArchiveType.SevenZip || type == ArchiveType.Rar;
        }

        // Checks one entry and returns its normalised relative path (null for directories), or throws ArchiveRejectedException.
        public string Check(IEntry entry)
        {
            EntryCount++;

            if (EntryCount > _limits.MaxEntries)
            {
                throw new ArchiveRejectedException($"Archive has more than {_limits.MaxEntries} entries");
            }

            var key = entry.Key;
            var path = NormalisePath(key);

            if (IsLink(entry))
            {
                throw new ArchiveRejectedException($"Entry '{key}' is a link");
            }

            if (entry.IsEncrypted)
            {
                throw new ArchiveRejectedException($"Entry '{key}' is encrypted");
            }

            var parentFolders = ParentFolders(path).ToList();

            if (entry.IsDirectory)
            {
                if (path.Length > 0)
                {
                    parentFolders.Add(path);
                }

                AddFolders(key, parentFolders);

                return null;
            }

            if (path.Length == 0)
            {
                throw new ArchiveRejectedException($"Entry '{key}' has no file name");
            }

            if (entry.Size < 0)
            {
                throw new ArchiveRejectedException($"Entry '{key}' has an unknown size");
            }

            if (_folders.Contains(path) || !_files.Add(path))
            {
                throw new ArchiveRejectedException($"Entry '{key}' collides with another entry (names that differ only by case are not allowed)");
            }

            AddFolders(key, parentFolders);
            AddBytes(entry.Size);

            return path;
        }

        public void AddBytes(long bytes)
        {
            UncompressedSize += bytes;

            if (UncompressedSize > _limits.MaxUncompressedBytes)
            {
                throw new ArchiveRejectedException($"Archive expands to more than {_limits.MaxUncompressedBytes} bytes");
            }
        }

        public void CheckRatio(long uncompressedSize, long compressedSize)
        {
            if (uncompressedSize <= _limits.RatioCheckMinBytes)
            {
                return;
            }

            var ratio = (double)uncompressedSize / Math.Max(1, compressedSize);

            if (ratio > _limits.MaxCompressionRatio)
            {
                throw new ArchiveRejectedException($"Archive compression ratio {ratio:0.#} exceeds the limit of {_limits.MaxCompressionRatio}");
            }
        }

        public static string NormalisePath(string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                throw new ArchiveRejectedException("Archive contains an entry without a name");
            }

            if (key.Any(char.IsControl))
            {
                throw new ArchiveRejectedException($"Entry '{key}' contains control characters");
            }

            var slashed = key.Replace('\\', '/');

            if (slashed.StartsWith("/") || DriveLetterRegex.IsMatch(slashed))
            {
                throw new ArchiveRejectedException($"Entry '{key}' has an absolute path");
            }

            if (slashed.Contains(':'))
            {
                throw new ArchiveRejectedException($"Entry '{key}' contains ':'");
            }

            var segments = new List<string>();

            foreach (var segment in slashed.Split('/'))
            {
                if (segment.Length == 0 || segment == ".")
                {
                    continue;
                }

                if (segment.Trim().Trim('.').Length == 0)
                {
                    throw new ArchiveRejectedException($"Entry '{key}' escapes the archive");
                }

                segments.Add(segment);
            }

            return string.Join("/", segments);
        }

        private bool IsLink(IEntry entry)
        {
            if (!string.IsNullOrEmpty(entry.LinkTarget))
            {
                return true;
            }

            var attributes = _type == ArchiveType.SevenZip ? SevenZipAttributes(entry) ?? entry.Attrib : entry.Attrib;

            if (!attributes.HasValue)
            {
                return false;
            }

            var value = attributes.Value;
            var highMode = (int)((value >> 16) & UnixFileTypeMask);

            switch (_type)
            {
                case ArchiveType.Zip:
                    // Unix mode lives in the high 16 bits of the external attributes.
                    return highMode == UnixSymbolicLink;
                case ArchiveType.SevenZip:
                    return (value & WindowsReparsePoint) != 0 ||
                           ((value & SevenZipUnixExtension) != 0 && highMode == UnixSymbolicLink);
                case ArchiveType.Rar:
                    // Unix hosts store the mode directly in the attributes.
                    return (value & UnixFileTypeMask) == UnixSymbolicLink || highMode == UnixSymbolicLink;
                default:
                    return false;
            }
        }

        // SharpCompress masks IEntry.Attrib for 7z to the low 16 bits, which drops the unix mode that 7-Zip and libarchive store in the
        // high bits. The full value is only kept on the internal file header, so read it from there. If a future SharpCompress version
        // renames these members this returns null and the unix symlink check falls back to the masked value; the tests cover this.
        private static long? SevenZipAttributes(IEntry entry)
        {
            try
            {
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

                var filePart = entry.GetType().GetProperty("FilePart", flags)?.GetValue(entry);
                var header = filePart?.GetType().GetProperty("Header", flags)?.GetValue(filePart);
                var extended = header?.GetType().GetProperty("ExtendedAttrib", flags)?.GetValue(header);

                return extended == null ? null : Convert.ToInt64(extended);
            }
            catch (Exception)
            {
                return null;
            }
        }

        private void AddFolders(string key, IEnumerable<string> folders)
        {
            foreach (var folder in folders)
            {
                if (_files.Contains(folder))
                {
                    throw new ArchiveRejectedException($"Entry '{key}' collides with another entry (a file and a folder share a name)");
                }

                _folders.Add(folder);
            }
        }

        private static IEnumerable<string> ParentFolders(string path)
        {
            var index = path.IndexOf('/');

            while (index > 0)
            {
                yield return path.Substring(0, index);
                index = path.IndexOf('/', index + 1);
            }
        }
    }
}
