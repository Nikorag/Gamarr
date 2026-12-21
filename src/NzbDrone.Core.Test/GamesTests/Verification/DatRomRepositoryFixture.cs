using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Games.Verification;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.GamesTests.Verification
{
    [TestFixture]
    public class DatRomRepositoryFixture : DbTest<DatRomRepository, DatRom>
    {
        private DatFile _snes;
        private DatFile _other;

        [SetUp]
        public void Setup()
        {
            var files = Mocker.Resolve<DatFileRepository>();

            _snes = files.Insert(new DatFile { Name = "Nintendo - Super Nintendo Entertainment System", FileName = "snes.dat", PlatformId = "snes", Source = DatSource.NoIntro, Added = DateTime.UtcNow });
            _other = files.Insert(new DatFile { Name = "Testmaker - Other", FileName = "other.dat", PlatformId = null, Added = DateTime.UtcNow });

            Subject.InsertMany(new List<DatRom>
            {
                Rom(_snes, "Alpha.sfc", "aaaaaaaa", new string('a', 32), new string('a', 40)),
                Rom(_snes, "Beta.sfc", "bbbbbbbb", null, null),
                Rom(_other, "Alpha.sfc", "aaaaaaaa", new string('a', 32), new string('a', 40)),
                Rom(_other, "Gamma.sfc", "cccccccc", new string('c', 32), null)
            });
        }

        private static DatRom Rom(DatFile dat, string name, string crc, string md5, string sha1)
        {
            return new DatRom { DatFileId = dat.Id, GameName = name.Replace(".sfc", string.Empty), Name = name, Size = 1024, Crc32 = crc, Md5 = md5, Sha1 = sha1, Status = DatRomStatus.Verified };
        }

        [Test]
        public void should_round_trip_dat_rom()
        {
            var rom = Subject.FindBySha1(new[] { _snes.Id }, new[] { new string('a', 40) }).Single();

            rom.DatFileId.Should().Be(_snes.Id);
            rom.GameName.Should().Be("Alpha");
            rom.Name.Should().Be("Alpha.sfc");
            rom.Size.Should().Be(1024);
            rom.Crc32.Should().Be("aaaaaaaa");
            rom.Md5.Should().Be(new string('a', 32));
            rom.Status.Should().Be(DatRomStatus.Verified);
        }

        [Test]
        public void should_find_by_sha1_only_in_given_dats()
        {
            Subject.FindBySha1(new[] { _snes.Id }, new[] { new string('a', 40) }).Should().ContainSingle(r => r.DatFileId == _snes.Id);
            Subject.FindBySha1(new[] { _snes.Id, _other.Id }, new[] { new string('a', 40) }).Should().HaveCount(2);
            Subject.FindBySha1(Array.Empty<int>(), new[] { new string('a', 40) }).Should().BeEmpty();
        }

        [Test]
        public void should_find_by_md5()
        {
            Subject.FindByMd5(new[] { _other.Id }, new[] { new string('c', 32), new string('a', 32), new string('c', 32) })
                   .Select(r => r.Name).Should().BeEquivalentTo(new[] { "Alpha.sfc", "Gamma.sfc" });
        }

        [Test]
        public void should_find_by_crc32()
        {
            Subject.FindByCrc32(new[] { _snes.Id }, new[] { "bbbbbbbb", "dddddddd" }).Should().ContainSingle(r => r.Name == "Beta.sfc");
        }

        [Test]
        public void should_find_by_name()
        {
            Subject.FindByName(new[] { _snes.Id }, new[] { "Beta.sfc", "Gamma.sfc" }).Should().ContainSingle(r => r.Name == "Beta.sfc");
        }

        [Test]
        public void should_return_nothing_for_only_null_values()
        {
            Subject.FindBySha1(new[] { _snes.Id }, new string[] { null }).Should().BeEmpty();
            Subject.FindByMd5(new[] { _snes.Id }, new string[] { null, null }).Should().BeEmpty();
            Subject.FindByCrc32(new[] { _snes.Id }, Array.Empty<string>()).Should().BeEmpty();
            Subject.FindByName(new[] { _snes.Id }, new string[] { null }).Should().BeEmpty();
        }

        [Test]
        public void should_ignore_null_values_among_others()
        {
            Subject.FindByCrc32(new[] { _snes.Id }, new[] { null, "aaaaaaaa" }).Should().ContainSingle(r => r.Name == "Alpha.sfc");
        }

        [Test]
        public void should_delete_only_roms_of_given_dat()
        {
            Subject.DeleteByDatFileId(_snes.Id);

            Subject.All().Should().HaveCount(2).And.OnlyContain(r => r.DatFileId == _other.Id);
        }

        [Test]
        public void should_get_dat_files_by_platform()
        {
            var files = Mocker.Resolve<DatFileRepository>();

            files.GetByPlatform("snes").Should().ContainSingle(d => d.Id == _snes.Id);
            files.GetByPlatform("gb").Should().BeEmpty();

            var stored = files.Get(_snes.Id);
            stored.Source.Should().Be(DatSource.NoIntro);
            stored.Name.Should().Be("Nintendo - Super Nintendo Entertainment System");
        }
    }
}
