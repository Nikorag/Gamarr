using FluentMigrator;
using NzbDrone.Core.Datastore.Migration.Framework;

namespace NzbDrone.Core.Datastore.Migration
{
    // Gamarr game domain. TV tables are left in place until the TV code paths that use them are
    // replaced (see docs/adr/0002-database-baseline.md); a later migration removes them.
    [Migration(219)]
    public class add_game_domain : NzbDroneMigrationBase
    {
        protected override void MainDbUpgrade()
        {
            Create.TableForModel("Games")
                  .WithColumn("Title").AsString().NotNullable()
                  .WithColumn("CleanTitle").AsString().NotNullable().Indexed()
                  .WithColumn("SortTitle").AsString().Nullable()
                  .WithColumn("TitleSlug").AsString().Nullable().Unique()
                  .WithColumn("Overview").AsString().Nullable()
                  .WithColumn("GameType").AsInt32().NotNullable().WithDefaultValue(0)
                  .WithColumn("Year").AsInt32().NotNullable().WithDefaultValue(0)
                  .WithColumn("FirstReleaseDate").AsDateTimeOffset().Nullable()
                  .WithColumn("AlternativeTitles").AsString().Nullable()
                  .WithColumn("Developers").AsString().Nullable()
                  .WithColumn("Publishers").AsString().Nullable()
                  .WithColumn("Genres").AsString().Nullable()
                  .WithColumn("GameModes").AsString().Nullable()
                  .WithColumn("Franchises").AsString().Nullable()
                  .WithColumn("Images").AsString().Nullable()
                  .WithColumn("MetadataSource").AsString().Nullable()
                  .WithColumn("MetadataId").AsString().Nullable()
                  .WithColumn("Monitored").AsBoolean().NotNullable()
                  .WithColumn("Tags").AsString().Nullable()
                  .WithColumn("Added").AsDateTimeOffset().NotNullable()
                  .WithColumn("LastInfoSync").AsDateTimeOffset().Nullable();

            Create.Index("IX_Games_MetadataSource_MetadataId").OnTable("Games")
                  .OnColumn("MetadataSource").Ascending()
                  .OnColumn("MetadataId").Ascending()
                  .WithOptions().Unique();

            Create.TableForModel("GameExternalIds")
                  .WithColumn("GameId").AsInt32().NotNullable().Indexed()
                  .WithColumn("Source").AsString().NotNullable()
                  .WithColumn("ExternalId").AsString().NotNullable()
                  .WithColumn("Url").AsString().Nullable();

            Create.Index("IX_GameExternalIds_Source_ExternalId").OnTable("GameExternalIds")
                  .OnColumn("Source").Ascending()
                  .OnColumn("ExternalId").Ascending()
                  .WithOptions().Unique();

            Create.TableForModel("PlatformReleases")
                  .WithColumn("GameId").AsInt32().NotNullable().Indexed()
                  .WithColumn("PlatformId").AsString().NotNullable().Indexed()
                  .WithColumn("Title").AsString().Nullable()
                  .WithColumn("Edition").AsString().Nullable()
                  .WithColumn("ReleaseDate").AsDateTimeOffset().Nullable()
                  .WithColumn("RegionalReleases").AsString().Nullable()
                  .WithColumn("Monitored").AsBoolean().NotNullable()
                  .WithColumn("VariantMonitoring").AsInt32().NotNullable().WithDefaultValue(0)
                  .WithColumn("PreferredRegions").AsString().Nullable()
                  .WithColumn("PreferredLanguages").AsString().Nullable()
                  .WithColumn("QualityProfileId").AsInt32().NotNullable()
                  .WithColumn("RootFolderPath").AsString().Nullable()
                  .WithColumn("Path").AsString().Nullable()
                  .WithColumn("Status").AsInt32().NotNullable().WithDefaultValue(0)
                  .WithColumn("Tags").AsString().Nullable()
                  .WithColumn("Added").AsDateTimeOffset().NotNullable()
                  .WithColumn("LastSearchTime").AsDateTimeOffset().Nullable();

            Create.TableForModel("GameFiles")
                  .WithColumn("GameId").AsInt32().NotNullable().Indexed()
                  .WithColumn("PlatformReleaseId").AsInt32().NotNullable().Indexed()
                  .WithColumn("RelativePath").AsString().NotNullable()
                  .WithColumn("Parts").AsString().NotNullable()
                  .WithColumn("Regions").AsString().Nullable()
                  .WithColumn("Languages").AsString().Nullable()
                  .WithColumn("Revision").AsString().Nullable()
                  .WithColumn("Edition").AsString().Nullable()
                  .WithColumn("Flags").AsInt32().NotNullable().WithDefaultValue(0)
                  .WithColumn("ReleaseName").AsString().Nullable()
                  .WithColumn("ReleaseGroup").AsString().Nullable()
                  .WithColumn("OriginalFilePath").AsString().Nullable()
                  .WithColumn("Verification").AsInt32().NotNullable().WithDefaultValue(0)
                  .WithColumn("VerifiedAgainst").AsString().Nullable()
                  .WithColumn("DateAdded").AsDateTimeOffset().NotNullable();

            Create.TableForModel("PlatformMappings")
                  .WithColumn("PlatformId").AsString().NotNullable().Unique()
                  .WithColumn("EmuDeckFolder").AsString().Nullable()
                  .WithColumn("RomMSlug").AsString().Nullable()
                  .WithColumn("CustomFolder").AsString().Nullable();

            Create.TableForModel("GameMetadataSources")
                  .WithColumn("Name").AsString().NotNullable().Unique()
                  .WithColumn("Implementation").AsString().NotNullable()
                  .WithColumn("ConfigContract").AsString().Nullable()
                  .WithColumn("Settings").AsString().Nullable()
                  .WithColumn("EnableSearch").AsBoolean().NotNullable()
                  .WithColumn("EnableRefresh").AsBoolean().NotNullable()
                  .WithColumn("Priority").AsInt32().NotNullable().WithDefaultValue(25)
                  .WithColumn("Tags").AsString().Nullable();

            Create.TableForModel("GameMetadataSourceStatus")
                  .WithColumn("ProviderId").AsInt32().NotNullable().Unique()
                  .WithColumn("InitialFailure").AsDateTimeOffset().Nullable()
                  .WithColumn("MostRecentFailure").AsDateTimeOffset().Nullable()
                  .WithColumn("EscalationLevel").AsInt32().NotNullable()
                  .WithColumn("DisabledTill").AsDateTimeOffset().Nullable();
        }
    }
}
