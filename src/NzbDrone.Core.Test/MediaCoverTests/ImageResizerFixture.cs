using System;
using System.IO;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Common.Disk;
using NzbDrone.Core.Test.Framework;
using SkiaSharp;

namespace NzbDrone.Core.Test.MediaCoverTests
{
    [TestFixture]
    public class ImageResizerFixture : CoreTest<MediaCover.ImageResizer>
    {
        [SetUp]
        public void SetUp()
        {
            Mocker.GetMock<IDiskProvider>()
                  .Setup(v => v.FileExists(It.IsAny<string>()))
                  .Returns<string>(s => File.Exists(s));

            Mocker.GetMock<IDiskProvider>()
                  .Setup(v => v.DeleteFile(It.IsAny<string>()))
                  .Callback<string>(s => File.Delete(s));
        }

        [Test]
        public void should_resize_image()
        {
            var mainFile = Path.Combine(TempFolder, "logo.png");
            var resizedFile = Path.Combine(TempFolder, "logo-170.png");

            File.Copy(GetTestPath("Files/1024.png"), mainFile);

            Subject.Resize(mainFile, resizedFile, 170);

            var fileInfo = new FileInfo(resizedFile);
            fileInfo.Exists.Should().BeTrue();
            fileInfo.Length.Should().BeInRange(1000, 30000);

            using (var codec = SKCodec.Create(resizedFile))
            {
                codec.Info.Height.Should().Be(170);
                codec.Info.Width.Should().Be(170);
            }
        }

        [Test]
        public void should_delete_file_if_failed()
        {
            var mainFile = Path.Combine(TempFolder, "junk.png");
            var resizedFile = Path.Combine(TempFolder, "junk-170.png");

            File.WriteAllText(mainFile, "Just some junk data that should make it throw an Exception.");

            Assert.Throws(Is.InstanceOf<Exception>(), () => Subject.Resize(mainFile, resizedFile, 170));

            File.Exists(resizedFile).Should().BeFalse();
        }

        [Test]
        public void should_keep_aspect_ratio_and_write_jpeg()
        {
            var mainFile = Path.Combine(TempFolder, "wide.png");
            var resizedFile = Path.Combine(TempFolder, "wide-100.jpg");

            using (var bitmap = new SKBitmap(400, 200))
            using (var image = SKImage.FromBitmap(bitmap))
            using (var data = image.Encode(SKEncodedImageFormat.Png, 100))
            using (var stream = File.Create(mainFile))
            {
                data.SaveTo(stream);
            }

            Subject.Resize(mainFile, resizedFile, 100);

            using var codec = SKCodec.Create(resizedFile);
            codec.EncodedFormat.Should().Be(SKEncodedImageFormat.Jpeg);
            codec.Info.Width.Should().Be(200);
            codec.Info.Height.Should().Be(100);
        }

        [Test]
        public void should_refuse_images_claiming_huge_dimensions()
        {
            var mainFile = Path.Combine(TempFolder, "huge.png");
            var resizedFile = Path.Combine(TempFolder, "huge-100.png");

            File.WriteAllBytes(mainFile, HugePngHeader());

            Assert.Throws<InvalidDataException>(() => Subject.Resize(mainFile, resizedFile, 100));
            File.Exists(resizedFile).Should().BeFalse();
        }

        // A PNG signature and IHDR chunk claiming 60000x60000 pixels, with no image data.
        private static byte[] HugePngHeader()
        {
            var ihdr = new byte[] { 0x49, 0x48, 0x44, 0x52, 0, 0, 0xEA, 0x60, 0, 0, 0xEA, 0x60, 8, 6, 0, 0, 0 };
            var crc = Crc(ihdr);

            using var stream = new MemoryStream();
            stream.Write(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });
            stream.Write(new byte[] { 0, 0, 0, 13 });
            stream.Write(ihdr);
            stream.Write(new[] { (byte)(crc >> 24), (byte)(crc >> 16), (byte)(crc >> 8), (byte)crc });

            return stream.ToArray();
        }

        private static uint Crc(byte[] data)
        {
            var crc = 0xFFFFFFFFu;

            foreach (var b in data)
            {
                crc ^= b;

                for (var k = 0; k < 8; k++)
                {
                    crc = (crc & 1) != 0 ? 0xEDB88320u ^ (crc >> 1) : crc >> 1;
                }
            }

            return ~crc;
        }
    }
}
