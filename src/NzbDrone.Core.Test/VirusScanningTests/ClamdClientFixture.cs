using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Core.VirusScanning;

namespace NzbDrone.Core.Test.VirusScanningTests
{
    [TestFixture]
    public class ClamdClientFixture : CoreTest<ClamdClient>
    {
        private FakeClamd _clamd;

        [SetUp]
        public void Setup()
        {
            _clamd = new FakeClamd();
        }

        [TearDown]
        public void TearDown()
        {
            _clamd.Dispose();
        }

        private VirusScanSettings Settings(VirusScanMethod method = VirusScanMethod.Stream)
        {
            return new VirusScanSettings { Host = "127.0.0.1", Port = _clamd.Port, Method = method };
        }

        private string GivenFile(string content, int padding = 0)
        {
            var path = Path.Combine(TempFolder, Guid.NewGuid().ToString("N") + ".bin");
            File.WriteAllText(path, new string('x', padding) + content);

            return path;
        }

        [Test]
        public void should_read_the_engine_and_definitions_version()
        {
            var version = Subject.Version(Settings());

            _clamd.LastCommand.Should().Be("zVERSION");
            version.Version.Should().Be("ClamAV 1.4.1");
            version.DatabaseVersion.Should().Be(27490);
            version.DatabaseDate.Should().Be(new DateTime(2026, 12, 7, 8, 35, 1, DateTimeKind.Utc));
        }

        [Test]
        public void should_stream_a_clean_file_in_chunks()
        {
            var path = GivenFile("hello", 200 * 1024);

            var result = Subject.Scan(Settings(), path);

            result.Verdict.Should().Be(ClamdVerdict.Clean);
            _clamd.LastStreamLength.Should().Be(new FileInfo(path).Length);
        }

        [Test]
        public void should_report_the_signature_of_an_infected_stream()
        {
            var result = Subject.Scan(Settings(), GivenFile(FakeClamd.Marker, 100 * 1024));

            result.Verdict.Should().Be(ClamdVerdict.Infected);
            result.Detail.Should().Be("Gamarr.Test.Marker");
        }

        [Test]
        public void should_report_an_error_when_the_stream_is_over_clamds_limit()
        {
            _clamd.StreamMaxLength = 64 * 1024;

            var result = Subject.Scan(Settings(), GivenFile("big", 20 * 1024 * 1024));

            result.Verdict.Should().Be(ClamdVerdict.Error);
            result.Detail.Should().Be("INSTREAM size limit exceeded.");
        }

        [Test]
        public void should_ask_clamd_to_read_the_path_itself()
        {
            var path = GivenFile(FakeClamd.Marker);

            var result = Subject.Scan(Settings(VirusScanMethod.Path), path);

            _clamd.LastCommand.Should().Be("zSCAN " + path);
            result.Verdict.Should().Be(ClamdVerdict.Infected);
            result.Detail.Should().Be("Gamarr.Test.Marker");
        }

        [Test]
        public void should_report_an_error_when_clamd_cant_read_the_path()
        {
            var result = Subject.Scan(Settings(VirusScanMethod.Path), Path.Combine(TempFolder, "missing.bin"));

            result.Verdict.Should().Be(ClamdVerdict.Error);
            result.Detail.Should().EndWith("lstat() failed: No such file or directory.");
        }

        [Test]
        public void should_throw_when_clamd_is_not_listening()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            var port = ((IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();

            Assert.Throws<ClamdException>(() => Subject.Version(new VirusScanSettings { Host = "127.0.0.1", Port = port }));
        }

        [TestCase("stream: OK", ClamdVerdict.Clean, null)]
        [TestCase("stream: Win.Test.EICAR_HDB-1 FOUND", ClamdVerdict.Infected, "Win.Test.EICAR_HDB-1")]
        [TestCase("/games/Disc: 1.iso: Win.Test.EICAR_HDB-1 FOUND", ClamdVerdict.Infected, "Win.Test.EICAR_HDB-1")]
        [TestCase("/games/a.iso: Can't open file or directory ERROR", ClamdVerdict.Error, "/games/a.iso: Can't open file or directory")]
        public void should_parse_scan_replies(string reply, ClamdVerdict verdict, string detail)
        {
            var result = ClamdClient.ParseScanReply(reply);

            result.Verdict.Should().Be(verdict);
            result.Detail.Should().Be(detail);
        }

        [Test]
        public void should_parse_a_version_without_definitions()
        {
            var version = ClamdClient.ParseVersion("ClamAV 1.4.1");

            version.Version.Should().Be("ClamAV 1.4.1");
            version.DatabaseDate.Should().BeNull();
        }
    }
}
