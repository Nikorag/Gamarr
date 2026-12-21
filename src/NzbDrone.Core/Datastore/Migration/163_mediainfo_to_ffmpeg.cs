using FluentMigrator;
using NzbDrone.Core.Datastore.Migration.Framework;

namespace NzbDrone.Core.Datastore.Migration
{
    [Migration(163)]
    public class mediainfo_to_ffmpeg : NzbDroneMigrationBase
    {
        // Sonarr converted the media info of existing episode files here. A Gamarr database never holds
        // episode files (the TV tables are dropped in migration 220), so there is nothing to convert.
        protected override void MainDbUpgrade()
        {
        }
    }
}
