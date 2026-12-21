using FluentMigrator;
using NzbDrone.Core.Datastore.Migration.Framework;

namespace NzbDrone.Core.Datastore.Migration
{
    // Moves activity (history, blocklist, pending releases, download history) from series and episodes to games
    // and platform releases, and removes the TV tables. Rows that point at series or episodes cannot be mapped
    // to a game, so the activity tables are recreated empty rather than converted.
    [Migration(220)]
    public class game_activity : NzbDroneMigrationBase
    {
        private const string UnverifiedQuality = "{\"quality\": 103, \"revision\": {\"version\": 1, \"real\": 0, \"isRepack\": false}}";

        protected override void MainDbUpgrade()
        {
            Delete.Table("History");
            Create.TableForModel("History")
                  .WithColumn("GameId").AsInt32().NotNullable()
                  .WithColumn("PlatformReleaseId").AsInt32().NotNullable()
                  .WithColumn("SourceTitle").AsString().NotNullable()
                  .WithColumn("Date").AsDateTimeOffset().NotNullable()
                  .WithColumn("Quality").AsString().NotNullable()
                  .WithColumn("Languages").AsString().NotNullable()
                  .WithColumn("Data").AsString().NotNullable()
                  .WithColumn("EventType").AsInt32().Nullable()
                  .WithColumn("DownloadId").AsString().Nullable();

            Create.Index().OnTable("History").OnColumn("GameId");
            Create.Index().OnTable("History").OnColumn("PlatformReleaseId").Ascending().OnColumn("Date").Descending();
            Create.Index().OnTable("History").OnColumn("DownloadId").Ascending().OnColumn("Date").Descending();
            Create.Index().OnTable("History").OnColumn("Date");
            Create.Index().OnTable("History").OnColumn("EventType");

            Delete.Table("Blocklist");
            Create.TableForModel("Blocklist")
                  .WithColumn("GameId").AsInt32().NotNullable()
                  .WithColumn("PlatformReleaseId").AsInt32().NotNullable().Indexed()
                  .WithColumn("SourceTitle").AsString().NotNullable()
                  .WithColumn("Quality").AsString().NotNullable()
                  .WithColumn("Languages").AsString().NotNullable()
                  .WithColumn("Date").AsDateTimeOffset().NotNullable()
                  .WithColumn("PublishedDate").AsDateTimeOffset().Nullable()
                  .WithColumn("Size").AsInt64().Nullable()
                  .WithColumn("Protocol").AsInt32().Nullable()
                  .WithColumn("Indexer").AsString().Nullable()
                  .WithColumn("IndexerFlags").AsInt32().NotNullable().WithDefaultValue(0)
                  .WithColumn("Message").AsString().Nullable()
                  .WithColumn("TorrentInfoHash").AsString().Nullable();

            Delete.Table("PendingReleases");
            Create.TableForModel("PendingReleases")
                  .WithColumn("GameId").AsInt32().NotNullable()
                  .WithColumn("PlatformReleaseId").AsInt32().NotNullable().Indexed()
                  .WithColumn("Title").AsString().NotNullable()
                  .WithColumn("Added").AsDateTimeOffset().NotNullable()
                  .WithColumn("Release").AsString().NotNullable()
                  .WithColumn("Reason").AsInt32().NotNullable()
                  .WithColumn("AdditionalInfo").AsString().Nullable();

            Delete.Table("DownloadHistory");
            Create.TableForModel("DownloadHistory")
                  .WithColumn("EventType").AsInt32().NotNullable().Indexed()
                  .WithColumn("GameId").AsInt32().NotNullable().Indexed()
                  .WithColumn("PlatformReleaseId").AsInt32().NotNullable()
                  .WithColumn("DownloadId").AsString().NotNullable().Indexed()
                  .WithColumn("SourceTitle").AsString().NotNullable()
                  .WithColumn("Date").AsDateTimeOffset().NotNullable()
                  .WithColumn("Protocol").AsInt32().Nullable()
                  .WithColumn("IndexerId").AsInt32().Nullable()
                  .WithColumn("DownloadClientId").AsInt32().Nullable()
                  .WithColumn("Release").AsString().Nullable()
                  .WithColumn("Data").AsString().Nullable();

            Alter.Table("GameFiles")
                 .AddColumn("Quality").AsString().NotNullable().WithDefaultValue(UnverifiedQuality)
                 .AddColumn("IndexerFlags").AsInt32().NotNullable().WithDefaultValue(0);

            // Notification events: series add/delete become game add/delete; the episode file events go until
            // import (milestone 1D) brings their game equivalents.
            Rename.Column("OnSeriesAdd").OnTable("Notifications").To("OnGameAdd");
            Rename.Column("OnSeriesDelete").OnTable("Notifications").To("OnGameDelete");
            Delete.Column("OnDownload").FromTable("Notifications");
            Delete.Column("OnUpgrade").FromTable("Notifications");
            Delete.Column("OnRename").FromTable("Notifications");
            Delete.Column("OnImportComplete").FromTable("Notifications");
            Delete.Column("OnEpisodeFileDelete").FromTable("Notifications");
            Delete.Column("OnEpisodeFileDeleteForUpgrade").FromTable("Notifications");

            Delete.Table("Series");
            Delete.Table("Episodes");
            Delete.Table("EpisodeFiles");
            Delete.Table("SceneMappings");
            Delete.Table("ImportLists");
            Delete.Table("ImportListItems");
            Delete.Table("ImportListStatus");
            Delete.Table("ImportListExclusions");
            Delete.Table("ExtraFiles");
            Delete.Table("MetadataFiles");
            Delete.Table("SubtitleFiles");
            Delete.Table("Metadata");
            Delete.Table("NamingConfig");
            Delete.Table("AutoTagging");
        }
    }
}
