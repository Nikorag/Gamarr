using NzbDrone.Core.GameMetadata;
using Sonarr.Api.V3;

namespace Gamarr.Api.V1.MetadataSources
{
    public class MetadataSourceResource : ProviderResource<MetadataSourceResource>
    {
        public bool EnableSearch { get; set; }
        public bool EnableRefresh { get; set; }
        public bool SupportsSearch { get; set; }
        public int Priority { get; set; }
    }

    public class MetadataSourceResourceMapper : ProviderResourceMapper<MetadataSourceResource, GameMetadataSourceDefinition>
    {
        public override MetadataSourceResource ToResource(GameMetadataSourceDefinition definition)
        {
            if (definition == null)
            {
                return null;
            }

            var resource = base.ToResource(definition);

            resource.EnableSearch = definition.EnableSearch;
            resource.EnableRefresh = definition.EnableRefresh;
            resource.SupportsSearch = definition.SupportsSearch;
            resource.Priority = definition.Priority;
            resource.InfoLink = InfoLink(definition.Implementation);

            return resource;
        }

        public override GameMetadataSourceDefinition ToModel(MetadataSourceResource resource, GameMetadataSourceDefinition existingDefinition)
        {
            if (resource == null)
            {
                return null;
            }

            var definition = base.ToModel(resource, existingDefinition);

            definition.EnableSearch = resource.EnableSearch;
            definition.EnableRefresh = resource.EnableRefresh;
            definition.Priority = resource.Priority;

            return definition;
        }

        private static string InfoLink(string implementation)
        {
            return implementation switch
            {
                "Igdb" => "https://api-docs.igdb.com/#getting-started",
                "ScreenScraper" => "https://www.screenscraper.fr/webapi2.php",
                "TheGamesDb" => "https://api.thegamesdb.net/",
                _ => null
            };
        }
    }

    public class MetadataSourceBulkResource : ProviderBulkResource<MetadataSourceBulkResource>
    {
        public bool? EnableSearch { get; set; }
        public bool? EnableRefresh { get; set; }
        public int? Priority { get; set; }
    }

    public class MetadataSourceBulkResourceMapper : ProviderBulkResourceMapper<MetadataSourceBulkResource, GameMetadataSourceDefinition>
    {
        public override System.Collections.Generic.List<GameMetadataSourceDefinition> UpdateModel(MetadataSourceBulkResource resource, System.Collections.Generic.List<GameMetadataSourceDefinition> existingDefinitions)
        {
            if (resource == null)
            {
                return new System.Collections.Generic.List<GameMetadataSourceDefinition>();
            }

            existingDefinitions.ForEach(existing =>
            {
                existing.EnableSearch = resource.EnableSearch ?? existing.EnableSearch;
                existing.EnableRefresh = resource.EnableRefresh ?? existing.EnableRefresh;
                existing.Priority = resource.Priority ?? existing.Priority;
            });

            return existingDefinitions;
        }
    }
}
