using System;
using System.IO;
using NLog;
using NzbDrone.Common.Disk;
using SkiaSharp;

namespace NzbDrone.Core.MediaCover
{
    public interface IImageResizer
    {
        void Resize(string source, string destination, int height);
    }

    // Makes smaller copies of cover art for the library grid. SkiaSharp (MIT) replaced ImageSharp, whose security
    // fixes need a commercial licence key to build.
    public class ImageResizer : IImageResizer
    {
        // Far above any cover or fanart; stops an image that claims huge dimensions from being decoded.
        private const int MaxDimension = 10000;
        private const long MaxPixels = 40_000_000;
        private const int JpegQuality = 92;

        private static readonly object NativeLock = new();
        private static bool? _nativeAvailable;

        private readonly IDiskProvider _diskProvider;
        private readonly Logger _logger;

        public ImageResizer(IDiskProvider diskProvider, Logger logger)
        {
            _diskProvider = diskProvider;
            _logger = logger;
        }

        public void Resize(string source, string destination, int height)
        {
            if (height <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(height), height, "Height must be positive");
            }

            if (!NativeLibraryAvailable())
            {
                return;
            }

            try
            {
                using var input = File.OpenRead(source);
                using var codec = SKCodec.Create(input) ?? throw new InvalidDataException($"{source} is not an image SkiaSharp can read");

                var info = codec.Info;

                if (info.Width <= 0 || info.Height <= 0 || info.Width > MaxDimension || info.Height > MaxDimension || (long)info.Width * info.Height > MaxPixels)
                {
                    throw new InvalidDataException($"{source} is {info.Width}x{info.Height}, larger than covers are allowed to be");
                }

                using var bitmap = SKBitmap.Decode(codec) ?? throw new InvalidDataException($"{source} could not be decoded");

                var width = Math.Max(1, (int)Math.Round(bitmap.Width * (double)height / bitmap.Height));

                using var resized = bitmap.Resize(new SKImageInfo(width, height, bitmap.ColorType, bitmap.AlphaType), new SKSamplingOptions(SKCubicResampler.Mitchell)) ??
                                    throw new InvalidDataException($"{source} could not be resized");
                using var image = SKImage.FromBitmap(resized);

                var format = Path.GetExtension(destination).ToLowerInvariant() switch
                {
                    ".png" => SKEncodedImageFormat.Png,
                    ".webp" => SKEncodedImageFormat.Webp,
                    _ => SKEncodedImageFormat.Jpeg
                };

                using var data = image.Encode(format, JpegQuality) ?? throw new InvalidDataException($"{destination} could not be encoded");
                using var output = File.Create(destination);

                data.SaveTo(output);
            }
            catch
            {
                if (_diskProvider.FileExists(destination))
                {
                    _diskProvider.DeleteFile(destination);
                }

                throw;
            }
        }

        // SkiaSharp has no native build for some platforms (FreeBSD); full-size images are used there.
        private bool NativeLibraryAvailable()
        {
            lock (NativeLock)
            {
                if (_nativeAvailable.HasValue)
                {
                    return _nativeAvailable.Value;
                }

                try
                {
                    using var probe = new SKBitmap(1, 1);
                    _nativeAvailable = true;
                }
                catch (Exception ex) when (ex is DllNotFoundException or TypeInitializationException or BadImageFormatException)
                {
                    _logger.Warn(ex, "Image resizing isn't available on this platform; full-size cover art will be used");
                    _nativeAvailable = false;
                }

                return _nativeAvailable.Value;
            }
        }
    }
}
