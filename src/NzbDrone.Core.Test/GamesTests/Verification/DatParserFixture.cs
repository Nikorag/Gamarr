using System;
using System.IO;
using System.Linq;
using System.Text;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Games.Verification;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.GamesTests.Verification
{
    [TestFixture]
    public class DatParserFixture : CoreTest
    {
        private const string Sha1A = "0123456789abcdef0123456789abcdef01234567";
        private const string Md5A = "0123456789abcdef0123456789abcdef";

        private static ParsedDat Parse(string text)
        {
            return DatParser.Parse(new MemoryStream(Encoding.UTF8.GetBytes(text)));
        }

        private static ParsedDat Parse(byte[] bytes)
        {
            return DatParser.Parse(new MemoryStream(bytes));
        }

        private const string LogiqxDat = @"<?xml version=""1.0""?>
<!DOCTYPE datafile PUBLIC ""-//Logiqx//DTD ROM Management Datafile//EN"" ""http://www.logiqx.com/Dats/datafile.dtd"">
<datafile>
  <header>
    <name>Testmaker - Test Console</name>
    <description> Testmaker - Test Console (20240101) </description>
    <version>20240101-000000</version>
    <author>tester</author>
    <homepage>Example</homepage>
    <url>https://example.invalid/</url>
    <clrmamepro forcenodump=""required""/>
    <comment>ignored</comment>
  </header>
  <game name=""Alpha Quest (World)"">
    <description>Alpha Quest (World)</description>
    <rom name=""Alpha Quest (World).bin"" size=""1024"" crc=""ABCDEF01"" md5=""0123456789ABCDEF0123456789ABCDEF"" sha1=""0123456789ABCDEF0123456789ABCDEF01234567"" status=""verified""/>
  </game>
  <game name=""Beta Racer (Europe) (Disc 1)"">
    <rom name=""Beta Racer (Europe) (Disc 1).cue"" size=""100"" crc=""11111111""/>
    <rom name=""Beta Racer (Europe) (Disc 1) (Track 1).bin"" size=""2048"" crc=""22222222"" status=""baddump""/>
  </game>
  <machine name=""Gamma Arcade"">
    <disk name=""gamma"" sha1=""fedcba9876543210fedcba9876543210fedcba98"" status=""nodump""/>
  </machine>
</datafile>";

        [Test]
        public void should_read_logiqx_header()
        {
            var dat = Parse(LogiqxDat);

            dat.Name.Should().Be("Testmaker - Test Console");
            dat.Description.Should().Be("Testmaker - Test Console (20240101)");
            dat.Version.Should().Be("20240101-000000");
            dat.Author.Should().Be("tester");
            dat.Homepage.Should().Be("Example");
            dat.Url.Should().Be("https://example.invalid/");
        }

        [Test]
        public void should_read_logiqx_games_and_roms()
        {
            var dat = Parse(LogiqxDat);

            dat.GameCount.Should().Be(3);
            dat.Roms.Should().HaveCount(4);

            var alpha = dat.Roms.Single(r => r.GameName == "Alpha Quest (World)");
            alpha.Name.Should().Be("Alpha Quest (World).bin");
            alpha.Size.Should().Be(1024);
            alpha.Crc32.Should().Be("abcdef01");
            alpha.Md5.Should().Be(Md5A);
            alpha.Sha1.Should().Be(Sha1A);
            alpha.Status.Should().Be(DatRomStatus.Verified);

            var track = dat.Roms.Single(r => r.Name.EndsWith("(Track 1).bin"));
            track.GameName.Should().Be("Beta Racer (Europe) (Disc 1)");
            track.Status.Should().Be(DatRomStatus.BadDump);
            track.Md5.Should().BeNull();
            track.Sha1.Should().BeNull();

            dat.Roms.Single(r => r.Name.EndsWith(".cue")).Status.Should().Be(DatRomStatus.Good);

            var disk = dat.Roms.Single(r => r.GameName == "Gamma Arcade");
            disk.Name.Should().Be("gamma");
            disk.Sha1.Should().Be("fedcba9876543210fedcba9876543210fedcba98");
            disk.Status.Should().Be(DatRomStatus.NoDump);
            disk.Size.Should().Be(0);
        }

        [Test]
        public void should_treat_malformed_hashes_as_missing()
        {
            var dat = Parse(@"<datafile><game name=""g""><rom name=""r.bin"" size=""abc"" crc=""ABCDEF0"" md5=""zz23456789abcdef0123456789abcdef"" sha1=""0123""/></game></datafile>");

            var rom = dat.Roms.Single();
            rom.Crc32.Should().BeNull();
            rom.Md5.Should().BeNull();
            rom.Sha1.Should().BeNull();
            rom.Size.Should().Be(0);
        }

        [Test]
        public void should_skip_roms_without_a_game_or_a_name()
        {
            var dat = Parse(@"<datafile><rom name=""orphan.bin"" crc=""11111111""/><game name=""g""><rom size=""1"" crc=""11111111""/><rom name="" "" crc=""11111111""/></game></datafile>");

            dat.GameCount.Should().Be(1);
            dat.Roms.Should().BeEmpty();
        }

        [Test]
        public void should_read_xml_with_bom()
        {
            var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(LogiqxDat)).ToArray();

            Parse(bytes).Roms.Should().HaveCount(4);
        }

        [Test]
        public void should_read_xml_without_declaration_after_leading_whitespace()
        {
            var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes("\r\n  <datafile><game name=\"g\"><rom name=\"r.bin\" crc=\"11111111\"/></game></datafile>")).ToArray();

            Parse(bytes).Roms.Should().ContainSingle();
        }

        [Test]
        public void should_read_from_a_stream_that_returns_a_few_bytes_at_a_time()
        {
            var dat = DatParser.Parse(new TrickleStream(Encoding.UTF8.GetBytes(LogiqxDat), 7));

            dat.Name.Should().Be("Testmaker - Test Console");
            dat.Roms.Should().HaveCount(4);
        }

        [Test]
        public void should_reject_xml_without_a_datafile_element()
        {
            Assert.Throws<DatFormatException>(() => Parse("<html><body>Not found</body></html>"));
        }

        [Test]
        public void should_reject_broken_xml()
        {
            Assert.Throws<DatFormatException>(() => Parse("<datafile><game name=\"g\"><rom name=\"r\"></datafile>"));
        }

        [Test]
        public void should_not_resolve_external_entities()
        {
            var secret = Path.Combine(TempFolder, "secret.txt");
            File.WriteAllText(secret, "TOP-SECRET-CONTENT");
            var uri = new Uri(secret).AbsoluteUri;

            var text = $@"<?xml version=""1.0""?>
<!DOCTYPE datafile [
  <!ENTITY xxe SYSTEM ""{uri}"">
]>
<datafile>
  <header><name>&xxe;</name><description>&xxe;</description></header>
  <game name=""&xxe;""><rom name=""&xxe;.bin"" size=""1"" crc=""11111111""/></game>
</datafile>";

            // With the DTD ignored the entity is undeclared, so the reference is refused rather than read.
            var ex = Assert.Throws<DatFormatException>(() => Parse(text));

            ex.Message.Should().NotContain("TOP-SECRET-CONTENT");
        }

        [Test]
        public void should_not_load_external_parameter_entities()
        {
            var secret = Path.Combine(TempFolder, "evil.dtd");
            File.WriteAllText(secret, "<!ENTITY injected \"TOP-SECRET-CONTENT\">");
            var uri = new Uri(secret).AbsoluteUri;

            var text = $@"<?xml version=""1.0""?>
<!DOCTYPE datafile [
  <!ENTITY % ext SYSTEM ""{uri}"">
  %ext;
]>
<datafile>
  <header><name>Safe</name></header>
  <game name=""g""><rom name=""r.bin"" size=""1"" crc=""11111111""/></game>
</datafile>";

            var dat = Parse(text);

            dat.Name.Should().Be("Safe");
            dat.Roms.Should().ContainSingle().Which.Name.Should().Be("r.bin");
        }

        [Test]
        public void should_not_expand_internal_entities()
        {
            var text = @"<?xml version=""1.0""?>
<!DOCTYPE datafile [
  <!ENTITY a ""aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"">
  <!ENTITY b ""&a;&a;&a;&a;&a;&a;&a;&a;&a;&a;&a;&a;&a;&a;&a;&a;&a;&a;&a;&a;"">
  <!ENTITY c ""&b;&b;&b;&b;&b;&b;&b;&b;&b;&b;&b;&b;&b;&b;&b;&b;&b;&b;&b;&b;"">
]>
<datafile><header><name>&c;</name></header><game name=""g""><rom name=""r.bin"" crc=""11111111""/></game></datafile>";

            ParsedDat dat = null;

            try
            {
                dat = Parse(text);
            }
            catch (DatFormatException)
            {
                return;
            }

            (dat.Name ?? string.Empty).Should().NotContain("aaaa");
        }

        [Test]
        public void should_ignore_a_doctype_without_fetching_it()
        {
            var text = @"<?xml version=""1.0""?>
<!DOCTYPE datafile SYSTEM ""http://127.0.0.1:1/never-fetched.dtd"">
<datafile><game name=""g""><rom name=""r.bin"" size=""4"" crc=""11111111""/></game></datafile>";

            Parse(text).Roms.Should().ContainSingle();
        }

        private const string ClrMameProDat = @"clrmamepro (
	name ""Testmaker - Test Console (Parens) (20240101)""
	description ""Testmaker - Test Console""
	version 20240101
	author ""tester (and friends)""
	forcemerging ( mode ""full"" extra ( deeper ""x"" ) )
)

