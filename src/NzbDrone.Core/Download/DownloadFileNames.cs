using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace NzbDrone.Core.Download
{
    public static class DownloadFileNames
    {
        private static readonly string[] BadCharacters = { "\\", "/", "<", ">", "?", "*", "|", "\"", ":" };
        private static readonly string[] GoodCharacters = { "+", "+", "", "", "!", "-", "", "", "-" };

        // File extensions a watch folder holds that are not downloads: the .torrent/.nzb files handed to the
        // client, and files still being written.
        private static readonly HashSet<string> NotDownloads = new(StringComparer.OrdinalIgnoreCase)
        {
            ".torrent", ".nzb", ".magnet", ".part", ".!qb", ".tmp", ".partial"
        };

        // Makes a release title safe to use as a file name (for the .torrent/.nzb files written for a release).
        public static string CleanFileName(string name)
        {
            var result = name;

            for (var i = 0; i < BadCharacters.Length; i++)
            {
                result = result.Replace(BadCharacters[i], GoodCharacters[i]);
            }

            return result.Trim(' ', '.');
        }

        public static bool IsHidden(string path)
        {
            return Path.GetFileName(path).StartsWith(".");
        }

        public static IEnumerable<string> DownloadedFiles(IEnumerable<string> files)
        {
            return files.Where(f => !IsHidden(f) && !NotDownloads.Contains(Path.GetExtension(f)));
        }

        public static IEnumerable<string> DownloadedFolders(IEnumerable<string> folders)
        {
            return folders.Where(f => !IsHidden(f));
        }
    }
}
