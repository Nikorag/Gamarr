using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using FluentValidation.Results;
using NLog;
using NzbDrone.Core.Games;
using NzbDrone.Core.Localization;
using NzbDrone.Core.MediaCover;

namespace NzbDrone.Core.Notifications.Gotify
{
    public class Gotify : NotificationBase<GotifySettings>
    {
        private readonly IGotifyProxy _proxy;
        private readonly ILocalizationService _localizationService;
        private readonly INotificationMetadataLinkGenerator _linkGenerator;
        private readonly Logger _logger;

        public Gotify(IGotifyProxy proxy, ILocalizationService localizationService, INotificationMetadataLinkGenerator linkGenerator, Logger logger)
        {
            _proxy = proxy;
            _localizationService = localizationService;
            _linkGenerator = linkGenerator;
            _logger = logger;
        }

        public override string Name => "Gotify";
        public override string Link => "https://gotify.net/";

        public override void OnGrab(GrabMessage message)
        {
            SendNotification(GAME_GRABBED_TITLE, message.Message, message.Game);
        }

        public override void OnGameAdd(GameAddMessage message)
        {
            SendNotification(GAME_ADDED_TITLE, message.Message, message.Game);
        }

        public override void OnImport(ImportMessage message)
        {
            SendNotification(ImportTitle(message, false), message.Message, message.Game);
        }

        public override void OnGameDelete(GameDeleteMessage message)
        {
            SendNotification(GAME_DELETED_TITLE, message.Message, message.Game);
        }

        public override void OnHealthIssue(HealthCheck.HealthCheck healthCheck)
        {
            SendNotification(HEALTH_ISSUE_TITLE, healthCheck.Message, null);
        }

        public override void OnHealthRestored(HealthCheck.HealthCheck previousCheck)
        {
            SendNotification(HEALTH_RESTORED_TITLE, $"The following issue is now resolved: {previousCheck.Message}", null);
        }

        public override void OnApplicationUpdate(ApplicationUpdateMessage message)
        {
            SendNotification(APPLICATION_UPDATE_TITLE, message.Message, null);
        }

        public override void OnManualInteractionRequired(ManualInteractionRequiredMessage message)
        {
            SendNotification(MANUAL_INTERACTION_REQUIRED_TITLE, message.Message, message.Game);
        }

        public override ValidationResult Test()
        {
            var failures = new List<ValidationFailure>();

            try
            {
                var isMarkdown = false;
                const string title = "Test Notification";

                var sb = new StringBuilder();
                sb.AppendLine("This is a test message from Gamarr");

                var payload = new GotifyMessage
                {
                    Title = title,
                    Priority = Settings.Priority
                };

                payload.Message = sb.ToString();
                payload.SetContentType(isMarkdown);

                _proxy.SendNotification(payload, Settings);
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Unable to send test message");
                failures.Add(new ValidationFailure(string.Empty, _localizationService.GetLocalizedString("NotificationsValidationUnableToSendTestMessage", new Dictionary<string, object> { { "exceptionMessage", ex.Message } })));
            }

            return new ValidationResult(failures);
        }

        private void SendNotification(string title, string message, Game game)
        {
            var isMarkdown = false;
            var sb = new StringBuilder();

            sb.AppendLine(message);

            var payload = new GotifyMessage
            {
                Title = title,
                Priority = Settings.Priority
            };

            if (game != null)
            {
                if (Settings.IncludeSeriesPoster)
                {
                    var poster = game.Images.FirstOrDefault(x => x.CoverType == MediaCoverTypes.Poster)?.RemoteUrl;

                    if (poster != null)
                    {
                        isMarkdown = true;
                        sb.AppendLine($"\r![]({poster})");
                        payload.SetImage(poster);
                    }
                }

                var links = _linkGenerator.GenerateLinks(game, Settings.MetadataLinks);

                if (links.Any())
                {
                    isMarkdown = true;
                    sb.AppendLine("");

                    foreach (var link in links)
                    {
                        sb.AppendLine($"[{link.Label}]({link.Link})");

                        if ((int?)link.Type == Settings.PreferredMetadataLink)
                        {
                            payload.SetClickUrl(link.Link);
                        }
                    }
                }
            }

            payload.Message = sb.ToString();
            payload.SetContentType(isMarkdown);

            _proxy.SendNotification(payload, Settings);
        }
    }
}
