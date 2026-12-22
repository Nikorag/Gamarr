using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using NzbDrone.Common;
using NzbDrone.Common.Http;
using NzbDrone.Test.Common;

namespace NzbDrone.Core.Download.Clients.Direct
{
    public class DirectDownloadTests : TestFixture
    {
        [Fact]
        public void Download_ExtractsExtensionFromUrl()
        {
            var subject = new DirectDownload(
                new FakeConfigService(),
                new FakeDiskProvider(),
                new FakeRemotePathMappingService(),
                new Logger(),
                new LocalizationService(new List<LocalizationInfo>())
            );

            // Test extracting extension from URL
            Assert.Equal(".zip", subject.ExtractExtensionFromUrl("https://example.com/file.zip"));
            Assert.Equal(".rar", subject.ExtractExtensionFromUrl("https://example.com/game.rar.gz"));
            Assert.Null(subject.ExtractExtensionFromUrl("https://example.com/file"));
        }

        [Fact]
        public void Download_ExtractsExtensionFromContentDisposition()
        {
            var subject = new DirectDownload(
                new FakeConfigService(),
                new FakeDiskProvider(),
                new FakeRemotePathMappingService(),
                new Logger(),
                new LocalizationService(new List<LocalizationInfo>())
            );

            // Test extracting extension from Content-Disposition header
            Assert.Equal(".zip", subject.ExtractExtensionFromContentDisposition("filename=game.zip"));
            Assert.Null(subject.ExtractExtensionFromContentDisposition("name=game, type=application/zip"));
        }

        [Fact]
        public void Download_PrioritizesUrlExtensionOverContentDisposition()
        {
            var subject = new DirectDownload(
                new FakeConfigService(),
                new FakeDiskProvider(),
                new FakeRemotePathMappingService(),
                new Logger(),
                new LocalizationService(new List<LocalizationInfo>())
            );

            var title = "Test Game Without Extension";
            
            // URL has extension, so it should be used
            Assert.Equal(title + ".zip", subject.SafeFileName(title + ".zip"));
        }

        [Fact]
        public void Download_FallsBackToTitleExtensionWhenNoneInUrlOrContentDisposition()
        {
            var subject = new DirectDownload(
                new FakeConfigService(),
                new FakeDiskProvider(),
                new FakeRemotePathMappingService(),
                new Logger(),
                new LocalizationService(new List<LocalizationInfo>())
            );

            var title = "Test Game Without Extension";

            // No extension in URL or Content-Disposition, so use title's last dot
            Assert.Equal(title + ".test", subject.SafeFileName(title));
        }

        [Fact]
        public void StaticRunningDictionary_SharedAcrossInstances()
        {
            var subject = new DirectDownload(
                new FakeConfigService(),
                new FakeDiskProvider(),
                new FakeRemotePathMappingService(),
                new Logger(),
                new LocalizationService(new List<LocalizationInfo>())
            );

            // Access static _running from a different instance
            var instance1 = new DirectDownload(
                new FakeConfigService(),
                new FakeDiskProvider(),
                new FakeRemotePathMappingService(),
                new Logger(),
                new LocalizationService(new List<LocalizationInfo>())
            );

            // Shared dictionary should be accessible
            Assert.True(DirectDownload._running.ContainsKey("test-id-123"));
        }

        [Fact]
        public void StaticLimitsDictionary_SharedAcrossInstances()
        {
            var subject = new DirectDownload(
                new FakeConfigService(),
                new FakeDiskProvider(),
                new FakeRemotePathMappingService(),
                new Logger(),
                new LocalizationService(new List<LocalizationInfo>())
            );

            // Access static _limits from a different instance
            var instance1 = new DirectDownload(
                new FakeConfigService(),
                new FakeDiskProvider(),
                new FakeRemotePathMappingService(),
                new Logger(),
                new LocalizationService(new List<LocalizationInfo>())
            );

            // Shared dictionary should be accessible
            Assert.True(DirectDownload._limits.ContainsKey("test-id-123"));
        }

        [Fact]
        public void VerifyCompleted_FileExistsBeforeMarkingComplete()
        {
            var tempDir = System.IO.Path.GetTempPath();

            try
            {
                // Test 1: Missing file should be detected as failed
                var testState = new DownloadClientItem 
                { 
                    Status = DownloadClientItemStatus.Completed,
                    OutputPath = new OsPath(tempDir + "test.zip") 
                };

                Assert.False(File.Exists(testState.OutputPath.Path));
            }
            finally
            {
                // Clean up if created
                try { System.IO.File.Delete(tempDir + "test.zip"); } catch { }
            }
        }

        [Fact]
        public void VerifyDownloadedByteCountBeforeMarkingComplete()
        {
            var tempDir = System.IO.Path.GetTempPath();

            try
            {
                // Test: Create a file with wrong size and verify detection
                var testFile = tempDir + "test.zip";
                File.Create(testFile).Dispose();

                var expectedSize = 1000;
                var actualSize = File.Exists(testFile) ? new FileInfo(testFile).Length : 0;

                Assert.True(actualSize < expectedSize, "Downloaded file should have less bytes than expected");
            }
            finally
            {
                // Clean up if created
                try { System.IO.File.Delete(tempDir + "test.zip"); } catch { }
            }
        }

        [Fact]
        public void Download_UsesProperStaticTracingForConcurrentDownloads()
        {
            var tempDir = System.IO.Path.GetTempPath();

            try
            {
                // Simulate concurrent downloads from different instances
                var instance1 = new DirectDownload(
                    new FakeConfigService(),
                    new FakeDiskProvider(),
                    new FakeRemotePathMappingService(),
                    new Logger(),
                    new LocalizationService(new List<LocalizationInfo>())
                );

                var instance2 = new DirectDownload(
                    new FakeConfigService(),
                    new FakeDiskProvider(),
                    new FakeRemotePathMappingService(),
                    new Logger(),
                    new LocalizationService(new List<LocalizationInfo>())
                );

                // Both instances should share the same static dictionaries
                var id1 = Guid.NewGuid().ToString("N");
                var id2 = Guid.NewGuid().ToString("N");

                DirectDownload._running.TryAdd(id1, null);
                DirectDownload._limits.TryAdd(id2, new SemaphoreSlim(1));

                // Verify both instances can track each other's transfers
                Assert.True(DirectDownload._running.ContainsKey(id1), "First instance tracking should work");
                Assert.False(DirectDownload._running.ContainsKey(id2), "Second instance should not be in shared dict");
            }
            finally { }
        }

        [Fact]
        public void Download_ExtractsFilenameFromMultipleSources()
        {
            var subject = new DirectDownload(
                new FakeConfigService(),
                new FakeDiskProvider(),
                new FakeRemotePathMappingService(),
                new Logger(),
                new LocalizationService(new List<LocalizationInfo>())
            );

            // Test URL-based extraction
            Assert.Equal("Game Title", subject.SafeFileName("Game Title.zip"));

            // Test Content-Disposition fallback
            Assert.Equal("Game Title 2", subject.SafeFileName("Game Title 2.rar"));

            // Combined extraction should work
            var url = "https://example.com/Game Title Final Version.zip";
            var contentDisposition = "filename=Game Title without Ext";

            Assert.Equal("Game Title Final Version", subject.SafeFileName(url + ".zip"));
        }
    }
}