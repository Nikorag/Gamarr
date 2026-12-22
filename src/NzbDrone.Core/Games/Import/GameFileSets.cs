using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.Games.LibraryScan;
using NzbDrone.Core.Platforms;

namespace NzbDrone.Core.Games.Import
{
    // One complete copy of a game found on disk, before it is in the library: a ROM, or the discs, tracks,
    // cue sheets and playlist that belong together.
    public class GameFileSet
    {
        public GameFileSet()
        {
            Regions = new List<Region>();
            Parts = new List<GameFilePart>();
        }

        public string Name { get; set; }

        // Entry point (playlist, first cue sheet, first disc or the ROM), relative to the base path the set was built from.
        public string RelativePath { get; set; }
        public List<Region> Regions { get; set; }
        public string Revision { get; set; }
        public RomReleaseFlags Flags { get; set; }
        public List<GameFilePart> Parts { get; set; }

        public bool IsMultiFile => Parts.Count > 1;
    }

    // Shared by the library scan and the import: which files are games and how they group into sets.
    public static class GameFileSets
    {
        public static readonly HashSet<string> PlaylistExtensions = new(StringComparer.OrdinalIgnoreCase) { ".m3u" };
        public static readonly HashSet<string> CueExtensions = new(StringComparer.OrdinalIgnoreCase) { ".cue", ".gdi", ".ccd" };
        public static readonly HashSet<string> DiscImageExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".iso", ".chd", ".cso", ".rvz", ".gcz", ".wbfs", ".wia", ".pbp", ".img", ".bin", ".ecm", ".mdf", ".nrg", ".cdi"
        };

        public static readonly HashSet<string> TrackExtensions = new(StringComparer.OrdinalIgnoreCase) { ".bin", ".raw", ".wav", ".img", ".sub" };

        // Companions of .ccd and .mdf images.
        public static readonly HashSet<string> CompanionExtensions = new(StringComparer.OrdinalIgnoreCase) { ".sub", ".mds" };

