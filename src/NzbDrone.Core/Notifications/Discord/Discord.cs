using System;
using System.Collections.Generic;
using System.Linq;
using FluentValidation.Results;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.Configuration;
using NzbDrone.Core.Games;
using NzbDrone.Core.Localization;
using NzbDrone.Core.MediaCover;
using NzbDrone.Core.Notifications.Discord.Payloads;
using NzbDrone.Core.Platforms;
using NzbDrone.Core.Validation;

namespace NzbDrone.Core.Notifications.Discord
{
    public class Discord : NotificationBase<DiscordSettings>
    {
        private static readonly int[] AllMetadataLinks = Enum.GetValues<MetadataLinkType>().Select(t => (int)t).ToArray();

        private readonly IDiscordProxy _proxy;
        private readonly IConfigFileProvider _configFileProvider;
        private readonly ILocalizationService _localizationService;
        private readonly IPlatformRegistry _platformRegistry;
        private readonly INotificationMetadataLinkGenerator _linkGenerator;

        public Discord(IDiscordProxy proxy,
                       IConfigFileProvider configFileProvider,
                       ILocalizationService localizationService,
                       IPlatformRegistry platformRegistry,
                       INotificationMetadataLinkGenerator linkGenerator)
        {
            _proxy = proxy;
            _configFileProvider = configFileProvider;
            _localizationService = localizationService;
            _platformRegistry = platformRegistry;
            _linkGenerator = linkGenerator;
        }

        public override string Name => "Discord";
        public override string Link => "https://support.discordapp.com/hc/en-us/articles/228383668-Intro-to-Webhooks";

        private string AuthorName => Settings.Author.IsNullOrWhiteSpace() ? _configFileProvider.InstanceName : Settings.Author;

        public override void OnGrab(GrabMessage message)
        {
            var game = message.Game;
            var remoteGame = message.RemoteGame;

            var embed = new Embed
            {
                Author = new DiscordAuthor { Name = AuthorName },
                Url = FirstLink(game),
                Description = GAME_GRABBED_TITLE,
                Title = GetTitle(game, message.PlatformRelease),
                Color = (int)DiscordColors.Standard,
                Fields = new List<DiscordField>(),
                Timestamp = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ")
            };

            if (Settings.GrabFields.Contains((int)DiscordGrabFieldType.Poster))
            {
                embed.Thumbnail = new DiscordImage { Url = ImageUrl(game, MediaCoverTypes.Poster) };
            }

            if (Settings.GrabFields.Contains((int)DiscordGrabFieldType.Fanart))
            {
                embed.Image = new DiscordImage { Url = ImageUrl(game, MediaCoverTypes.Fanart) ?? ImageUrl(game, MediaCoverTypes.Screenshot) };
            }

            foreach (var field in Settings.GrabFields)
            {
                var discordField = new DiscordField();

                switch ((DiscordGrabFieldType)field)
                {
                    case DiscordGrabFieldType.Overview:
                        discordField.Name = "Overview";
                        discordField.Value = Truncate(game.Overview, 300);
                        break;
                    case DiscordGrabFieldType.Platform:
                        discordField.Name = "Platform";
                        discordField.Inline = true;
                        discordField.Value = PlatformName(message.PlatformRelease);
                        break;
                    case DiscordGrabFieldType.Genres:
                        discordField.Name = "Genres";
                        discordField.Value = game.Genres?.Take(5).Join(", ");
                        break;
                    case DiscordGrabFieldType.Quality:
                        discordField.Name = "Quality";
                        discordField.Inline = true;
                        discordField.Value = message.Quality?.Quality.Name;
                        break;
                    case DiscordGrabFieldType.Group:
                        discordField.Name = "Group";
                        discordField.Value = remoteGame.ParsedRelease?.ReleaseGroup;
                        break;
                    case DiscordGrabFieldType.Size:
                        discordField.Name = "Size";
                        discordField.Value = BytesToString(remoteGame.Release.Size);
                        discordField.Inline = true;
                        break;
                    case DiscordGrabFieldType.Release:
                        discordField.Name = "Release";
                        discordField.Value = string.Format("```{0}```", remoteGame.Release.Title);
                        break;
                    case DiscordGrabFieldType.Links:
                        discordField.Name = "Links";
                        discordField.Value = GetLinksString(game);
                        break;
                    case DiscordGrabFieldType.CustomFormats:
                        discordField.Name = "Custom Formats";
                        discordField.Value = string.Join("|", remoteGame.CustomFormats);
                        break;
                    case DiscordGrabFieldType.CustomFormatScore:
                        discordField.Name = "Custom Format Score";
                        discordField.Value = remoteGame.CustomFormatScore.ToString();
                        break;
                    case DiscordGrabFieldType.Indexer:
                        discordField.Name = "Indexer";
                        discordField.Value = remoteGame.Release.Indexer;
                        break;
                    case DiscordGrabFieldType.MatchConfidence:
                        discordField.Name = "Match";
                        discordField.Inline = true;
                        discordField.Value = remoteGame.MatchOverridden ? "Chosen manually" : $"{remoteGame.MatchConfidence}%";
                        break;
                }

                if (discordField.Name.IsNotNullOrWhiteSpace() && discordField.Value.IsNotNullOrWhiteSpace())
                {
                    embed.Fields.Add(discordField);
                }
            }

            _proxy.SendPayload(CreatePayload(null, new List<Embed> { embed }), Settings);
        }

