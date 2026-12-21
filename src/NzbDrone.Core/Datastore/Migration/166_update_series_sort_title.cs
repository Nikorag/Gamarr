using FluentMigrator;
using NzbDrone.Core.Datastore.Migration.Framework;

namespace NzbDrone.Core.Datastore.Migration
{
    [Migration(166)]
    public class update_series_sort_title : NzbDroneMigrationBase
    {
        // Sonarr recalculated series sort titles here. A Gamarr database never holds series (the TV tables
        // are dropped in migration 220), so there is nothing to update.
        protected override void MainDbUpgrade()
        {
        }
    }
}