        // What downloads carry besides the game. On folder-game platforms everything else is part of the game:
        // an installed game's text files and images are its own.
        public static readonly HashSet<string> DownloadLeftoverExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".nfo", ".sfv", ".md5", ".sha1", ".url", ".diz", ".par2", ".torrent", ".nzb"
        };

        private static readonly HashSet<string> SystemFileNames = new(StringComparer.OrdinalIgnoreCase) { "Thumbs.db", ".DS_Store" };

        // Installer file names that are the place to start, best first.
        private static readonly string[] InstallerNames = { "setup", "install", "installer" };

        public static bool IsGameFile(PlatformDefinition platform, string path)
        {
            var extension = Path.GetExtension(path);

            if (platform.FolderGames)
            {
                return !DownloadLeftoverExtensions.Contains(extension) && !SystemFileNames.Contains(Path.GetFileName(path));
            }

            return extension.IsNotNullOrWhiteSpace() &&
                   (platform.FileExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase) ||
                    platform.ArchiveExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase) ||
                    PlaylistExtensions.Contains(extension) ||
                    CueExtensions.Contains(extension) ||
                    (platform.MultiDisc != MultiDiscConvention.None && (TrackExtensions.Contains(extension) || CompanionExtensions.Contains(extension))));
        }

        // Groups files (absolute paths under basePath) into sets by their name without disc and track tags.
        public static List<GameFileSet> Build(string basePath, IEnumerable<string> files, Func<string, long> getSize)
        {
            var sets = new List<GameFileSet>();

            foreach (var group in files.GroupBy(f => RomFileNameParser.Parse(Path.GetFileNameWithoutExtension(f)).SetName, StringComparer.OrdinalIgnoreCase))
            {
                var hasCue = group.Any(f => CueExtensions.Contains(Path.GetExtension(f)));
                var parts = group.Select(f => new GameFilePart
                {
                    RelativePath = basePath.GetRelativePath(f),
                    Size = getSize(f),
                    Role = PartRole(Path.GetExtension(f), hasCue),
                    DiscNumber = RomFileNameParser.Parse(Path.GetFileNameWithoutExtension(f)).DiscNumber
                }).OrderBy(p => p.DiscNumber).ThenBy(p => p.RelativePath, StringComparer.OrdinalIgnoreCase).ToList();

                var name = RomFileNameParser.Parse(group.Key);

                sets.Add(new GameFileSet
                {
                    Name = group.Key,
                    RelativePath = EntryPoint(parts).RelativePath,
                    Regions = name.Regions,
                    Revision = name.Revision,
                    Flags = name.Flags,
                    Parts = parts
                });
            }

            return sets.OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase).ToList();
        }

        // A folder game: all its files are one copy, kept in their folders. Named for the download or folder.
        public static GameFileSet BuildFolder(string basePath, string name, IEnumerable<string> files, Func<string, long> getSize)
        {
            var parts = files.Select(f => new GameFilePart
            {
                RelativePath = basePath.GetRelativePath(f),
                Size = getSize(f),
                Role = DiscImageExtensions.Contains(Path.GetExtension(f)) ? GameFilePartRole.DiscImage : GameFilePartRole.Rom
            }).OrderBy(p => p.RelativePath, StringComparer.OrdinalIgnoreCase).ToList();

            var parsed = RomFileNameParser.Parse(name);

            return new GameFileSet
            {
                Name = name,
                RelativePath = FolderEntryPoint(parts).RelativePath,
                Regions = parsed.Regions,
                Revision = parsed.Revision,
                Flags = parsed.Flags,
                Parts = parts
            };
        }

        // Where a folder game starts: an installer (setup.exe, then any installer-named file), a disc image, an
        // executable near the top, or the first file.
        public static GameFilePart FolderEntryPoint(List<GameFilePart> parts)
        {
            static int Depth(GameFilePart p) => p.RelativePath.Count(c => c == Path.DirectorySeparatorChar || c == Path.AltDirectorySeparatorChar);
            static bool IsExe(GameFilePart p) => Path.GetExtension(p.RelativePath).Equals(".exe", StringComparison.OrdinalIgnoreCase);

            var byDepth = parts.OrderBy(Depth).ThenBy(p => p.RelativePath, StringComparer.OrdinalIgnoreCase).ToList();

            foreach (var installer in InstallerNames)
            {
                var match = byDepth.FirstOrDefault(p => IsExe(p) && Path.GetFileNameWithoutExtension(p.RelativePath).StartsWith(installer, StringComparison.OrdinalIgnoreCase));

                if (match != null)
                {
                    return match;
                }
            }

            return byDepth.FirstOrDefault(p => p.Role == GameFilePartRole.DiscImage) ??
                   byDepth.FirstOrDefault(IsExe) ??
                   byDepth.First();
        }

        public static GameFilePartRole PartRole(string extension, bool setHasCue)
        {
            if (PlaylistExtensions.Contains(extension))
            {
                return GameFilePartRole.Playlist;
            }

            if (CueExtensions.Contains(extension))
            {
                return GameFilePartRole.CueSheet;
            }

            if (setHasCue && TrackExtensions.Contains(extension))
            {
                return GameFilePartRole.Track;
            }

            return DiscImageExtensions.Contains(extension) ? GameFilePartRole.DiscImage : GameFilePartRole.Rom;
        }

        // What an emulator should load: the playlist, else the first disc's cue sheet, else the first disc or ROM.
        public static GameFilePart EntryPoint(List<GameFilePart> parts)
        {
            return parts.FirstOrDefault(p => p.Role == GameFilePartRole.Playlist) ??
                   parts.FirstOrDefault(p => p.Role == GameFilePartRole.CueSheet) ??
                   parts.FirstOrDefault(p => p.Role is GameFilePartRole.DiscImage or GameFilePartRole.Rom) ??
                   parts.First();
        }
    }
}
