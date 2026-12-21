using System.Collections.Generic;
using System.Linq;
using NzbDrone.Core.Games;

namespace NzbDrone.Core.Notifications.Webhook
{
    public class WebhookGame
    {
        public int Id { get; set; }
        public string Title { get; set; }
        public string TitleSlug { get; set; }
        public int Year { get; set; }
        public string MetadataSource { get; set; }
        public string MetadataId { get; set; }
        public List<string> Genres { get; set; }
        public List<WebhookImage> Images { get; set; }
        public List<string> Tags { get; set; }

        public WebhookGame()
        {
        }

        public WebhookGame(Game game, List<string> tags)
        {
            Id = game.Id;
            Title = game.Title;
            TitleSlug = game.TitleSlug;
            Year = game.Year;
            MetadataSource = game.MetadataSource;
            MetadataId = game.MetadataId;
            Genres = game.Genres;
            Images = game.Images.Select(i => new WebhookImage(i)).ToList();
            Tags = tags;
        }
    }
}
