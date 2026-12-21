using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Common.Disk;
using NzbDrone.Core.Configuration;
using NzbDrone.Core.Games.Verification;
using NzbDrone.Core.Messaging.Events;
using NzbDrone.Core.Platforms;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Core.Test.GamesTests.Import;
using NzbDrone.Test.Common;

namespace NzbDrone.Core.Test.GamesTests.Verification
{
    [TestFixture]
    public class DatServiceFixture : CoreTest<DatService>
    {
        private const string SnesName = "Nintendo - Super Nintendo Entertainment System";

        private List<DatFile> _dats;
        private List<DatRom> _roms;
        private List<DatFilesChangedEvent> _events;
        private int _nextId;
        private string _folder;

        [SetUp]
        public void Setup()
        {
            _dats = new List<DatFile>();
            _roms = new List<DatRom>();
            _events = new List<DatFilesChangedEvent>();
            _nextId = 1;
            _folder = Path.Combine(TempFolder, "dats");
            Directory.CreateDirectory(_folder);

            Mocker.GetMock<IPlatformMappingRepository>().Setup(s => s.All()).Returns(new List<PlatformMapping>());
            Mocker.SetConstant<IPlatformRegistry>(Mocker.Resolve<PlatformRegistry>());
            Mocker.SetConstant<IDiskProvider>(new TestDiskProvider());

            var files = Mocker.GetMock<IDatFileRepository>();
            files.Setup(s => s.All()).Returns(() => _dats.ToList());
            files.Setup(s => s.Get(It.IsAny<int>())).Returns<int>(id => _dats.Single(d => d.Id == id));
            files.Setup(s => s.Insert(It.IsAny<DatFile>())).Returns<DatFile>(d =>
            {
                d.Id = _nextId++;
                _dats.Add(d);
                return d;
            });
            files.Setup(s => s.Delete(It.IsAny<int>())).Callback<int>(id => _dats.RemoveAll(d => d.Id == id));

            var roms = Mocker.GetMock<IDatRomRepository>();
            roms.Setup(s => s.InsertMany(It.IsAny<IList<DatRom>>())).Callback<IList<DatRom>>(r => _roms.AddRange(r));
            roms.Setup(s => s.DeleteByDatFileId(It.IsAny<int>())).Callback<int>(id => _roms.RemoveAll(r => r.DatFileId == id));

            Mocker.GetMock<IEventAggregator>()
                  .Setup(s => s.PublishEvent(It.IsAny<DatFilesChangedEvent>()))
                  .Callback<DatFilesChangedEvent>(e => _events.Add(e));
        }

        private static string XmlDat(string name, string homepage = "No-Intro", params string[] games)
        {
            var builder = new StringBuilder("<?xml version=\"1.0\"?>\n<datafile>\n<header>");

            if (name != null)
            {
                builder.Append($"<name>{name}</name>");
            }

            builder.Append($"<description>{name}</description><homepage>{homepage}</homepage></header>\n");

            if (games.Length == 0)
            {
                games = new[] { "Alpha Quest (World)" };
            }

            for (var i = 0; i < games.Length; i++)
            {
                builder.Append($"<game name=\"{games[i]}\"><rom name=\"{games[i]}.sfc\" size=\"{1024 + i}\" crc=\"{i:x8}\" sha1=\"{i:x40}\"/></game>\n");
            }

            builder.Append("</datafile>");

            return builder.ToString();
        }

        private static Stream ToStream(string text) => new MemoryStream(Encoding.UTF8.GetBytes(text));

        private static byte[] Zip(params (string Name, string Content)[] entries)
        {
            using var memory = new MemoryStream();

            using (var zip = new ZipArchive(memory, ZipArchiveMode.Create, true))
            {
                foreach (var (name, content) in entries)
                {
                    using var writer = new StreamWriter(zip.CreateEntry(name).Open());
                    writer.Write(content);
                }
            }

            return memory.ToArray();
        }

        private void GivenDatFolder(string folder)
        {
            Mocker.GetMock<IConfigService>().SetupGet(s => s.DatFolder).Returns(folder);
        }

        private string WriteDat(string relativePath, string content, DateTime? modified = null)
        {
            var path = Path.Combine(_folder, relativePath.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, content);
            File.SetLastWriteTimeUtc(path, modified ?? new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc));

            return path;
        }

