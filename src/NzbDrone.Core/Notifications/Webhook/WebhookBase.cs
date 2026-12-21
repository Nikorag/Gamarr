using System.Collections.Generic;
using System.Linq;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.Configuration;
using NzbDrone.Core.Games;
using NzbDrone.Core.Localization;
using NzbDrone.Core.Platforms;
using NzbDrone.Core.Tags;

namespace NzbDrone.Core.Notifications.Webhook
{
    public abstract class WebhookBase<TSettings> : NotificationBase<TSettings>
        where TSettings : NotificationSettingsBase<TSettings>, new()
    {
        private readonly IConfigFileProvider _configFileProvider;
        private readonly IConfigService _configService;
        protected readonly ILocalizationService _localizationService;
        private readonly ITagRepository _tagRepository;
        private readonly IMapGameCoversToLocal _coverMapper;
        private readonly IPlatformRegistry _platformRegistry;

        protected WebhookBase(IConfigFileProvider configFileProvider,
                              IConfigService configService,
                              ILocalizationService localizationService,
                              ITagRepository tagRepository,
                              IMapGameCoversToLocal coverMapper,
                              IPlatformRegistry platformRegistry)
        {
            _configFileProvider = configFileProvider;
            _configService = configService;
            _localizationService = localizationService;
            _tagRepository = tagRepository;
            _coverMapper = coverMapper;
            _platformRegistry = platformRegistry;
        }

        protected WebhookGrabPayload BuildOnGrabPayload(GrabMessage message)
        {
            var remoteGame = message.RemoteGame;

            return new WebhookGrabPayload
            {
                EventType = WebhookEventType.Grab,
                InstanceName = _configFileProvider.InstanceName,
                ApplicationUrl = _configService.ApplicationUrl,
                Game = GetGame(message.Game),
                PlatformRelease = GetPlatformRelease(message.PlatformRelease),
                Release = new WebhookRelease(message.Quality, remoteGame),
                DownloadClient = message.DownloadClientName,
                DownloadClientType = message.DownloadClientType,
                DownloadId = message.DownloadId,
                CustomFormatInfo = new WebhookCustomFormatInfo(remoteGame.CustomFormats, remoteGame.CustomFormatScore),
            };
        }

        protected WebhookGameAddPayload BuildOnGameAdd(GameAddMessage addMessage)
        {
            return new WebhookGameAddPayload
            {
                EventType = WebhookEventType.GameAdd,
                InstanceName = _configFileProvider.InstanceName,
                ApplicationUrl = _configService.ApplicationUrl,
                Game = GetGame(addMessage.Game),
            };
        }

        protected WebhookImportPayload BuildOnImport(ImportMessage message)
        {
            var basePath = message.PlatformRelease?.Path;

            return new WebhookImportPayload
            {
                EventType = WebhookEventType.Import,
                InstanceName = _configFileProvider.InstanceName,
                ApplicationUrl = _configService.ApplicationUrl,
                Game = GetGame(message.Game),
                PlatformRelease = GetPlatformRelease(message.PlatformRelease),
                GameFile = new WebhookGameFile(message.GameFile, basePath),
                IsUpgrade = message.IsUpgrade,
                ReplacedFiles = message.ReplacedFiles.Select(f => new WebhookGameFile(f, basePath)).ToList(),
                DownloadClient = message.DownloadClientInfo?.Name,
                DownloadClientType = message.DownloadClientInfo?.Type,
                DownloadId = message.DownloadId,
                SourcePath = message.SourcePath
            };
        }

        protected WebhookGameDeletePayload BuildOnGameDelete(GameDeleteMessage deleteMessage)
        {
            return new WebhookGameDeletePayload
            {
                EventType = WebhookEventType.GameDelete,
                InstanceName = _configFileProvider.InstanceName,
                ApplicationUrl = _configService.ApplicationUrl,
                Game = GetGame(deleteMessage.Game),
                DeletedFiles = deleteMessage.DeletedFiles
            };
        }

        protected WebhookHealthPayload BuildHealthPayload(HealthCheck.HealthCheck healthCheck)
        {
            return new WebhookHealthPayload
            {
                EventType = WebhookEventType.Health,
                InstanceName = _configFileProvider.InstanceName,
                Level = healthCheck.Type,
                Message = healthCheck.Message,
                Type = healthCheck.Source.Name,
                WikiUrl = healthCheck.WikiUrl?.ToString()
            };
        }

        protected WebhookHealthPayload BuildHealthRestoredPayload(HealthCheck.HealthCheck healthCheck)
        {
            return new WebhookHealthPayload
            {
                EventType = WebhookEventType.HealthRestored,
                InstanceName = _configFileProvider.InstanceName,
                Level = healthCheck.Type,
                Message = healthCheck.Message,
                Type = healthCheck.Source.Name,
                WikiUrl = healthCheck.WikiUrl?.ToString()
            };
        }

        protected WebhookApplicationUpdatePayload BuildApplicationUpdatePayload(ApplicationUpdateMessage updateMessage)
        {
            return new WebhookApplicationUpdatePayload
            {
                EventType = WebhookEventType.ApplicationUpdate,
                InstanceName = _configFileProvider.InstanceName,
                Message = updateMessage.Message,
                PreviousVersion = updateMessage.PreviousVersion.ToString(),
                NewVersion = updateMessage.NewVersion.ToString()
            };
        }

        protected WebhookManualInteractionPayload BuildManualInteractionRequiredPayload(ManualInteractionRequiredMessage message)
        {
            var remoteGame = message.RemoteGame;

            return new WebhookManualInteractionPayload
            {
                EventType = WebhookEventType.ManualInteractionRequired,
                InstanceName = _configFileProvider.InstanceName,
                ApplicationUrl = _configService.ApplicationUrl,
                Game = GetGame(message.Game),
                PlatformRelease = GetPlatformRelease(message.PlatformRelease),
                DownloadInfo = new WebhookDownloadClientItem(message.Quality, message.TrackedDownload.DownloadItem),
                DownloadClient = message.DownloadClientInfo?.Name,
                DownloadClientType = message.DownloadClientInfo?.Type,
                DownloadId = message.DownloadId,
                DownloadStatus = message.TrackedDownload.Status.ToString(),
                DownloadStatusMessages = message.TrackedDownload.StatusMessages.Select(x => new WebhookDownloadStatusMessage(x)).ToList(),
                CustomFormatInfo = remoteGame == null ? null : new WebhookCustomFormatInfo(remoteGame.CustomFormats, remoteGame.CustomFormatScore),
                Release = remoteGame?.Release == null ? null : new WebhookRelease(message.Quality ?? remoteGame.Quality, remoteGame)
            };
        }

        protected WebhookPayload BuildTestPayload()
        {
            return new WebhookGrabPayload
            {
                EventType = WebhookEventType.Test,
                InstanceName = _configFileProvider.InstanceName,
                ApplicationUrl = _configService.ApplicationUrl,
                Game = new WebhookGame
                {
                    Id = 1,
                    Title = "Test Title",
                    TitleSlug = "test-title",
                    Year = 1996,
                    Genres = new List<string> { "Platform" },
                    Images = new List<WebhookImage>(),
                    Tags = new List<string> { "test-tag" }
                },
                PlatformRelease = new WebhookPlatformRelease
                {
                    Id = 1,
                    PlatformId = "n64",
                    PlatformName = "Nintendo 64",
                    Path = "C:\\testpath",
                    Monitored = true,
                    Tags = new List<string>()
                }
            };
        }

        private WebhookGame GetGame(Game game)
        {
            if (game == null)
            {
                return null;
            }

            _coverMapper.ConvertToLocalUrls(game.Id, game.Images);

            return new WebhookGame(game, GetTagLabels(game.Tags));
        }

        private WebhookPlatformRelease GetPlatformRelease(PlatformRelease platformRelease)
        {
            if (platformRelease == null)
            {
                return null;
            }

            var platformName = _platformRegistry.Find(platformRelease.PlatformId)?.Name ?? platformRelease.PlatformId;

            return new WebhookPlatformRelease(platformRelease, platformName, GetTagLabels(platformRelease.Tags));
        }

        private List<string> GetTagLabels(IEnumerable<int> tags)
        {
            return _tagRepository.GetTags(tags.ToHashSet())
                .Select(s => s.Label)
                .Where(l => l.IsNotNullOrWhiteSpace())
                .OrderBy(l => l)
                .ToList();
        }
    }
}
