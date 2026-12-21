using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NLog;
using NzbDrone.Common.Cache;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.Games;
using NzbDrone.Core.Games.Import;

namespace NzbDrone.Core.Notifications.RomM
{
    public class RomMLink
    {
        public string ServerName { get; set; }
        public string Url { get; set; }
        public string Name { get; set; }
    }

    public interface IRomMLinkService
    {
        List<RomMLink> GetLinks(int platformReleaseId);
    }

    // Finds a platform release's games in each RomM server set up under Connect, for "Open in RomM".
    public class RomMLinkService : IRomMLinkService
    {
        private static readonly Regex TagsRegex = new(@"\([^)]*\)|\[[^\]]*\]", RegexOptions.Compiled);

        private readonly INotificationFactory _notificationFactory;
        private readonly IRomMProxy _proxy;
        private readonly IPlatformReleaseService _platformReleaseService;
        private readonly IGameFileService _gameFileService;
        private readonly IGamePathBuilder _pathBuilder;
        private readonly ICached<List<RomMPlatform>> _platforms;
        private readonly Logger _logger;

        public RomMLinkService(INotificationFactory notificationFactory,
                               IRomMProxy proxy,
                               IPlatformReleaseService platformReleaseService,
                               IGameFileService gameFileService,
                               IGamePathBuilder pathBuilder,
                               ICacheManager cacheManager,
                               Logger logger)
        {
            _notificationFactory = notificationFactory;
            _proxy = proxy;
            _platformReleaseService = platformReleaseService;
            _gameFileService = gameFileService;
            _pathBuilder = pathBuilder;
            _platforms = cacheManager.GetCache<List<RomMPlatform>>(GetType(), "platforms");
            _logger = logger;
        }

        public List<RomMLink> GetLinks(int platformReleaseId)
        {
            var release = _platformReleaseService.Get(platformReleaseId);
            var folder = RomM.PlatformFolder(_pathBuilder, release);

            // RomM lists each file or set folder directly under the platform folder as one game.
            var entries = _gameFileService.GetByPlatformReleaseId(platformReleaseId)
                .Select(f => f.RelativePath.Replace('\\', '/'))
                .Select(p => (Name: p.Split('/')[0], IsFolder: p.Contains('/')))
                .Where(e => e.Name.IsNotNullOrWhiteSpace())
                .DistinctBy(e => e.Name.ToLowerInvariant())
                .ToList();

            var links = new List<RomMLink>();

            if (folder == null || entries.Empty())
            {
                return links;
            }

            foreach (var definition in _notificationFactory.All().Where(d => d.Implementation == nameof(RomM)))
            {
                var settings = (RomMSettings)definition.Settings;

                try
                {
                    var platform = GetPlatforms(definition.Id, settings)
                        .FirstOrDefault(p => folder.Equals(p.FsSlug, StringComparison.OrdinalIgnoreCase));

                    if (platform == null)
                    {
                        continue;
                    }

                    foreach (var entry in entries)
                    {
                        // RomM matches words by prefix; tags like "(USA, Europe)" would only narrow the search.
                        // A set folder's name has no extension; "Super Mario Bros. 3 (USA)" keeps its dot.
                        var baseName = entry.IsFolder ? entry.Name : System.IO.Path.GetFileNameWithoutExtension(entry.Name);
                        var term = TagsRegex.Replace(baseName, " ").Trim();

                        if (term.IsNullOrWhiteSpace())
                        {
                            term = baseName;
                        }

                        var rom = _proxy.SearchRoms(settings, platform.Id, term)
                            .FirstOrDefault(r => entry.Name.Equals(r.FsName, StringComparison.OrdinalIgnoreCase));

                        if (rom != null)
                        {
                            links.Add(new RomMLink
                            {
                                ServerName = definition.Name,
                                Url = $"{settings.Url.TrimEnd('/')}/rom/{rom.Id}",
                                Name = rom.Name.IsNotNullOrWhiteSpace() ? rom.Name : rom.FsName
                            });
                        }
                    }
                }
                catch (RomMException ex)
                {
                    _logger.Debug(ex, "Couldn't look up {0} in {1}", release, definition.Name);
                }
            }

            return links;
        }

        private List<RomMPlatform> GetPlatforms(int definitionId, RomMSettings settings)
        {
            return _platforms.Get($"{definitionId}:{settings.Url}", () => _proxy.GetPlatforms(settings), TimeSpan.FromMinutes(10));
        }
    }
}
