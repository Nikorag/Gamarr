using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace NzbDrone.Core.Games.Import.Archives
{
    // Works out which files make up an archive from their names: x.part1.rar, x.part2.rar ... or x.rar, x.r00, x.r01 ... x.s00 ...
    internal static class ArchiveVolumes
    {
        private static readonly Regex PartRarRegex = new Regex(@"^(?<base>.+)\.part(?<number>\d+)\.rar$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex OldStyleVolumeRegex = new Regex(@"^(?<base>.+)\.(?<letter>[r-z])(?<number>\d{2})$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly HashSet<string> ArchiveExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".zip", ".7z", ".rar" };

        public static bool IsArchive(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return false;
            }

            var fileName = Path.GetFileName(path);

            if (!ArchiveExtensions.Contains(Path.GetExtension(fileName)))
            {
                return false;
            }

            var partMatch = PartRarRegex.Match(fileName);

            if (partMatch.Success)
            {
                return ParseNumber(partMatch.Groups["number"].Value) == 1;
            }

            return true;
        }

        public static List<string> GetVolumes(string path)
        {
            var fileName = Path.GetFileName(path);
            var folder = Path.GetDirectoryName(path);
            var siblings = ListFolder(folder);

            var partMatch = PartRarRegex.Match(fileName);

            if (partMatch.Success)
            {
                var baseName = partMatch.Groups["base"].Value;
                var width = partMatch.Groups["number"].Value.Length;
                var volumes = new List<string>();

                for (var number = 1; ; number++)
                {
                    var name = string.Format(CultureInfo.InvariantCulture, "{0}.part{1}.rar", baseName, number.ToString(CultureInfo.InvariantCulture).PadLeft(width, '0'));
                    var found = Find(folder, siblings, name);

                    if (found == null)
                    {
                        break;
                    }

                    volumes.Add(found);
                }

                if (!volumes.Any(v => string.Equals(Path.GetFileName(v), fileName, StringComparison.OrdinalIgnoreCase)))
                {
                    return new List<string> { path };
                }

                return volumes;
            }

            string firstVolumeName = null;

            if (string.Equals(Path.GetExtension(fileName), ".rar", StringComparison.OrdinalIgnoreCase))
            {
                firstVolumeName = fileName;
            }
            else
            {
                var oldStyleMatch = OldStyleVolumeRegex.Match(fileName);

                if (oldStyleMatch.Success)
                {
                    firstVolumeName = oldStyleMatch.Groups["base"].Value + ".rar";
                }
            }

            if (firstVolumeName == null)
            {
                return new List<string> { path };
            }

            var firstVolume = string.Equals(firstVolumeName, fileName, StringComparison.OrdinalIgnoreCase) ? path : Find(folder, siblings, firstVolumeName);

            if (firstVolume == null)
            {
                return new List<string> { path };
            }

            var result = new List<string> { firstVolume };
            var stem = Path.GetFileNameWithoutExtension(firstVolumeName);

            for (var letter = 'r'; letter <= 'z'; letter++)
            {
                for (var number = 0; number < 100; number++)
                {
                    var name = string.Format(CultureInfo.InvariantCulture, "{0}.{1}{2:00}", stem, letter, number);
                    var found = Find(folder, siblings, name);

                    if (found == null)
                    {
                        return result;
                    }

                    result.Add(found);
                }
            }

            return result;
        }

        private static int ParseNumber(string value)
        {
            return int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : -1;
        }

        private static Dictionary<string, string> ListFolder(string folder)
        {
            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            try
            {
                var directory = string.IsNullOrEmpty(folder) ? "." : folder;

                if (!Directory.Exists(directory))
                {
                    return result;
                }

                foreach (var file in Directory.EnumerateFiles(directory))
                {
                    result.TryAdd(Path.GetFileName(file), Path.GetFileName(file));
                }
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }

            return result;
        }

        private static string Find(string folder, Dictionary<string, string> siblings, string name)
        {
            if (!siblings.TryGetValue(name, out var actualName))
            {
                return null;
            }

            return string.IsNullOrEmpty(folder) ? actualName : Path.Combine(folder, actualName);
        }
    }
}
