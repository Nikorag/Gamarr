using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace NzbDrone.Core.Parser
{
    // Title helpers shared by indexers and the queue. Game release titles are parsed by GameReleaseParser.
    public static class Parser
    {
        private static readonly Regex FileExtensionRegex = new(@"\.[a-z0-9]{2,8}$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex MultiRegex = new(@"[_. ](?<multi>multi)[_. ]", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        // Extensions a download client may leave on a title that are not part of the release name.
        private static readonly HashSet<string> DownloadExtensions = new()
        {
            ".nzb", ".torrent", ".par2", ".zip", ".7z", ".rar"
        };

        public static string RemoveFileExtension(string title)
        {
            return FileExtensionRegex.Replace(title, m => DownloadExtensions.Contains(m.Value.ToLowerInvariant()) ? string.Empty : m.Value);
        }

        public static bool HasMultipleLanguages(string title)
        {
            return MultiRegex.IsMatch(title);
        }
    }
}
