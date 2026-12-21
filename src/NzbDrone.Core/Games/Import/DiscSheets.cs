using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using NzbDrone.Common.Extensions;

namespace NzbDrone.Core.Games.Import
{
    // Reads the files a cue sheet, GDI sheet or m3u playlist points at, and writes playlists for multi-disc sets.
    public static class DiscSheets
    {
        // Sheets are small text files; anything larger is not a sheet and is not read into memory.
        private const long MaxSheetBytes = 1024 * 1024;

        private static readonly Regex CueFileRegex = new(@"^\s*FILE\s+(?:""(?<name>[^""]+)""|(?<name>\S+))\s+\S+\s*$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        // GDI track line: <track> <lba> <type> <sector size> <file name, quoted when it has spaces> <offset>
        private static readonly Regex GdiTrackRegex = new(@"^\s*\d+\s+\d+\s+\d+\s+\d+\s+(?:""(?<name>[^""]+)""|(?<name>\S+))\s+-?\d+\s*$", RegexOptions.Compiled);

        public static List<string> ReadReferences(string sheetPath, Func<string, string> readAllText)
        {
            var extension = Path.GetExtension(sheetPath).ToLowerInvariant();
            var text = readAllText(sheetPath);
            var lines = text.Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.None);

            switch (extension)
            {
                case ".cue":
                    return lines.Select(l => CueFileRegex.Match(l))
                                .Where(m => m.Success)
                                .Select(m => m.Groups["name"].Value)
                                .ToList();
                case ".gdi":
                    return lines.Skip(1)
                                .Select(l => GdiTrackRegex.Match(l))
                                .Where(m => m.Success)
                                .Select(m => m.Groups["name"].Value)
                                .ToList();
                case ".m3u":
                    return lines.Select(l => l.Trim())
                                .Where(l => l.IsNotNullOrWhiteSpace() && !l.StartsWith('#'))
                                .ToList();
                case ".ccd":
                    // CloneCD sheets name no files: the image and sub-channel files share the sheet's name.
                    var baseName = Path.GetFileNameWithoutExtension(sheetPath);
                    return new List<string> { baseName + ".img" };
                default:
                    return new List<string>();
            }
        }

        public static bool IsTooLargeForSheet(long size) => size > MaxSheetBytes;

        // A reference is resolved against the sheet's folder; it must not leave the set (no rooted paths or "..").
        public static bool IsSafeReference(string reference)
        {
            if (reference.IsNullOrWhiteSpace() || Path.IsPathRooted(reference) || reference.StartsWith('/') || reference.StartsWith('\\'))
            {
                return false;
            }

            return !reference.Split('/', '\\').Any(segment => segment == "..");
        }

        // One line per disc, in disc order: each disc's cue sheet when it has one, else its image or ROM.
        public static string BuildPlaylist(IEnumerable<GameFilePart> parts, string playlistFolderRelativePath)
        {
            var builder = new StringBuilder();

            foreach (var disc in parts.Where(p => p.DiscNumber > 0).GroupBy(p => p.DiscNumber).OrderBy(g => g.Key))
            {
                var entry = disc.FirstOrDefault(p => p.Role == GameFilePartRole.CueSheet) ??
                            disc.FirstOrDefault(p => p.Role is GameFilePartRole.DiscImage or GameFilePartRole.Rom) ??
                            disc.First();

                var relative = playlistFolderRelativePath.IsNullOrWhiteSpace()
                    ? entry.RelativePath
                    : Path.GetRelativePath(playlistFolderRelativePath, entry.RelativePath);

                builder.Append(relative.Replace('\\', '/')).Append('\n');
            }

            return builder.ToString();
        }
    }
}
