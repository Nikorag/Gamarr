using FluentMigrator;
using NzbDrone.Core.Datastore.Migration.Framework;

namespace NzbDrone.Core.Datastore.Migration
{
    // Root folders choose a library layout (EmuDeck by default, the layout the 1B library scanner already reads),
    // and notifications can fire when a game is imported or upgraded.
    [Migration(221)]
    public class import_layouts : NzbDroneMigrationBase
    {
        protected override void MainDbUpgrade()
        {
            Alter.Table("RootFolders")
                 .AddColumn("Layout").AsInt32().NotNullable().WithDefaultValue(0)
                 .AddColumn("CustomPlatformFolder").AsString().Nullable();

            Alter.Table("Notifications")
                 .AddColumn("OnImport").AsBoolean().NotNullable().WithDefaultValue(false)
                 .AddColumn("OnUpgrade").AsBoolean().NotNullable().WithDefaultValue(false);
        }
    }
}