        public override void OnGameAdd(GameAddMessage message)
        {
            SendGameEmbed(message.Game, GAME_ADDED_TITLE, (int)DiscordColors.Success);
        }

        public override void OnImport(ImportMessage message)
        {
            SendGameEmbed(message.Game, ImportTitle(message, false), (int)DiscordColors.Success);
        }

        public override void OnGameDelete(GameDeleteMessage deleteMessage)
        {
            SendGameEmbed(deleteMessage.Game, deleteMessage.DeletedFilesMessage, (int)DiscordColors.Danger);
        }

        public override void OnHealthIssue(HealthCheck.HealthCheck healthCheck)
        {
            var embed = new Embed
            {
                Author = new DiscordAuthor
                {
                    Name = AuthorName,
                },
                Title = healthCheck.Source.Name,
                Description = healthCheck.Message,
                Timestamp = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ"),
                Color = healthCheck.Type == HealthCheck.HealthCheckResult.Warning ? (int)DiscordColors.Warning : (int)DiscordColors.Danger
            };

            var payload = CreatePayload(null, new List<Embed> { embed });

            _proxy.SendPayload(payload, Settings);
        }

        public override void OnHealthRestored(HealthCheck.HealthCheck previousCheck)
        {
            var embed = new Embed
            {
                Author = new DiscordAuthor
                {
                    Name = AuthorName,
                },
                Title = "Health Issue Resolved: " + previousCheck.Source.Name,
                Description = $"The following issue is now resolved: {previousCheck.Message}",
                Timestamp = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ"),
                Color = (int)DiscordColors.Success
            };

            var payload = CreatePayload(null, new List<Embed> { embed });

            _proxy.SendPayload(payload, Settings);
        }

        public override void OnApplicationUpdate(ApplicationUpdateMessage updateMessage)
        {
            var embed = new Embed
            {
                Author = new DiscordAuthor
                {
                    Name = AuthorName,
                },
                Title = APPLICATION_UPDATE_TITLE,
                Timestamp = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ"),
                Color = (int)DiscordColors.Standard,
                Fields = new List<DiscordField>()
                {
                    new()
                    {
                        Name = "Previous Version",
                        Value = updateMessage.PreviousVersion.ToString()
                    },
                    new()
                    {
                        Name = "New Version",
                        Value = updateMessage.NewVersion.ToString()
                    }
                },
            };

            var payload = CreatePayload(null, new List<Embed> { embed });

            _proxy.SendPayload(payload, Settings);
        }

        public override void OnManualInteractionRequired(ManualInteractionRequiredMessage message)
        {
            var game = message.Game;
            var remoteGame = message.RemoteGame;

            var embed = new Embed
            {
                Author = new DiscordAuthor { Name = AuthorName },
                Url = FirstLink(game),
                Description = "Manual interaction needed",
                Title = GetTitle(game, message.PlatformRelease) ?? message.TrackedDownload.DownloadItem.Title,
                Color = (int)DiscordColors.Standard,
                Fields = new List<DiscordField>(),
                Timestamp = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ")
            };

            if (Settings.ManualInteractionFields.Contains((int)DiscordManualInteractionFieldType.Poster))
            {
                embed.Thumbnail = new DiscordImage { Url = ImageUrl(game, MediaCoverTypes.Poster) };
            }

            if (Settings.ManualInteractionFields.Contains((int)DiscordManualInteractionFieldType.Fanart))
            {
                embed.Image = new DiscordImage { Url = ImageUrl(game, MediaCoverTypes.Fanart) ?? ImageUrl(game, MediaCoverTypes.Screenshot) };
            }

            foreach (var field in Settings.ManualInteractionFields)
            {
                var discordField = new DiscordField();

                switch ((DiscordManualInteractionFieldType)field)
                {
                    case DiscordManualInteractionFieldType.Overview:
                        discordField.Name = "Overview";
                        discordField.Value = Truncate(game?.Overview, 300);
                        break;
                    case DiscordManualInteractionFieldType.Platform:
                        discordField.Name = "Platform";
                        discordField.Inline = true;
                        discordField.Value = PlatformName(message.PlatformRelease);
                        break;
                    case DiscordManualInteractionFieldType.Genres:
                        discordField.Name = "Genres";
                        discordField.Value = game?.Genres?.Take(5).Join(", ");
                        break;
                    case DiscordManualInteractionFieldType.Quality:
                        discordField.Name = "Quality";
                        discordField.Inline = true;
                        discordField.Value = message.Quality?.Quality?.Name;
                        break;
                    case DiscordManualInteractionFieldType.Group:
                        discordField.Name = "Group";
                        discordField.Value = remoteGame?.ParsedRelease?.ReleaseGroup;
                        break;
                    case DiscordManualInteractionFieldType.Size:
                        discordField.Name = "Size";
                        discordField.Value = BytesToString(message.TrackedDownload.DownloadItem.TotalSize);
                        discordField.Inline = true;
                        break;
                    case DiscordManualInteractionFieldType.DownloadTitle:
                        discordField.Name = "Download";
                        discordField.Value = $"```{message.TrackedDownload.DownloadItem.Title}```";
                        break;
                    case DiscordManualInteractionFieldType.Links:
                        discordField.Name = "Links";
                        discordField.Value = GetLinksString(game);
                        break;
                }

                if (discordField.Name.IsNotNullOrWhiteSpace() && discordField.Value.IsNotNullOrWhiteSpace())
                {
                    embed.Fields.Add(discordField);
                }
            }

            _proxy.SendPayload(CreatePayload(null, new List<Embed> { embed }), Settings);
        }

