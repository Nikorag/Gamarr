using System.Collections.Generic;
using System.Linq;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.Games;

namespace NzbDrone.Core.Notifications;

// Links to a game's page on the metadata sources it is known to, for notifications that show links.
public interface INotificationMetadataLinkGenerator
{
    List<NotificationMetadataLink> GenerateLinks(Game game, IEnumerable<int> metadataLinks);
}

public class NotificationMetadataLinkGenerator : INotificationMetadataLinkGenerator
{
    private static readonly Dictionary<MetadataLinkType, (string Source, string Label)> Sources = new()
    {
        { MetadataLinkType.Igdb, (ExternalIdSources.Igdb, "IGDB") },
        { MetadataLinkType.ScreenScraper, (ExternalIdSources.ScreenScraper, "ScreenScraper") },
        { MetadataLinkType.TheGamesDb, (ExternalIdSources.TheGamesDb, "TheGamesDB") }
    };

    private readonly IGameExternalIdRepository _externalIdRepository;

    public NotificationMetadataLinkGenerator(IGameExternalIdRepository externalIdRepository)
    {
        _externalIdRepository = externalIdRepository;
    }

    public List<NotificationMetadataLink> GenerateLinks(Game game, IEnumerable<int> metadataLinks)
    {
        var links = new List<NotificationMetadataLink>();

        if (game == null || game.Id == 0)
        {
            return links;
        }

        var externalIds = _externalIdRepository.GetByGameId(game.Id);

        foreach (var link in metadataLinks)
        {
            var linkType = (MetadataLinkType)link;

            if (!Sources.TryGetValue(linkType, out var source))
            {
                continue;
            }

            var url = externalIds.FirstOrDefault(e => e.Source == source.Source && e.Url.IsNotNullOrWhiteSpace())?.Url;

            if (url != null)
            {
                links.Add(new NotificationMetadataLink(linkType, source.Label, url));
            }
        }

        return links;
    }
}
