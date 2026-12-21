using FluentMigrator;
using NzbDrone.Core.Datastore.Migration.Framework;

namespace NzbDrone.Core.Datastore.Migration
{
    [Migration(195)]
    public class parse_language_tags_from_existing_subtitle_files : NzbDroneMigrationBase
    {
        // Sonarr parsed language tags from existing subtitle files here; a Gamarr database never holds subtitle files.
        protected override void MainDbUpgrade()
        {
        }
    }
}