        public override ValidationResult Test()
        {
            var failures = new List<ValidationFailure>();

            failures.AddIfNotNull(TestMessage());

            return new ValidationResult(failures);
        }

        public ValidationFailure TestMessage()
        {
            try
            {
                var message = $"Test message from Gamarr posted at {DateTime.Now}";
                var payload = CreatePayload(message);

                _proxy.SendPayload(payload, Settings);
            }
            catch (DiscordException ex)
            {
                return new NzbDroneValidationFailure(string.Empty, _localizationService.GetLocalizedString("NotificationsValidationUnableToSendTestMessage", new Dictionary<string, object> { { "exceptionMessage", ex.Message } }));
            }

            return null;
        }

        private DiscordPayload CreatePayload(string message, List<Embed> embeds = null)
        {
            var avatar = Settings.Avatar;

            var payload = new DiscordPayload
            {
                Username = Settings.Username,
                Content = message,
                Embeds = embeds
            };

            if (avatar.IsNotNullOrWhiteSpace())
            {
                payload.AvatarUrl = avatar;
            }

            if (Settings.Username.IsNotNullOrWhiteSpace())
            {
                payload.Username = Settings.Username;
            }

            return payload;
        }

        private string BytesToString(long byteCount)
        {
            string[] suf = { "B", "KB", "MB", "GB", "TB", "PB", "EB" }; // Longs run out around EB
            if (byteCount == 0)
            {
                return "0 " + suf[0];
            }

            var bytes = Math.Abs(byteCount);
            var place = Convert.ToInt32(Math.Floor(Math.Log(bytes, 1024)));
            var num = Math.Round(bytes / Math.Pow(1024, place), 1);
            return string.Format("{0} {1}", (Math.Sign(byteCount) * num).ToString(), suf[place]);
        }

        private void SendGameEmbed(Game game, string description, int color)
        {
            var embed = new Embed
            {
                Author = new DiscordAuthor { Name = AuthorName },
                Url = FirstLink(game),
                Title = game.Title,
                Description = description,
                Color = color,
                Fields = new List<DiscordField>(),
                Thumbnail = new DiscordImage { Url = ImageUrl(game, MediaCoverTypes.Poster) },
                Image = new DiscordImage { Url = ImageUrl(game, MediaCoverTypes.Fanart) ?? ImageUrl(game, MediaCoverTypes.Screenshot) }
            };

            var links = GetLinksString(game);

            if (links.IsNotNullOrWhiteSpace())
            {
                embed.Fields.Add(new DiscordField { Name = "Links", Value = links });
            }

            _proxy.SendPayload(CreatePayload(null, new List<Embed> { embed }), Settings);
        }

        private static string ImageUrl(Game game, MediaCoverTypes coverType)
        {
            return game?.Images?.FirstOrDefault(x => x.CoverType == coverType)?.RemoteUrl;
        }

        private static string Truncate(string text, int length)
        {
            text ??= "";

            return text.Length <= length ? text : $"{text.AsSpan(0, length)}...";
        }

        private string PlatformName(PlatformRelease platformRelease)
        {
            return platformRelease == null ? null : _platformRegistry.Find(platformRelease.PlatformId)?.Name ?? platformRelease.PlatformId;
        }

        private string FirstLink(Game game)
        {
            return _linkGenerator.GenerateLinks(game, AllMetadataLinks).FirstOrDefault()?.Link;
        }

        private string GetLinksString(Game game)
        {
            var links = _linkGenerator.GenerateLinks(game, AllMetadataLinks);

            return links.Any() ? string.Join(" / ", links.Select(l => $"[{l.Label}]({l.Link})")) : null;
        }

        private string GetTitle(Game game, PlatformRelease platformRelease)
        {
            if (game == null)
            {
                return null;
            }

            var platformName = PlatformName(platformRelease);
            var title = platformName == null ? game.Title : $"{game.Title} ({platformName})";

            return title.Length > 256 ? $"{title.AsSpan(0, 253)}..." : title;
        }
    }
}
