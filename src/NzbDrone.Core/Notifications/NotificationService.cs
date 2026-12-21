using System;
using System.Collections.Generic;
using System.Linq;
using NLog;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.Download;
using NzbDrone.Core.Games;
using NzbDrone.Core.Games.Import;
using NzbDrone.Core.HealthCheck;
using NzbDrone.Core.MediaFiles.Events;
using NzbDrone.Core.Messaging.Events;
using NzbDrone.Core.Platforms;
using NzbDrone.Core.Qualities;
using NzbDrone.Core.ThingiProvider;
using NzbDrone.Core.Update.History.Events;

namespace NzbDrone.Core.Notifications
{
    public class NotificationService
        : IHandle<GameGrabbedEvent>,
          IHandle<GameAddedEvent>,
          IHandle<GameDeletedEvent>,
          IHandle<GameImportedEvent>,
          IHandle<HealthCheckFailedEvent>,
          IHandle<HealthCheckRestoredEvent>,
          IHandle<UpdateInstalledEvent>,
          IHandle<ManualInteractionRequiredEvent>,
          IHandleAsync<DeleteCompletedEvent>,
          IHandleAsync<DownloadsProcessedEvent>,
          IHandleAsync<HealthCheckCompleteEvent>
    {
        private readonly INotificationFactory _notificationFactory;
        private readonly INotificationStatusService _notificationStatusService;
        private readonly IPlatformRegistry _platformRegistry;
        private readonly Logger _logger;

        public NotificationService(INotificationFactory notificationFactory, INotificationStatusService notificationStatusService, IPlatformRegistry platformRegistry, Logger logger)
        {
            _notificationFactory = notificationFactory;
            _notificationStatusService = notificationStatusService;
            _platformRegistry = platformRegistry;
            _logger = logger;
        }

        // "Super Mario 64 (Nintendo 64) [Cartridge Dump]"
        private string GetMessage(Game game, PlatformRelease platformRelease, QualityModel quality)
        {
            var title = game.Title;

            if (platformRelease != null)
            {
                var platformName = _platformRegistry.Find(platformRelease.PlatformId)?.Name ?? platformRelease.PlatformId;

                title += $" ({platformName})";

                if (platformRelease.Edition.IsNotNullOrWhiteSpace())
                {
                    title += $" - {platformRelease.Edition}";
                }
            }

            return quality == null ? title : $"{title} [{GetQualityString(quality)}]";
        }

        private static string GetQualityString(QualityModel quality)
        {
            var qualityString = quality.Quality.ToString();

            if (quality.Revision.Version > 1)
            {
                qualityString += " Rev " + quality.Revision.Version;
            }

            return qualityString;
        }

        private bool ShouldHandleGame(ProviderDefinition definition, Game game, PlatformRelease platformRelease = null)
        {
            if (definition.Tags.Empty())
            {
                _logger.Debug("No tags set for this notification.");
                return true;
            }

            var tags = new HashSet<int>(game?.Tags ?? new HashSet<int>());

            if (platformRelease != null)
            {
                tags.UnionWith(platformRelease.Tags);
            }

            if (definition.Tags.Intersect(tags).Any())
            {
                _logger.Debug("Notification and game have one or more intersecting tags.");
                return true;
            }

            _logger.Debug("{0} does not have any intersecting tags with {1}. Notification will not be sent.", definition.Name, game?.Title);
            return false;
        }

        private bool ShouldHandleHealthFailure(HealthCheck.HealthCheck healthCheck, bool includeWarnings)
        {
            if (healthCheck.Type == HealthCheckResult.Error)
            {
                return true;
            }

            if (healthCheck.Type == HealthCheckResult.Warning && includeWarnings)
            {
                return true;
            }

            return false;
        }

        public void Handle(GameGrabbedEvent message)
        {
            var remoteGame = message.RemoteGame;

            var grabMessage = new GrabMessage
            {
                Message = GetMessage(remoteGame.Game, remoteGame.PlatformRelease, remoteGame.Quality),
                Game = remoteGame.Game,
                PlatformRelease = remoteGame.PlatformRelease,
                Quality = remoteGame.Quality,
                RemoteGame = remoteGame,
                DownloadClientType = message.DownloadClient,
                DownloadClientName = message.DownloadClientName,
                DownloadId = message.DownloadId
            };

            foreach (var notification in _notificationFactory.OnGrabEnabled())
            {
                try
                {
                    if (!ShouldHandleGame(notification.Definition, remoteGame.Game, remoteGame.PlatformRelease))
                    {
                        continue;
                    }

                    notification.OnGrab(grabMessage);
                    _notificationStatusService.RecordSuccess(notification.Definition.Id);
                }
                catch (Exception ex)
                {
                    _notificationStatusService.RecordFailure(notification.Definition.Id);
                    _logger.Error(ex, "Unable to send OnGrab notification to {0}", notification.Definition.Name);
                }
            }
        }

        public void Handle(UpdateInstalledEvent message)
        {
            var updateMessage = new ApplicationUpdateMessage();
            updateMessage.Message = $"Gamarr updated from {message.PreviousVerison.ToString()} to {message.NewVersion.ToString()}";
            updateMessage.PreviousVersion = message.PreviousVerison;
            updateMessage.NewVersion = message.NewVersion;

            foreach (var notification in _notificationFactory.OnApplicationUpdateEnabled())
            {
                try
                {
                    notification.OnApplicationUpdate(updateMessage);
                    _notificationStatusService.RecordSuccess(notification.Definition.Id);
                }
                catch (Exception ex)
                {
                    _notificationStatusService.RecordFailure(notification.Definition.Id);
                    _logger.Warn(ex, "Unable to send OnApplicationUpdate notification to: " + notification.Definition.Name);
                }
            }
        }

        public void Handle(ManualInteractionRequiredEvent message)
        {
            var remoteGame = message.RemoteGame;
            var mess = "";

            if (remoteGame?.Game != null)
            {
                mess = GetMessage(remoteGame.Game, remoteGame.PlatformRelease, remoteGame.Quality);
            }

            if (mess.IsNullOrWhiteSpace() && message.TrackedDownload.DownloadItem != null)
            {
                mess = message.TrackedDownload.DownloadItem.Title;
            }

            if (mess.IsNullOrWhiteSpace())
            {
                return;
            }

            var manualInteractionMessage = new ManualInteractionRequiredMessage
            {
                Message = mess,
                Game = remoteGame?.Game,
                PlatformRelease = remoteGame?.PlatformRelease,
                Quality = remoteGame?.Quality,
                RemoteGame = remoteGame,
                TrackedDownload = message.TrackedDownload,
                DownloadClientInfo = message.TrackedDownload.DownloadItem?.DownloadClientInfo,
                DownloadId = message.TrackedDownload.DownloadItem?.DownloadId
            };

            foreach (var notification in _notificationFactory.OnManualInteractionEnabled())
            {
                try
                {
                    if (!ShouldHandleGame(notification.Definition, remoteGame?.Game, remoteGame?.PlatformRelease))
                    {
                        continue;
                    }

                    notification.OnManualInteractionRequired(manualInteractionMessage);
                    _notificationStatusService.RecordSuccess(notification.Definition.Id);
                }
                catch (Exception ex)
                {
                    _notificationStatusService.RecordFailure(notification.Definition.Id);
                    _logger.Error(ex, "Unable to send OnManualInteractionRequired notification to {0}", notification.Definition.Name);
                }
            }
        }

        public void Handle(GameAddedEvent message)
        {
            var game = message.Game;
            var addMessage = new GameAddMessage
            {
                Game = game,
                Message = game.Title
            };

            foreach (var notification in _notificationFactory.OnGameAddEnabled())
            {
                try
                {
                    if (ShouldHandleGame(notification.Definition, game))
                    {
                        notification.OnGameAdd(addMessage);
                        _notificationStatusService.RecordSuccess(notification.Definition.Id);
                    }
                }
                catch (Exception ex)
                {
                    _notificationStatusService.RecordFailure(notification.Definition.Id);
                    _logger.Warn(ex, "Unable to send OnGameAdd notification to: " + notification.Definition.Name);
                }
            }
        }

        public void Handle(GameImportedEvent message)
        {
            // The game is loaded by the import; a manual import of a folder may not have it.
            var game = message.Game;

            if (game == null)
            {
                return;
            }

            var importMessage = new ImportMessage
            {
                Message = GetMessage(game, message.PlatformRelease, message.GameFile.Quality),
                Game = game,
                PlatformRelease = message.PlatformRelease,
                GameFile = message.GameFile,
                ReplacedFiles = message.ReplacedFiles,
                SourcePath = message.SourcePath,
                DownloadId = message.DownloadId,
                DownloadClientInfo = message.DownloadClientInfo
            };

            foreach (var notification in _notificationFactory.OnImportEnabled(importMessage.IsUpgrade))
            {
                try
                {
                    if (ShouldHandleGame(notification.Definition, game, message.PlatformRelease))
                    {
                        notification.OnImport(importMessage);
                        _notificationStatusService.RecordSuccess(notification.Definition.Id);
                    }
                }
                catch (Exception ex)
                {
                    _notificationStatusService.RecordFailure(notification.Definition.Id);
                    _logger.Warn(ex, "Unable to send OnImport notification to: " + notification.Definition.Name);
                }
            }
        }

        public void Handle(GameDeletedEvent message)
        {
            var deleteMessage = new GameDeleteMessage(message.Game, message.DeleteFiles);

            foreach (var notification in _notificationFactory.OnGameDeleteEnabled())
            {
                try
                {
                    if (ShouldHandleGame(notification.Definition, message.Game))
                    {
                        notification.OnGameDelete(deleteMessage);
                        _notificationStatusService.RecordSuccess(notification.Definition.Id);
                    }
                }
                catch (Exception ex)
                {
                    _notificationStatusService.RecordFailure(notification.Definition.Id);
                    _logger.Warn(ex, "Unable to send OnGameDelete notification to: " + notification.Definition.Name);
                }
            }
        }

        public void Handle(HealthCheckFailedEvent message)
        {
            // Don't send health check notifications during the start up grace period,
            // once that duration expires they they'll be retested and fired off if necessary.

            if (message.IsInStartupGracePeriod)
            {
                return;
            }

            foreach (var notification in _notificationFactory.OnHealthIssueEnabled())
            {
                try
                {
                    if (ShouldHandleHealthFailure(message.HealthCheck, ((NotificationDefinition)notification.Definition).IncludeHealthWarnings))
                    {
                        notification.OnHealthIssue(message.HealthCheck);
                        _notificationStatusService.RecordSuccess(notification.Definition.Id);
                    }
                }
                catch (Exception ex)
                {
                    _notificationStatusService.RecordFailure(notification.Definition.Id);
                    _logger.Warn(ex, "Unable to send OnHealthIssue notification to: " + notification.Definition.Name);
                }
            }
        }

        public void Handle(HealthCheckRestoredEvent message)
        {
            if (message.IsInStartupGracePeriod)
            {
                return;
            }

            foreach (var notification in _notificationFactory.OnHealthRestoredEnabled())
            {
                try
                {
                    if (ShouldHandleHealthFailure(message.PreviousCheck, ((NotificationDefinition)notification.Definition).IncludeHealthWarnings))
                    {
                        notification.OnHealthRestored(message.PreviousCheck);
                        _notificationStatusService.RecordSuccess(notification.Definition.Id);
                    }
                }
                catch (Exception ex)
                {
                    _notificationStatusService.RecordFailure(notification.Definition.Id);
                    _logger.Warn(ex, "Unable to send OnHealthRestored notification to: " + notification.Definition.Name);
                }
            }
        }

        public void HandleAsync(DeleteCompletedEvent message)
        {
            ProcessQueue();
        }

        public void HandleAsync(DownloadsProcessedEvent message)
        {
            ProcessQueue();
        }

        public void HandleAsync(HealthCheckCompleteEvent message)
        {
            ProcessQueue();
        }

        private void ProcessQueue()
        {
            foreach (var notification in _notificationFactory.GetAvailableProviders())
            {
                try
                {
                    notification.ProcessQueue();
                }
                catch (Exception ex)
                {
                    _logger.Warn(ex, "Unable to process notification queue for " + notification.Definition.Name);
                }
            }
        }
    }
}
