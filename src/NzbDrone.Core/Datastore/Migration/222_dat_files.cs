using FluentMigrator;
using NzbDrone.Core.Datastore.Migration.Framework;

namespace NzbDrone.Core.Datastore.Migration
{
    // DAT files (No-Intro, Redump, TOSEC...) that people add, and the ROM checksums they list, for checking
    // imported files against known good dumps. Gamarr ships no DATs.
    [Migration(222)]
    public class dat_files : NzbDroneMigrationBase
    {
        protected override void MainDbUpgrade()
        {
            Create.TableForModel("DatFiles")
                  .WithColumn("Name").AsString().NotNullable()
                  .WithColumn("Description").AsString().Nullable()
                  .WithColumn("Version").AsString().Nullable()
                  .WithColumn("Author").AsString().Nullable()
                  .WithColumn("Homepage").AsString().Nullable()
                  .WithColumn("Source").AsInt32().NotNullable()
                  .WithColumn("PlatformId").AsString().Nullable()
                  .WithColumn("FileName").AsString().NotNullable()
                  .WithColumn("SourcePath").AsString().Nullable()
                  .WithColumn("SourceModified").AsDateTimeOffset().Nullable()
                  .WithColumn("GameCount").AsInt32().NotNullable()
                  .WithColumn("RomCount").AsInt32().NotNullable()
                  .WithColumn("Added").AsDateTimeOffset().NotNullable();

            Create.TableForModel("DatRoms")
                  .WithColumn("DatFileId").AsInt32().NotNullable()
                  .WithColumn("GameName").AsString().NotNullable()
                  .WithColumn("Name").AsString().NotNullable()
                  .WithColumn("Size").AsInt64().NotNullable()
                  .WithColumn("Crc32").AsString().Nullable()
                  .WithColumn("Md5").AsString().Nullable()
                  .WithColumn("Sha1").AsString().Nullable()
                  .WithColumn("Status").AsInt32().NotNullable();

            Create.Index("IX_DatRoms_DatFileId").OnTable("DatRoms").OnColumn("DatFileId");
            Create.Index("IX_DatRoms_Sha1").OnTable("DatRoms").OnColumn("Sha1");
            Create.Index("IX_DatRoms_Md5").OnTable("DatRoms").OnColumn("Md5");
            Create.Index("IX_DatRoms_Crc32").OnTable("DatRoms").OnColumn("Crc32");
            Create.Index("IX_DatRoms_Name").OnTable("DatRoms").OnColumn("Name");
        }
    }
}