        [Test]
        public void should_add_dat_with_recognised_platform_and_source()
        {
            var added = Subject.Add(ToStream(XmlDat(SnesName, "No-Intro", "Alpha Quest (World)", "Beta Racer (Europe)")), "snes.dat");

            var dat = added.Single();
            dat.Id.Should().BeGreaterThan(0);
            dat.Name.Should().Be(SnesName);
            dat.PlatformId.Should().Be("snes");
            dat.Source.Should().Be(DatSource.NoIntro);
            dat.FileName.Should().Be("snes.dat");
            dat.GameCount.Should().Be(2);
            dat.RomCount.Should().Be(2);
            dat.SourcePath.Should().BeNull();

            _roms.Should().HaveCount(2).And.OnlyContain(r => r.DatFileId == dat.Id);
            _events.Single().PlatformIds.Should().Equal("snes");
        }

        [TestCase("http://redump.org/", DatSource.Redump)]
        [TestCase("TOSEC", DatSource.Tosec)]
        [TestCase("Example", DatSource.Other)]
        public void should_detect_source(string homepage, DatSource source)
        {
            Subject.Add(ToStream(XmlDat("Some DAT", homepage)), "some.dat").Single().Source.Should().Be(source);
        }

        [Test]
        public void should_leave_platform_unset_when_not_recognised()
        {
            var dat = Subject.Add(ToStream(XmlDat("Testmaker - Imaginary Console")), "x.dat").Single();

            dat.PlatformId.Should().BeNull();
            _events.Single().PlatformIds.Should().BeEmpty();
        }

        [Test]
        public void should_name_dat_after_file_when_header_has_no_name()
        {
            var dat = Subject.Add(ToStream(XmlDat(null)), "Sony - PlayStation - Datfile (12).dat").Single();

            dat.Name.Should().Be("Sony - PlayStation - Datfile (12)");
            dat.PlatformId.Should().Be("psx");
        }

        [Test]
        public void should_reject_a_dat_without_roms()
        {
            Assert.Throws<DatFormatException>(() => Subject.Add(ToStream("<datafile><header><name>Empty</name></header></datafile>"), "empty.dat"));

            _dats.Should().BeEmpty();
        }

        [Test]
        public void should_replace_dat_with_same_name_and_keep_hand_picked_platform()
        {
            var first = Subject.Add(ToStream(XmlDat(SnesName)), "old.dat").Single();

            // Chosen by hand to differ from what the name would give.
            Subject.SetPlatform(first.Id, "gb");

            var second = Subject.Add(ToStream(XmlDat(SnesName.ToUpperInvariant(), "No-Intro", "One", "Two", "Three")), "new.dat").Single();

            second.Id.Should().NotBe(first.Id);
            second.PlatformId.Should().Be("gb");
            _dats.Should().ContainSingle().Which.Id.Should().Be(second.Id);
            _roms.Should().HaveCount(3).And.OnlyContain(r => r.DatFileId == second.Id);
        }

        [Test]
        public void should_add_every_dat_in_a_zip_pack()
        {
            var zip = Zip(("No-Intro/" + SnesName + ".dat", XmlDat(SnesName)),
                          ("No-Intro/Nintendo - Game Boy.xml", XmlDat("Nintendo - Game Boy")),
                          ("readme.txt", "not a dat"),
                          ("No-Intro/", string.Empty));

            var added = Subject.Add(new MemoryStream(zip), "pack.zip");

            added.Select(d => d.PlatformId).Should().BeEquivalentTo(new[] { "snes", "gb" });
            added.Should().Contain(d => d.FileName == "pack.zip/No-Intro/Nintendo - Game Boy.xml");
            _events.Single().PlatformIds.Should().BeEquivalentTo(new[] { "snes", "gb" });
        }

        [Test]
        public void should_skip_unreadable_dats_in_a_zip_pack()
        {
            var zip = Zip(("good.dat", XmlDat(SnesName)), ("bad.dat", "this is not a dat"));

            var added = Subject.Add(new MemoryStream(zip), "pack.zip");

            added.Should().ContainSingle(d => d.PlatformId == "snes");
            ExceptionVerification.ExpectedWarns(1);
        }

        [Test]
        public void should_reject_a_zip_without_dats()
        {
            var zip = Zip(("readme.txt", "hello"));

            Assert.Throws<DatFormatException>(() => Subject.Add(new MemoryStream(zip), "pack.zip"));
        }

