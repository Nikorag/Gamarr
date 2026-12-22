using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using NLog;
using NzbDrone.Common.Disk;
using NzbDrone.Common.EnvironmentInfo;
using NzbDrone.Common.Extensions;
using NzbDrone.Common.Http;
using NzbDrone.Core.Configuration;
using NzbDrone.Core.MediaCover;
using NzbDrone.Core.Messaging.Events;

namespace NzbDrone.Core.Games
{
    public interface IMapGameCoversToLocal
    {
        void ConvertToLocalUrls(int gameId, IEnumerable<MediaCover.MediaCover> covers);
    }

    // Keeps a local copy of each game's artwork under <appdata>/MediaCover/Games/<id>/ so the UI never
    // hot-links provider CDNs. Games not yet in the library are served through the media cover proxy.
    public class GameCoverService : IMapGameCoversToLocal,
                                    IHandleAsync<GameUpdatedEvent>,
                                    IHandleAsync<GameAddedEvent>,
                                    IHandleAsync<GameDeletedEvent>
    {
        private readonly IMediaCoverProxy _mediaCoverProxy;
        private readonly IImageResizer _resizer;
        private readonly IHttpClient _httpClient;
        private readonly IDiskProvider _diskProvider;
        private readonly ICoverExistsSpecification _coverExistsSpecification;
        private readonly IConfigFileProvider _configFileProvider;
        private readonly IEventAggregator _eventAggregator;
        private readonly Logger _logger;
        private readonly string _coverRootFolder;

        // A game's added and updated events can arrive together; one download of a game's covers at a time keeps
        // two threads from writing the same files.
        private readonly ConcurrentDictionary<int, object> _gameLocks = new ConcurrentDictionary<int, object>();

        public GameCoverService(IMediaCoverProxy mediaCoverProxy,
                                IImageResizer resizer,
                                IHttpClient httpClient,
                                IDiskProvider diskProvider,
                                IAppFolderInfo appFolderInfo,
                                ICoverExistsSpecification coverExistsSpecification,
                                IConfigFileProvider configFileProvider,
                                IEventAggregator eventAggregator,
                                Logger logger)
        {
            _mediaCoverProxy = mediaCoverProxy;
            _resizer = resizer;
            _httpClient = httpClient;
            _diskProvider = diskProvider;
            _coverExistsSpecification = coverExistsSpecification;
            _configFileProvider = configFileProvider;
            _eventAggregator = eventAggregator;
            _logger = logger;
            _coverRootFolder = Path.Combine(appFolderInfo.GetMediaCoverPath(), "Games");
        }

        public void ConvertToLocalUrls(int gameId, IEnumerable<MediaCover.MediaCover> covers)
        {
            foreach (var (cover, index) in Indexed(covers))
            {
                if (gameId == 0)
                {
                    cover.Url = _mediaCoverProxy.RegisterUrl(cover.RemoteUrl);
                    continue;
                }

                var fileName = FileName(cover.CoverType, index);
                var filePath = Path.Combine(GameFolder(gameId), fileName);

                cover.Url = $"{_configFileProvider.UrlBase}/MediaCover/Games/{gameId}/{fileName}";

                if (_diskProvider.FileExists(filePath))
                {
                    cover.Url += "?lastWrite=" + _diskProvider.FileGetLastWrite(filePath).Ticks;
                }
                else
                {
                    // Not downloaded yet: fall back to the proxy so the image still shows.
                    cover.Url = _mediaCoverProxy.RegisterUrl(cover.RemoteUrl);
                }
            }
        }

        public void HandleAsync(GameAddedEvent message) => EnsureCovers(message.Game);

        public void HandleAsync(GameUpdatedEvent message) => EnsureCovers(message.Game);

        public void HandleAsync(GameDeletedEvent message)
        {
            _gameLocks.TryRemove(message.Game.Id, out _);

            var folder = GameFolder(message.Game.Id);

            if (_diskProvider.FolderExists(folder))
            {
                _diskProvider.DeleteFolder(folder, true);
            }
        }

        private void EnsureCovers(Game game)
        {
            lock (_gameLocks.GetOrAdd(game.Id, _ => new object()))
            {
                EnsureCoversLocked(game);
            }
        }

        private void EnsureCoversLocked(Game game)
        {
            var updated = false;

            foreach (var (cover, index) in Indexed(game.Images))
            {
                var path = Path.Combine(GameFolder(game.Id), FileName(cover.CoverType, index));

                try
                {
                    if (_coverExistsSpecification.AlreadyExists(cover.RemoteUrl, path))
                    {
                        continue;
                    }

                    _logger.Debug("Downloading {0} for {1} {2}", cover.CoverType, game, cover.RemoteUrl);
                    _httpClient.DownloadFile(cover.RemoteUrl, path);
                    updated = true;

                    Resize(cover.CoverType, path);
                }
                catch (Exception ex) when (ex is HttpException or WebException or IOException)
                {
                    _logger.Warn("Couldn't download {0} for {1}: {2}", cover.CoverType, game, ex.Message);
                }
            }

            _eventAggregator.PublishEvent(new GameCoversUpdatedEvent(game, updated));
        }

        private void Resize(MediaCoverTypes type, string path)
        {
            var heights = type switch
            {
                MediaCoverTypes.Poster => new[] { 500, 250 },
                MediaCoverTypes.Fanart => new[] { 360, 180 },
                _ => Array.Empty<int>()
            };

            foreach (var height in heights)
            {
                try
                {
                    _resizer.Resize(path, path.Replace(".jpg", $"-{height}.jpg"), height);
                }
                catch (Exception ex)
                {
                    _logger.Debug(ex, "Couldn't resize {0} to {1}px, the full size image will be used", path, height);
                }
            }
        }

        private string GameFolder(int gameId) => Path.Combine(_coverRootFolder, gameId.ToString());

        // Screenshots are numbered; other types have one image each. Underscore keeps "-<height>" free for resizes.
        private static string FileName(MediaCoverTypes type, int index)
        {
            var name = type.ToString().ToLowerInvariant();
            var extension = type == MediaCoverTypes.Clearlogo ? ".png" : ".jpg";

            return type == MediaCoverTypes.Screenshot ? $"{name}_{index + 1}{extension}" : name + extension;
        }

        private static IEnumerable<(MediaCover.MediaCover Cover, int Index)> Indexed(IEnumerable<MediaCover.MediaCover> covers)
        {
            return covers.Where(c => c.CoverType != MediaCoverTypes.Unknown && !string.IsNullOrWhiteSpace(c.RemoteUrl))
                         .GroupBy(c => c.CoverType)
                         .SelectMany(g => g.Select((c, i) => (c, i)));
        }
    }
}
