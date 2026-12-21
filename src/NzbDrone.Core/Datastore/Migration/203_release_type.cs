using FluentMigrator;
using NzbDrone.Core.Datastore.Migration.Framework;

namespace NzbDrone.Core.Datastore.Migration
{
    [Migration(203)]
    public class release_type : NzbDroneMigrationBase
    {
        // Sonarr also worked out the release type of existing episode files here; a Gamarr database never holds them.
        protected override void MainDbUpgrade()
        {
            Alter.Table("Blocklist").AddColumn("ReleaseType").AsInt32().WithDefaultValue(0);
            Alter.Table("EpisodeFiles").AddColumn("ReleaseType").AsInt32().WithDefaultValue(0);
        }
    }
}