        [Test]
        public void should_reject_a_zip_with_only_unreadable_dats()
        {
            var zip = Zip(("bad.dat", "this is not a dat"));

            Assert.Throws<DatFormatException>(() => Subject.Add(new MemoryStream(zip), "pack.zip"));
            ExceptionVerification.ExpectedWarns(1);
        }

        [Test]
        public void should_reject_a_zip_with_too_many_dats()
        {
            var entries = Enumerable.Range(0, 1001).Select(i => ($"{i}.dat", "x")).ToArray();

            var ex = Assert.Throws<DatFormatException>(() => Subject.Add(new MemoryStream(Zip(entries)), "huge.zip"));

            ex.Message.Should().Contain("more than 1000");
            _dats.Should().BeEmpty();
        }

        [Test]
        public void should_reject_a_dat_larger_than_the_limit()
        {
            var ex = Assert.Throws<DatFormatException>(() => Subject.Add(new EndlessDatStream(), "endless.dat"));

            ex.Message.Should().Contain("larger than");
            _dats.Should().BeEmpty();
        }

        [Test]
        public void should_set_and_clear_platform()
        {
            var dat = Subject.Add(ToStream(XmlDat(SnesName)), "snes.dat").Single();
            _events.Clear();

            Subject.SetPlatform(dat.Id, "gba").PlatformId.Should().Be("gba");
            _events.Last().PlatformIds.Should().BeEquivalentTo(new[] { "snes", "gba" });

            Subject.SetPlatform(dat.Id, " ").PlatformId.Should().BeNull();
            _events.Last().PlatformIds.Should().Equal("gba");

            Mocker.GetMock<IDatFileRepository>().Verify(s => s.SetFields(It.IsAny<DatFile>(), It.IsAny<System.Linq.Expressions.Expression<Func<DatFile, object>>[]>()), Times.Exactly(2));
        }

        [Test]
        public void should_reject_unknown_platform()
        {
            var dat = Subject.Add(ToStream(XmlDat(SnesName)), "snes.dat").Single();

            Assert.Throws<ArgumentException>(() => Subject.SetPlatform(dat.Id, "not-a-platform"));

            dat.PlatformId.Should().Be("snes");
        }

        [Test]
        public void should_delete_dat_and_its_roms()
        {
            var snes = Subject.Add(ToStream(XmlDat(SnesName)), "snes.dat").Single();
            var gb = Subject.Add(ToStream(XmlDat("Nintendo - Game Boy")), "gb.dat").Single();
            _events.Clear();

            Subject.Delete(snes.Id);

            _dats.Should().ContainSingle().Which.Id.Should().Be(gb.Id);
            _roms.Should().OnlyContain(r => r.DatFileId == gb.Id);
            _events.Single().PlatformIds.Should().Equal("snes");
        }

        [Test]
        public void should_do_nothing_when_no_dat_folder_is_set()
        {
            GivenDatFolder(string.Empty);

            Subject.Execute(new RefreshDatFolderCommand());

            _dats.Should().BeEmpty();
            _events.Should().BeEmpty();
        }

        [Test]
        public void should_throw_when_dat_folder_is_missing()
        {
            GivenDatFolder(Path.Combine(TempFolder, "missing"));

            Assert.Throws<DirectoryNotFoundException>(() => Subject.Execute(new RefreshDatFolderCommand()));
        }

        [Test]
        public void should_read_dats_from_folder()
        {
            GivenDatFolder(_folder);
            var snesPath = WriteDat("snes.dat", XmlDat(SnesName));
            WriteDat("sub/gb.XML", XmlDat("Nintendo - Game Boy"));
            File.WriteAllBytes(Path.Combine(_folder, "pack.zip"), Zip(("psx.dat", XmlDat("Sony - PlayStation - Datfile (1)"))));
            WriteDat("notes.txt", XmlDat("Sega - Dreamcast"));

            Subject.Execute(new RefreshDatFolderCommand());

            _dats.Select(d => d.PlatformId).Should().BeEquivalentTo(new[] { "snes", "gb", "psx" });

            var snes = _dats.Single(d => d.PlatformId == "snes");
            snes.SourcePath.Should().Be(snesPath);
            snes.SourceModified.Should().Be(File.GetLastWriteTimeUtc(snesPath));
            _dats.Single(d => d.PlatformId == "psx").FileName.Should().Be("pack.zip/psx.dat");

            _events.Single().PlatformIds.Should().BeEquivalentTo(new[] { "snes", "gb", "psx" });
        }

