using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.Games.LibraryScan;
using NzbDrone.Core.Languages;
using NzbDrone.Core.Parser;
using NzbDrone.Core.Platforms;

namespace NzbDrone.Core.Games.Releases
{
    public interface IGameReleaseParser
    {
        ParsedGameRelease Parse(string releaseTitle);
    }

    // Reads indexer release titles in the two shapes they come in:
    //   tagged (DAT style): "Super Mario 64 (USA)", "[N64] Legend of Zelda, The (Europe) (Rev 1) [!]"
    //   scene:              "God.of.War.II.USA.PS2.DVD9-GROUP", "Metroid Prime Trilogy NTSC WII-ABSTRAKT"
    // It never guesses a game: it only describes the release. Matching to the library is GameReleaseMatcher's job.
    public class GameReleaseParser : IGameReleaseParser
    {
        private static readonly Regex TagRegex = new(@"\(([^()]*)\)|\[([^\[\]]*)\]", RegexOptions.Compiled);

        // "[Hack by Someone]", "(ROM Hack v1.2)", "(Hacked)": credit tags that make a release a hack.
        private static readonly Regex HackTagRegex = new(@"^(?:rom\s*)?hack(?:ed)?\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex SceneGroupRegex = new(@"-(?<group>[A-Za-z0-9]{2,})$", RegexOptions.Compiled);
        private static readonly Regex SceneSeparatorRegex = new(@"[._ ]+", RegexOptions.Compiled);
        private static readonly Regex WhitespaceRegex = new(@"\s{2,}", RegexOptions.Compiled);
        private static readonly Regex VersionRegex = new(@"^v\d+(?:\.\d+)*[a-z]?$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex DiscTokenRegex = new(@"^(?:disc|disk|cd|dvd)(\d{1,2})$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex TosecRegex = new(@"\((?:19|20)\d\d(?:-\d\d){0,2}\)\s*\(", RegexOptions.Compiled);
        private static readonly Regex GoodToolsRegionRegex = new(@"\((?:U|E|J|W|UE|JU|JUE|A|B|K|F|G)\)", RegexOptions.Compiled);
        private static readonly Regex GoodToolsCodeRegex = new(@"\[(?:!|[abfhopt]\d*[a-zA-Z]{0,2}|T[+-][^\]]*)\]", RegexOptions.Compiled);
        private static readonly Regex LanguageListRegex = new(@"^[A-Z][a-z](?:-[A-Z][a-z])?(?:\s*[,+]\s*[A-Z][a-z](?:-[A-Z][a-z])?)*$", RegexOptions.Compiled);
        private static readonly Regex EditionRegex = new(@"\b(?:edition|director'?s cut|game of the year|goty|platinum|player'?s choice|greatest hits|collector'?s|limited|special|definitive|remaster(?:ed)?)\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Dictionary<string, GameReleaseFormat> ExtensionFormats = new(StringComparer.OrdinalIgnoreCase)
        {
            { ".iso", GameReleaseFormat.Iso },
            { ".cue", GameReleaseFormat.BinCue },
            { ".bin", GameReleaseFormat.BinCue },
            { ".chd", GameReleaseFormat.Chd },
            { ".rvz", GameReleaseFormat.Rvz },
            { ".cso", GameReleaseFormat.Cso },
            { ".pbp", GameReleaseFormat.Pbp },
            { ".wbfs", GameReleaseFormat.Wbfs },
            { ".gdi", GameReleaseFormat.Gdi },
            { ".nsp", GameReleaseFormat.Nsp },
            { ".xci", GameReleaseFormat.Xci },
            { ".nsz", GameReleaseFormat.Nsz },
            { ".cia", GameReleaseFormat.Cia },
            { ".pkg", GameReleaseFormat.Pkg }
        };

        private static readonly HashSet<string> ArchiveExtensions = new(StringComparer.OrdinalIgnoreCase) { ".zip", ".7z", ".rar" };

        // Tokens scene groups and indexers use for platforms. Two-letter tokens that are also ordinary
        // title words (DS, GB, GC, DC, GG, MD, NS, WS) only count where they cannot be part of the title.
        private static readonly Dictionary<string, string> PlatformTokens = new(StringComparer.OrdinalIgnoreCase)
        {
            { "NES", "nes" }, { "FC", "nes" }, { "FAMICOM", "nes" },
            { "SNES", "snes" }, { "SFC", "snes" },
            { "N64", "n64" },
            { "GB", "gb" }, { "GBC", "gbc" }, { "GBA", "gba" },
            { "NDS", "nds" }, { "DS", "nds" }, { "3DS", "3ds" },
            { "NGC", "gc" }, { "GC", "gc" }, { "GCN", "gc" }, { "GAMECUBE", "gc" },
            { "WII", "wii" }, { "WIIU", "wiiu" },
            { "NSW", "switch" }, { "SWITCH", "switch" }, { "NS", "switch" },
            { "PSX", "psx" }, { "PS1", "psx" }, { "PS2", "ps2" }, { "PS3", "ps3" }, { "PSP", "psp" },
            { "PSV", "psvita" }, { "VITA", "psvita" },
            { "SMS", "sms" }, { "GEN", "genesis" }, { "MD", "genesis" }, { "GENESIS", "genesis" }, { "MEGADRIVE", "genesis" },
            { "SCD", "segacd" }, { "MEGACD", "segacd" }, { "32X", "sega32x" },
            { "SAT", "saturn" }, { "SATURN", "saturn" }, { "DC", "dreamcast" }, { "DREAMCAST", "dreamcast" },
            { "GG", "gamegear" },
            { "A2600", "atari2600" }, { "A5200", "atari5200" }, { "A7800", "atari7800" }, { "LYNX", "lynx" }, { "JAGUAR", "jaguar" },
            { "NEOGEO", "neogeo" }, { "MAME", "mame" },
            { "PCE", "pcengine" }, { "TG16", "pcengine" }, { "PCECD", "pcenginecd" },
            { "WS", "wonderswan" }, { "WSC", "wonderswancolor" },
            { "MSX", "msx" }, { "MSX2", "msx2" }, { "C64", "c64" }, { "AMIGA", "amiga" }, { "DOS", "dos" },
            { "PC", "win" }, { "WIN", "win" }, { "WINDOWS", "win" }, { "WIN64", "win" }, { "WIN32", "win" },
            { "MAC", "mac" }, { "MACOS", "mac" }, { "OSX", "mac" }, { "LINUX", "linux" },
            { "XBOX", "xbox" }, { "X360", "xbox360" }, { "XBOX360", "xbox360" }, { "XBOXONE", "xboxone" }, { "XB1", "xboxone" }, { "XONE", "xboxone" },
            { "XSX", "xboxseries" }, { "PS4", "ps4" }, { "PS5", "ps5" }, { "NS2", "switch2" }, { "SWITCH2", "switch2" }
        };

        private static readonly HashSet<string> AmbiguousPlatformTokens = new(StringComparer.OrdinalIgnoreCase) { "DS", "GB", "GC", "DC", "GG", "MD", "NS", "WS", "FC", "SAT", "GEN", "DOS", "PC", "WIN", "MAC" };

        private static readonly Dictionary<string, Region[]> SceneRegionTokens = new(StringComparer.OrdinalIgnoreCase)
        {
            { "USA", new[] { Region.Usa } }, { "US", new[] { Region.Usa } }, { "NTSC", new[] { Region.Usa } }, { "NTSC-U", new[] { Region.Usa } }, { "NTSCU", new[] { Region.Usa } },
            { "EUR", new[] { Region.Europe } }, { "EU", new[] { Region.Europe } }, { "EUROPE", new[] { Region.Europe } }, { "PAL", new[] { Region.Europe } },
            { "JPN", new[] { Region.Japan } }, { "JAP", new[] { Region.Japan } }, { "JP", new[] { Region.Japan } }, { "JAPAN", new[] { Region.Japan } }, { "NTSC-J", new[] { Region.Japan } }, { "NTSCJ", new[] { Region.Japan } },
            { "UK", new[] { Region.UnitedKingdom } }, { "GER", new[] { Region.Germany } }, { "FRA", new[] { Region.France } }, { "ITA", new[] { Region.Italy } },
            { "SPA", new[] { Region.Spain } }, { "ESP", new[] { Region.Spain } }, { "KOR", new[] { Region.Korea } }, { "CHN", new[] { Region.China } },
            { "ASIA", new[] { Region.Asia } }, { "AUS", new[] { Region.Australia } }, { "WORLD", new[] { Region.World } }, { "RF", new[] { Region.World } }
        };

        private static readonly HashSet<string> VideoStandardTokens = new(StringComparer.OrdinalIgnoreCase) { "PAL", "NTSC", "NTSC-U", "NTSC-J", "NTSCU", "NTSCJ" };

        private static readonly Dictionary<string, Language> SceneLanguageTokens = new(StringComparer.OrdinalIgnoreCase)
        {
            { "ENG", Language.English }, { "ENGLISH", Language.English }, { "GERMAN", Language.German }, { "FRENCH", Language.French },
            { "SPANISH", Language.Spanish }, { "ITALIAN", Language.Italian }, { "JAPANESE", Language.Japanese }
        };

        private static readonly Dictionary<string, GameReleaseFormat> SceneFormatTokens = new(StringComparer.OrdinalIgnoreCase)
        {
            { "ISO", GameReleaseFormat.Iso }, { "DVD", GameReleaseFormat.Iso }, { "DVD5", GameReleaseFormat.Iso }, { "DVD9", GameReleaseFormat.Iso },
            { "CHD", GameReleaseFormat.Chd }, { "RVZ", GameReleaseFormat.Rvz }, { "CSO", GameReleaseFormat.Cso }, { "PBP", GameReleaseFormat.Pbp },
            { "WBFS", GameReleaseFormat.Wbfs }, { "GDI", GameReleaseFormat.Gdi }, { "NSP", GameReleaseFormat.Nsp }, { "XCI", GameReleaseFormat.Xci },
            { "NSZ", GameReleaseFormat.Nsz }, { "CIA", GameReleaseFormat.Cia }, { "PKG", GameReleaseFormat.Pkg }, { "BIN", GameReleaseFormat.BinCue },
            { "CUE", GameReleaseFormat.BinCue }, { "ROM", GameReleaseFormat.Rom }
        };

        private static readonly Dictionary<string, RomReleaseFlags> SceneFlagTokens = new(StringComparer.OrdinalIgnoreCase)
        {
            { "PROTO", RomReleaseFlags.Prototype }, { "PROTOTYPE", RomReleaseFlags.Prototype }, { "BETA", RomReleaseFlags.Beta },
            { "DEMO", RomReleaseFlags.Demo }, { "HACK", RomReleaseFlags.Hack }, { "HOMEBREW", RomReleaseFlags.Homebrew },
            { "UNL", RomReleaseFlags.Unlicensed }, { "PIRATE", RomReleaseFlags.Pirate }, { "TRAINER", RomReleaseFlags.Trained },
            { "RIP", RomReleaseFlags.Incomplete }, { "TRIMMED", RomReleaseFlags.Incomplete }
        };

        // Scene housekeeping tokens: metadata, but they say nothing about the game.
        private static readonly HashSet<string> SceneNoiseTokens = new(StringComparer.OrdinalIgnoreCase)
        {
            "PROPER", "REPACK", "READNFO", "NFOFIX", "DIRFIX", "FIX", "INTERNAL", "MULTI", "MULTI2", "MULTI3", "MULTI4", "MULTI5", "MULTI6", "MULTI7", "MULTI8", "MULTI9", "MULTI10", "REGION", "FREE", "CLONE", "DUAL"
        };

        private static readonly (GameReleaseContentType Type, Regex Pattern)[] ContentPatterns =
        {
            (GameReleaseContentType.Pack, Content(@"rom\s*sets?|full\s*set|complete\s*set|mega\s*pack|rom\s*pack|roms?\s*collection|\d{2,}\s*games|(?:no-?intro|redump|tosec)\s*(?:set|romset|\d{4}|\(\d{4})")),
            (GameReleaseContentType.Soundtrack, Content(@"ost|soundtracks?|original\s*sound\s*track|game\s*music|music|flac|mp3|vgm|vgz")),
            (GameReleaseContentType.Manual, Content(@"manuals?|instruction\s*booklets?|booklets?|scans?")),
            (GameReleaseContentType.Artwork, Content(@"art\s*book|artbook|box\s*art|boxart|covers?|wallpapers?")),
            (GameReleaseContentType.Guide, Content(@"strategy\s*guide|official\s*guide|walkthrough")),
            (GameReleaseContentType.Video, Content(@"trailers?|longplay|gameplay\s*video|x26[45]|h\.?26[45]|1080p|720p|2160p")),
            (GameReleaseContentType.Bios, Content(@"bios|firmware")),
            (GameReleaseContentType.Emulator, Content(@"emulators?|retroarch")),
            (GameReleaseContentType.Cheats, Content(@"cheats?|cheat\s*codes|action\s*replay\s*codes|gameshark\s*codes")),
            (GameReleaseContentType.Save, Content(@"save\s*files?|save\s*games?|savegames?|savedata|100%\s*save")),
            (GameReleaseContentType.Dlc, Content(@"dlcs?|season\s*pass|expansion\s*pass|expansion")),
            (GameReleaseContentType.Update, Content(@"update|updates")),
            (GameReleaseContentType.Patch, Content(@"patch|patches|ips|bps|xdelta|ups"))
        };

        private readonly IPlatformRegistry _platformRegistry;

        public GameReleaseParser(IPlatformRegistry platformRegistry)
        {
            _platformRegistry = platformRegistry;
        }

        private static Regex Content(string alternatives)
        {
            return new Regex($@"(?<![a-z0-9])(?:{alternatives})(?![a-z0-9])", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        }

        public ParsedGameRelease Parse(string releaseTitle)
        {
            var result = new ParsedGameRelease { ReleaseTitle = releaseTitle };
            var title = (releaseTitle ?? string.Empty).Trim();

            title = StripExtension(title, result);

            // "Game incl. all DLC" is the game itself, with its DLC: the words go before anything else reads them.
            var includesDlc = IncludesDlcRegex.Match(title);

            if (includesDlc.Success)
            {
                result.IncludesDlc = true;
                title = (title[..includesDlc.Index] + " " + title[(includesDlc.Index + includesDlc.Length)..]).Trim();
            }

            (result.ContentType, result.ContentMarker) = DetectContentType(title);

            if (title.Contains('(') || title.Contains('['))
            {
                ParseTagged(title, result);
            }
            else
            {
                ParseScene(title, result);
            }

            result.Title = WhitespaceRegex.Replace(result.Title ?? string.Empty, " ").Trim().TrimEnd('-', ':', ',').Trim();
            result.CleanTitle = GameTitleNormalizer.Clean(result.Title);
            result.Regions = result.Regions.Distinct().ToList();
            result.Languages = result.Languages.Distinct().ToList();

            if (result.Revision != null && result.Revision.StartsWith("v", StringComparison.OrdinalIgnoreCase))
            {
                result.Version = result.Revision;
                result.Revision = null;
            }

            if (result.IsComponent)
            {
                ParseComponent(result);
            }

            return result;
        }

        private string StripExtension(string title, ParsedGameRelease result)
        {
            // Archives first: "Game (USA).chd.7z" is still a CHD.
            for (var i = 0; i < 2; i++)
            {
                var extension = System.IO.Path.GetExtension(title);

                if (extension.IsNullOrWhiteSpace() || extension.Length > 6 || extension.Contains(' '))
                {
                    break;
                }

                if (ArchiveExtensions.Contains(extension))
                {
                    title = title[..^extension.Length];
                    continue;
                }

                if (ExtensionFormats.TryGetValue(extension, out var format))
                {
                    result.Format = format;
                    return title[..^extension.Length];
                }

                if (_platformRegistry.FindByExtension(extension).Any())
                {
                    result.Format = GameReleaseFormat.Rom;
                    return title[..^extension.Length];
                }

                break;
            }

            return title;
        }

        private static readonly Regex IncludesDlcRegex = new(@"(?<![a-z0-9])(?:incl(?:uding|\.)?|with|plus|\+)[\s._-]*(?:all[\s._-]*)?(?:the[\s._-]*)?dlcs?(?![a-z0-9])", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex ComponentWordRegex = new(@"(?<![a-z0-9])(?:dlcs?|season\s*pass|expansion\s*pass|expansion|updates?)(?![a-z0-9])", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex UpdateVersionRegex = new(@"(?<![a-z0-9])v(\d+(?:[._]\d+)*)(?![a-z0-9])|(?<=update[\s._-]{1,3})(\d+(?:[._]\d+)+)(?![a-z0-9])", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex LoneSeparatorRegex = new(@"(?<=^|\s)[-:,+]+(?=\s|$)", RegexOptions.Compiled);
        private static readonly Regex VersionWordRegex = new(@"(?<![a-z0-9])v?\d+(?:[. ]\d+)+(?![a-z0-9])|(?<![a-z0-9])v\d+(?![a-z0-9])", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        // A DLC's title keeps its name ("The Witcher 3 Hearts of Stone"); an update's ends where the update words
        // start ("Mario Kart 8 Deluxe Update v3 0 1" is Mario Kart 8 Deluxe).
        private static void ParseComponent(ParsedGameRelease result)
        {
            var title = result.Title ?? string.Empty;

            if (result.ContentType == GameReleaseContentType.Update)
            {
                var version = UpdateVersionRegex.Match(result.ReleaseTitle ?? string.Empty);

                if (version.Success)
                {
                    result.UpdateVersion = (version.Groups[1].Success ? version.Groups[1].Value : version.Groups[2].Value).Replace('_', '.');
                }

                var marker = ComponentWordRegex.Match(title);
                title = marker.Success ? title[..marker.Index] : VersionWordRegex.Replace(title, " ");
            }
            else
            {
                title = VersionWordRegex.Replace(ComponentWordRegex.Replace(title, " "), " ");
            }

            // Separators left standing alone once the words around them are gone ("The Witcher 3 - - Hearts of Stone").
            title = LoneSeparatorRegex.Replace(title, " ");
            result.ComponentTitle = WhitespaceRegex.Replace(title, " ").Trim().Trim('-', ':', ',', '+').Trim();
        }

        private static (GameReleaseContentType Type, string Marker) DetectContentType(string title)
        {
            foreach (var (type, pattern) in ContentPatterns)
            {
                var match = pattern.Match(title);

                if (match.Success)
                {
                    return (type, match.Value);
                }
            }

            return (GameReleaseContentType.Game, null);
        }

        private void ParseTagged(string title, ParsedGameRelease result)
        {
            if (title.Contains("[!]") || GoodToolsRegionRegex.IsMatch(title) || GoodToolsCodeRegex.IsMatch(title))
            {
                result.Convention = DumpConvention.GoodTools;
            }
            else if (TosecRegex.IsMatch(title))
            {
                result.Convention = DumpConvention.Tosec;
            }

            // Pull out the tags the ROM name parser does not know: platform, named DAT, languages, edition.
            var remaining = TagRegex.Replace(title, tag =>
            {
                var text = (tag.Groups[1].Success ? tag.Groups[1].Value : tag.Groups[2].Value).Trim();

                if (TryPlatform(text, out var platformId))
                {
                    result.PlatformId ??= platformId;
                    return " ";
                }

                if (text.Equals("Redump", StringComparison.OrdinalIgnoreCase))
                {
                    result.Convention = DumpConvention.Redump;
                    return " ";
                }

                if (text.Equals("No-Intro", StringComparison.OrdinalIgnoreCase) || text.Equals("NoIntro", StringComparison.OrdinalIgnoreCase))
                {
                    result.Convention = DumpConvention.NoIntro;
                    return " ";
                }

                if (text.Equals("TOSEC", StringComparison.OrdinalIgnoreCase))
                {
                    result.Convention = DumpConvention.Tosec;
                    return " ";
                }

                if (LanguageListRegex.IsMatch(text))
                {
                    var languages = text.Split(',', '+').Select(code => IsoLanguages.Find(code.Trim().Split('-')[0].ToLowerInvariant())?.Language).ToList();

                    if (languages.All(l => l != null))
                    {
                        result.Languages.AddRange(languages);
                        return " ";
                    }
                }

                // Video-standard regions; country names are left for the ROM name parser, which knows DAT naming.
                if (VideoStandardTokens.Contains(text) && SceneRegionTokens.TryGetValue(text, out var sceneRegions))
                {
                    result.Regions.AddRange(sceneRegions);
                    return " ";
                }

                if (SceneFlagTokens.TryGetValue(text, out var tagFlag))
                {
                    result.Flags |= tagFlag;
                    return " ";
                }

                if (HackTagRegex.IsMatch(text))
                {
                    result.Flags |= RomReleaseFlags.Hack;
                    return " ";
                }

                if (EditionRegex.IsMatch(text))
                {
                    result.Edition ??= text;
                    return " ";
                }

                return tag.Value;
            });

            var rom = RomFileNameParser.Parse(remaining);

            result.Title = rom.Title;
            result.Regions.AddRange(rom.Regions);
            result.DiscNumber = rom.DiscNumber;
            result.Revision = rom.Revision;
            result.Flags |= rom.Flags;
            result.UsesDatNaming = result.Convention == DumpConvention.Unknown && rom.Regions.Any() && rom.Title.IsNotNullOrWhiteSpace();

            // "[N64] Super Mario 64" puts the platform first; "Super Mario 64 DS (USA)" may end with one.
            if (result.PlatformId == null)
            {
                TakeTrailingPlatformWord(result);
            }
        }

        private void ParseScene(string title, ParsedGameRelease result)
        {
            var body = title;
            var group = SceneGroupRegex.Match(title);

            if (group.Success)
            {
                var beforeGroup = title[..group.Index];
                var lastToken = SceneSeparatorRegex.Split(beforeGroup).LastOrDefault() ?? string.Empty;

                // Only a scene group if the name is dotted/underscored or the group follows a metadata token:
                // "Half-Life" is a title, not "Half" released by "Life".
                if (beforeGroup.Contains('.') || beforeGroup.Contains('_') || IsSceneMetadataToken(lastToken))
                {
                    result.ReleaseGroup = group.Groups["group"].Value;
                    body = beforeGroup;
                }
            }

            var tokens = SceneSeparatorRegex.Split(body).Where(t => t.Length > 0).ToList();
            var titleEnd = tokens.Count;
            var foundMetadata = false;

            for (var i = tokens.Count - 1; i >= 1; i--)
            {
                var token = tokens[i];
                var isLast = i == tokens.Count - 1;

                if (!ClassifySceneToken(token, isLast, result))
                {
                    break;
                }

                foundMetadata = true;
                titleEnd = i;
            }

            result.Title = string.Join(" ", tokens.Take(titleEnd));

            // "Super.Mario.64.DS-GROUP": the DS may be the platform or the end of the title.
            if (titleEnd < tokens.Count && AmbiguousPlatformTokens.Contains(tokens[titleEnd]) && PlatformTokens.GetValueOrDefault(tokens[titleEnd]) == result.PlatformId)
            {
                result.TitleWithPlatformWord = $"{result.Title} {tokens[titleEnd]}";
            }

            if (result.ReleaseGroup != null && foundMetadata)
            {
                result.Convention = DumpConvention.Scene;
            }
        }

        private bool ClassifySceneToken(string token, bool isLast, ParsedGameRelease result)
        {
            if (SceneRegionTokens.TryGetValue(token, out var regions))
            {
                result.Regions.AddRange(regions);
                return true;
            }

            if (SceneLanguageTokens.TryGetValue(token, out var language))
            {
                result.Languages.Add(language);
                return true;
            }

            if (SceneFormatTokens.TryGetValue(token, out var format))
            {
                result.Format = result.Format == GameReleaseFormat.Unknown ? format : result.Format;
                return true;
            }

            if (SceneFlagTokens.TryGetValue(token, out var flag))
            {
                result.Flags |= flag;
                return true;
            }

            if (SceneNoiseTokens.Contains(token))
            {
                return true;
            }

            if (VersionRegex.IsMatch(token))
            {
                result.Version ??= token;
                return true;
            }

            var disc = DiscTokenRegex.Match(token);

            if (disc.Success)
            {
                result.DiscNumber = int.Parse(disc.Groups[1].Value);
                return true;
            }

            // One platform per release; an ambiguous short token only where it cannot be a title word.
            if (result.PlatformId == null && PlatformTokens.TryGetValue(token, out var platformId) &&
                (!AmbiguousPlatformTokens.Contains(token) || (isLast && result.ReleaseGroup != null)))
            {
                result.PlatformId = platformId;
                return true;
            }

            return false;
        }

        private static bool IsSceneMetadataToken(string token)
        {
            return SceneRegionTokens.ContainsKey(token) || SceneFormatTokens.ContainsKey(token) || SceneFlagTokens.ContainsKey(token) ||
                   SceneNoiseTokens.Contains(token) || SceneLanguageTokens.ContainsKey(token) || VersionRegex.IsMatch(token) ||
                   (PlatformTokens.ContainsKey(token) && !AmbiguousPlatformTokens.Contains(token));
        }

        private bool TryPlatform(string text, out string platformId)
        {
            if (PlatformTokens.TryGetValue(text.Replace(" ", string.Empty), out platformId))
            {
                return true;
            }

            // Full names only: "(Sega Saturn)", "[Nintendo 64]". Short alternative names like "PS" are too ambiguous in tags.
            var platform = text.Length > 3 ? _platformRegistry.FindByName(text) : null;
            platformId = platform?.Id;

            return platform != null;
        }

        private static void TakeTrailingPlatformWord(ParsedGameRelease result)
        {
            var words = result.Title.Split(' ', StringSplitOptions.RemoveEmptyEntries);

            if (words.Length < 2 || !PlatformTokens.TryGetValue(words[^1], out var platformId))
            {
                return;
            }

            result.TitleWithPlatformWord = result.Title;
            result.PlatformId = platformId;
            result.Title = string.Join(" ", words[..^1]);
        }
    }
}
