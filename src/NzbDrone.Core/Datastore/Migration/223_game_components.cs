using System;
using System.Collections.Generic;
using System.Data;
using Dapper;
using FluentMigrator;
using NzbDrone.Core.Datastore.Migration.Framework;

namespace NzbDrone.Core.Datastore.Migration
{
    // Components: the base game, updates and DLC of a platform release, each monitored and held on its own.
    // Every platform release gets a base component holding the files it already has.
    [Migration(223)]
    public class game_components : NzbDroneMigrationBase
    {
        protected override void MainDbUpgrade()
        {
            Create.TableForModel("GameComponents")
                  .WithColumn("GameId").AsInt32().NotNullable()
                  .WithColumn("PlatformReleaseId").AsInt32().NotNullable()
                  .WithColumn("Type").AsInt32().NotNullable()
                  .WithColumn("Key").AsString().NotNullable()
                  .WithColumn("Title").AsString().Nullable()
                  .WithColumn("Monitored").AsBoolean().NotNullable()
                  .WithColumn("ExternalIds").AsString().Nullable()
                  .WithColumn("QualityProfileId").AsInt32().Nullable()
                  .WithColumn("Added").AsDateTimeOffset().NotNullable();

            Create.Index("IX_GameComponents_PlatformReleaseId_Key").OnTable("GameComponents")
                  .OnColumn("PlatformReleaseId").Ascending()
                  .OnColumn("Key").Ascending()
                  .WithOptions().Unique();

            Create.Index("IX_GameComponents_GameId").OnTable("GameComponents").OnColumn("GameId");

            Alter.Table("GameFiles").AddColumn("ComponentId").AsInt32().Nullable();
            Create.Index("IX_GameFiles_ComponentId").OnTable("GameFiles").OnColumn("ComponentId");

            // Newer updates are grabbed for a platform release only when it asks for them.
            Alter.Table("PlatformReleases").AddColumn("MonitorUpdates").AsBoolean().NotNullable().WithDefaultValue(false);

            Execute.WithConnection(AddBaseComponents);
        }

        private void AddBaseComponents(IDbConnection conn, IDbTransaction tran)
        {
            var releases = conn.Query<(int Id, int GameId, bool Monitored)>(
                "SELECT \"Id\", \"GameId\", \"Monitored\" FROM \"PlatformReleases\"", transaction: tran);

            var added = DateTime.UtcNow;
            var components = new List<object>();

            foreach (var (id, gameId, monitored) in releases)
            {
                components.Add(new { GameId = gameId, PlatformReleaseId = id, Type = 1, Key = "base", Monitored = monitored, ExternalIds = "{}", Added = added });
            }

            const string insert = "INSERT INTO \"GameComponents\" (\"GameId\", \"PlatformReleaseId\", \"Type\", \"Key\", \"Monitored\", \"ExternalIds\", \"Added\") " +
                                  "VALUES (@GameId, @PlatformReleaseId, @Type, @Key, @Monitored, @ExternalIds, @Added)";

            conn.Execute(insert, components, transaction: tran);

            const string link = "UPDATE \"GameFiles\" SET \"ComponentId\" = (SELECT \"GameComponents\".\"Id\" FROM \"GameComponents\" " +
                                "WHERE \"GameComponents\".\"PlatformReleaseId\" = \"GameFiles\".\"PlatformReleaseId\" AND \"GameComponents\".\"Key\" = 'base')";

            conn.Execute(link, transaction: tran);
        }
    }
}