        [Test]
        public void should_not_read_unchanged_files_again()
        {
            GivenDatFolder(_folder);
            WriteDat("snes.dat", XmlDat(SnesName));

            Subject.Execute(new RefreshDatFolderCommand());
            var first = _dats.Single();
            _events.Clear();

            Subject.Execute(new RefreshDatFolderCommand());

            _dats.Should().ContainSingle().Which.Id.Should().Be(first.Id);
            _events.Should().BeEmpty();
        }

        [Test]
        public void should_replace_dat_when_file_changes()
        {
            GivenDatFolder(_folder);
            var path = WriteDat("snes.dat", XmlDat(SnesName));

            Subject.Execute(new RefreshDatFolderCommand());
            var first = _dats.Single();

            WriteDat("snes.dat", XmlDat(SnesName, "No-Intro", "One", "Two"), new DateTime(2024, 6, 1, 0, 0, 0, DateTimeKind.Utc));
            Subject.Execute(new RefreshDatFolderCommand());

            var second = _dats.Single();
            second.Id.Should().NotBe(first.Id);
            second.SourcePath.Should().Be(path);
            _roms.Should().HaveCount(2).And.OnlyContain(r => r.DatFileId == second.Id);
        }

        [Test]
        public void should_remove_dats_from_a_pack_that_no_longer_holds_them()
        {
            GivenDatFolder(_folder);
            var pack = Path.Combine(_folder, "pack.zip");
            File.WriteAllBytes(pack, Zip(("snes.dat", XmlDat(SnesName)), ("gb.dat", XmlDat("Nintendo - Game Boy"))));
            File.SetLastWriteTimeUtc(pack, new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc));

            Subject.Execute(new RefreshDatFolderCommand());
            _dats.Should().HaveCount(2);

            File.WriteAllBytes(pack, Zip(("snes.dat", XmlDat(SnesName))));
            File.SetLastWriteTimeUtc(pack, new DateTime(2024, 2, 1, 0, 0, 0, DateTimeKind.Utc));
            _events.Clear();

            Subject.Execute(new RefreshDatFolderCommand());

            _dats.Should().ContainSingle().Which.PlatformId.Should().Be("snes");
            _roms.Should().OnlyContain(r => r.DatFileId == _dats[0].Id);
            _events.Single().PlatformIds.Should().BeEquivalentTo(new[] { "snes", "gb" });
        }

        [Test]
        public void should_remove_dats_whose_file_was_deleted_and_keep_uploaded_ones()
        {
            GivenDatFolder(_folder);
            var path = WriteDat("snes.dat", XmlDat(SnesName));
            Subject.Add(ToStream(XmlDat("Nintendo - Game Boy")), "uploaded.dat");

            Subject.Execute(new RefreshDatFolderCommand());
            _dats.Should().HaveCount(2);

            File.Delete(path);
            _events.Clear();

            Subject.Execute(new RefreshDatFolderCommand());

            _dats.Should().ContainSingle().Which.PlatformId.Should().Be("gb");
            _events.Single().PlatformIds.Should().Equal("snes");
        }

        [Test]
        public void should_skip_unreadable_files_in_folder()
        {
            GivenDatFolder(_folder);
            WriteDat("bad.dat", "this is not a dat");
            WriteDat("snes.dat", XmlDat(SnesName));

            Subject.Execute(new RefreshDatFolderCommand());

            _dats.Should().ContainSingle().Which.PlatformId.Should().Be("snes");
            ExceptionVerification.ExpectedWarns(1);
        }

        // An XML DAT that never ends; it should be cut off at the size limit rather than read forever.
        private sealed class EndlessDatStream : Stream
        {
            private static readonly byte[] Start = Encoding.ASCII.GetBytes("<datafile>");
            private static readonly byte[] Repeat = Encoding.ASCII.GetBytes("<game name=\"g\"></game>");
            private long _position;

            public override bool CanRead => true;
            public override bool CanSeek => false;
            public override bool CanWrite => false;
            public override long Length => throw new NotSupportedException();
            public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

            public override int Read(byte[] buffer, int offset, int count)
            {
                for (var i = 0; i < count; i++, _position++)
                {
                    buffer[offset + i] = _position < Start.Length
                        ? Start[_position]
                        : Repeat[(_position - Start.Length) % Repeat.Length];
                }

                return count;
            }

            public override void Flush()
            {
            }

            public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
            public override void SetLength(long value) => throw new NotSupportedException();
            public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        }
    }
}
