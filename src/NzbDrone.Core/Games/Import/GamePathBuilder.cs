using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.Platforms;
using NzbDrone.Core.RootFolders;

namespace NzbDrone.Core.Games.Import
{
    // Where imported games go, from the root folder's layout (ADR 0007).
    public interface IGamePathBuilder
    {
        string GetPlatformFolder(RootFolder rootFolder, PlatformDefinition platform);

        // The folder new files of a platform release are placed relative to: its existing path, or its platform folder.
        string GetReleaseBasePath(PlatformRelease platformRelease);

        string GetSetFolderName(string setName);
    }

    public class GamePathBuilder : IGamePathBuilder
    {
        public static readonly string[] CustomTokens = { "{PlatformId}", "{PlatformName}", "{PlatformShortName}", "{EmuDeckFolder}", "{RomMSlug}", "{Manufacturer}" };

        private static readonly Regex TokenRegex = new(@"\{(?<token>[a-z]+)\}", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly char[] InvalidChars = Path.GetInvalidFileNameChars().Concat(new[] { '<', '>', ':', '"', '/', '\\', '|', '?', '*' }).Distinct().ToArray();

        private readonly IRootFolderService _rootFolderService;
        private readonly IPlatformRegistry _platformRegistry;

        public GamePathBuilder(IRootFolderService rootFolderService, IPlatformRegistry platformRegistry)
        {
            _rootFolderService = rootFolderService;
            _platformRegistry = platformRegistry;
        }

        public string GetPlatformFolder(RootFolder rootFolder, PlatformDefinition platform)
        {
            var relative = GetRelativePlatformFolder(rootFolder.Layout, rootFolder.CustomPlatformFolder, platform);

            return Path.Combine(rootFolder.Path, relative);
        }

        public string GetReleaseBasePath(PlatformRelease platformRelease)
        {
            if (platformRelease.Path.IsNotNullOrWhiteSpace())
            {
                return platformRelease.Path;
            }

            var platform = _platformRegistry.Find(platformRelease.PlatformId) ??
                           throw new InvalidOperationException($"Unknown platform '{platformRelease.PlatformId}'");

            // A root folder that has since been removed from settings keeps the default layout.
            var rootFolder = _rootFolderService.All().FirstOrDefault(r => r.Path.PathEquals(platformRelease.RootFolderPath)) ??
                             new RootFolder { Path = platformRelease.RootFolderPath, Layout = LibraryLayout.EmuDeck };

            return GetPlatformFolder(rootFolder, platform);
        }

        public string GetSetFolderName(string setName)
        {
            return CleanFileName(setName);
        }

        public static string GetRelativePlatformFolder(LibraryLayout layout, string customTemplate, PlatformDefinition platform)
        {
            var emuDeck = platform.EmuDeckFolder.IsNotNullOrWhiteSpace() ? platform.EmuDeckFolder : platform.Id;
            var romM = platform.RomMSlug.IsNotNullOrWhiteSpace() ? platform.RomMSlug : platform.Id;

            switch (layout)
            {
                case LibraryLayout.RomM:
                    return Path.Combine("roms", romM);
                case LibraryLayout.Combined:
                    return Path.Combine("roms", emuDeck);
                case LibraryLayout.Custom:
                    return BuildCustomFolder(customTemplate, platform);
                default:
                    return emuDeck;
            }
        }

        // Problems with a custom platform folder template; empty when it can be used.
        public static List<string> ValidateCustomTemplate(string template)
        {
            var problems = new List<string>();

            if (template.IsNullOrWhiteSpace())
            {
                problems.Add("A custom layout needs a platform folder template");
                return problems;
            }

            var unknown = TokenRegex.Matches(template)
                .Select(m => m.Value)
                .Where(t => !CustomTokens.Contains(t, StringComparer.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (unknown.Any())
            {
                problems.Add($"Unknown token(s): {string.Join(", ", unknown)}");
            }

            if (!TokenRegex.IsMatch(template))
            {
                problems.Add("The template must contain a platform token, or every platform would share one folder");
            }

            var segments = template.Split('/', '\\');

            if (Path.IsPathRooted(template) || template.StartsWith('/') || template.StartsWith('\\') || segments.Any(s => s.Trim() == ".." || s.Trim() == "."))
            {
                problems.Add("The template must be a folder inside the root folder");
            }

            return problems;
        }

        private static string BuildCustomFolder(string template, PlatformDefinition platform)
        {
            if (ValidateCustomTemplate(template).Any())
            {
                // Invalid templates are refused when saved; fall back rather than write outside the root folder.
                return platform.EmuDeckFolder.IsNotNullOrWhiteSpace() ? platform.EmuDeckFolder : platform.Id;
            }

            var segments = template.Split('/', '\\')
                .Select(segment => TokenRegex.Replace(segment, m => TokenValue(m.Groups["token"].Value, platform)))
                .Select(CleanFileName)
                .Where(segment => segment.IsNotNullOrWhiteSpace());

            return Path.Combine(segments.ToArray());
        }

        private static string TokenValue(string token, PlatformDefinition platform)
        {
            switch (token.ToLowerInvariant())
            {
                case "platformid":
                    return platform.Id;
                case "platformname":
                    return platform.Name;
                case "platformshortname":
                    return platform.ShortName.IsNotNullOrWhiteSpace() ? platform.ShortName : platform.Name;
                case "emudeckfolder":
                    return platform.EmuDeckFolder.IsNotNullOrWhiteSpace() ? platform.EmuDeckFolder : platform.Id;
                case "rommslug":
                    return platform.RomMSlug.IsNotNullOrWhiteSpace() ? platform.RomMSlug : platform.Id;
                case "manufacturer":
                    return platform.Manufacturer ?? string.Empty;
                default:
                    return string.Empty;
            }
        }

        // Safe on every filesystem Gamarr runs on: no reserved characters, no trailing dots or spaces.
        public static string CleanFileName(string name)
        {
            if (name.IsNullOrWhiteSpace())
            {
                return string.Empty;
            }

            var builder = new StringBuilder(name.Length);

            foreach (var c in name)
            {
                builder.Append(InvalidChars.Contains(c) || char.IsControl(c) ? ' ' : c);
            }

            var cleaned = Regex.Replace(builder.ToString(), @"\s{2,}", " ").Trim().TrimEnd('.', ' ');

            return cleaned == ".." || cleaned == "." ? string.Empty : cleaned;
        }
    }
}