emulator (
	name ""unused""
	nested ( a ( b ( c ""d"" ) ) )
)

game (
	name ""Delta Strike (USA) (Rev 1)""
	description ""Delta Strike (USA) (Rev 1)""
	release ( name ""Delta Strike (USA)"" region USA )
	rom ( name ""Delta Strike (USA) (Rev 1).bin"" size 4096 crc DEADBEEF md5 0123456789ABCDEF0123456789ABCDEF sha1 0123456789abcdef0123456789abcdef01234567 )
	rom ( name ""Delta Strike (USA) (Rev 1) (Track 2).bin"" size 8 crc 00000001 flags baddump extra ( ignored ""value"" ) )
)

game (
	description ""a game with no name is skipped""
	rom ( name ""nameless.bin"" size 1 crc 00000002 )
)

resource (
	name ""bios (Japan)""
	rom ( name ""bios.rom"" size 2 crc 00000003 )
)

machine (
	name ""Epsilon""
	disk ( name ""epsilon"" sha1 fedcba9876543210fedcba9876543210fedcba98 status verified )
)
";

        [Test]
        public void should_read_clrmamepro_header()
        {
            var dat = Parse(ClrMameProDat);

            dat.Name.Should().Be("Testmaker - Test Console (Parens) (20240101)");
            dat.Description.Should().Be("Testmaker - Test Console");
            dat.Version.Should().Be("20240101");
            dat.Author.Should().Be("tester (and friends)");
        }

        [Test]
        public void should_read_clrmamepro_games_with_nested_blocks_and_quoted_parentheses()
        {
            var dat = Parse(ClrMameProDat);

            dat.GameCount.Should().Be(3);
            dat.Roms.Should().HaveCount(4);

            var rom = dat.Roms.Single(r => r.Name == "Delta Strike (USA) (Rev 1).bin");
            rom.GameName.Should().Be("Delta Strike (USA) (Rev 1)");
            rom.Size.Should().Be(4096);
            rom.Crc32.Should().Be("deadbeef");
            rom.Md5.Should().Be(Md5A);
            rom.Sha1.Should().Be(Sha1A);
            rom.Status.Should().Be(DatRomStatus.Good);

            var track = dat.Roms.Single(r => r.Name == "Delta Strike (USA) (Rev 1) (Track 2).bin");
            track.GameName.Should().Be("Delta Strike (USA) (Rev 1)");
            track.Crc32.Should().Be("00000001");
            track.Status.Should().Be(DatRomStatus.BadDump);

            dat.Roms.Single(r => r.Name == "bios.rom").GameName.Should().Be("bios (Japan)");

            var disk = dat.Roms.Single(r => r.Name == "epsilon");
            disk.GameName.Should().Be("Epsilon");
            disk.Status.Should().Be(DatRomStatus.Verified);

            dat.Roms.Should().NotContain(r => r.Name == "nameless.bin");
            dat.Roms.Should().NotContain(r => r.GameName == "unused");
        }

        [Test]
        public void should_read_clrmamepro_from_a_stream_that_returns_a_few_bytes_at_a_time()
        {
            var dat = DatParser.Parse(new TrickleStream(Encoding.UTF8.GetBytes(ClrMameProDat), 3));

            dat.Roms.Should().HaveCount(4);
        }

        [Test]
        public void should_read_clrmamepro_with_bom()
        {
            var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(ClrMameProDat)).ToArray();

            Parse(bytes).Name.Should().Be("Testmaker - Test Console (Parens) (20240101)");
        }

        [Test]
        public void should_reject_text_that_is_not_a_dat()
        {
            Assert.Throws<DatFormatException>(() => Parse("just some words in a text file"));
        }

        [Test]
        public void should_reject_an_empty_file()
        {
            Assert.Throws<DatFormatException>(() => Parse(string.Empty));
        }

        [Test]
        public void should_not_fail_on_an_unterminated_clrmamepro_block()
        {
            var dat = Parse("game ( name \"Zeta\" rom ( name \"zeta.bin\" size 1 crc 00000004 )");

            dat.Roms.Should().ContainSingle(r => r.GameName == "Zeta");
        }

        // Hands out at most a few bytes per read, as a network stream may.
        private sealed class TrickleStream : Stream
        {
            private readonly byte[] _data;
            private readonly int _chunk;
            private int _position;

            public TrickleStream(byte[] data, int chunk)
            {
                _data = data;
                _chunk = chunk;
            }

            public override bool CanRead => true;
            public override bool CanSeek => false;
            public override bool CanWrite => false;
            public override long Length => throw new NotSupportedException();
            public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

            public override int Read(byte[] buffer, int offset, int count)
            {
                var n = Math.Min(Math.Min(count, _chunk), _data.Length - _position);
                Array.Copy(_data, _position, buffer, offset, n);
                _position += n;

                return n;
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
