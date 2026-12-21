using FluentMigrator;
using NzbDrone.Core.Datastore.Migration.Framework;

namespace NzbDrone.Core.Datastore.Migration
{
    [Migration(53)]
    public class add_series_sorttitle : NzbDroneMigrationBase
    {
        // Sonarr also filled in series sort titles here; a Gamarr database never holds series.
        protected override void MainDbUpgrade()
        {
            Create.Column("SortTitle").OnTable("Series").AsString().Nullable();
        }
    }
}
