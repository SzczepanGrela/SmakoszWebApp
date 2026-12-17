using System.Buffers.Binary;
using Blurhash;
using SkiaSharp;
using Smakosz.Infrastructure.Services;

namespace Smakosz.UnitTests.Infrastructure.Services;

public class ImageProcessingServiceTests
{
    private readonly ImageProcessingService _service = new();

    [Theory]
    [InlineData(SKEncodedImageFormat.Jpeg, 96, 48, 48, 48, 24)]
    [InlineData(SKEncodedImageFormat.Png, 24, 48, 64, 24, 48)]
    [InlineData(SKEncodedImageFormat.Webp, 200, 1, 25, 25, 1)]
    public async Task ResizeToWebpAsync_EncodesSupportedFormatsWithExpectedDimensions(
        SKEncodedImageFormat format, int width, int height, int maxWidth, int expectedWidth, int expectedHeight)
    {
        using var source = EncodeImage(format, width, height, SKColors.Orange);

        var (output, actualWidth, actualHeight) = await _service.ResizeToWebpAsync(source, maxWidth);
        using (output)
        {
            Assert.True(source.CanRead);
            Assert.Equal(0, output.Position);
            Assert.Equal((expectedWidth, expectedHeight), (actualWidth, actualHeight));

            using var stream = new SKManagedStream(output, disposeManagedStream: false);
            using var codec = SKCodec.Create(stream);
            Assert.NotNull(codec);
            Assert.Equal(SKEncodedImageFormat.Webp, codec.EncodedFormat);
            Assert.Equal((expectedWidth, expectedHeight), (codec.Info.Width, codec.Info.Height));
        }
    }

    [Fact]
    public async Task ResizeToWebpAsync_PreservesPngTransparency()
    {
        using var source = EncodeImage(SKEncodedImageFormat.Png, 32, 16, new SKColor(80, 120, 160, 96));
        var (output, _, _) = await _service.ResizeToWebpAsync(source, 16);
        using (output)
        using (var decoded = SKBitmap.Decode(output))
        {
            Assert.NotNull(decoded);
            Assert.Equal(96, decoded.GetPixel(8, 4).Alpha);
        }
    }

    [Fact]
    public async Task ResizeToWebpAsync_PreservesWebpAnimationFramesAndTiming()
    {
        using var firstFrame = new SKBitmap(32, 16);
        using var secondFrame = new SKBitmap(32, 16);
        firstFrame.Erase(SKColors.Red);
        secondFrame.Erase(SKColors.Blue);
        using var firstPixels = firstFrame.PeekPixels();
        using var secondPixels = secondFrame.PeekPixels();
        SKWebpEncoderFrame[] frames =
        [
            new(firstPixels, TimeSpan.FromMilliseconds(100)),
            new(secondPixels, TimeSpan.FromMilliseconds(200))
        ];
        using var sourceData = SKWebpEncoder.EncodeAnimated(frames, SKWebpEncoderOptions.Default);
        Assert.NotNull(sourceData);
        var sourceBytes = sourceData.ToArray();
        var animationChunk = sourceBytes.AsSpan().IndexOf("ANIM"u8);
        Assert.True(animationChunk >= 0);
        BinaryPrimitives.WriteUInt16LittleEndian(sourceBytes.AsSpan(animationChunk + 12), 3);
        using var source = new MemoryStream(sourceBytes);

        var (output, width, height) = await _service.ResizeToWebpAsync(source, 16);
        using (output)
        using (var stream = new SKManagedStream(output, disposeManagedStream: false))
        using (var codec = SKCodec.Create(stream))
        {
            Assert.NotNull(codec);
            Assert.Equal((16, 8), (width, height));
            Assert.Equal(2, codec.FrameCount);
            Assert.Equal(2, codec.RepetitionCount);
            Assert.Equal([100, 200], codec.FrameInfo.Select(frame => frame.Duration));

            using var secondImage = new SKBitmap(codec.Info);
            var result = codec.GetPixels(codec.Info, secondImage.GetPixels(), new SKCodecOptions(1));
            Assert.Equal(SKCodecResult.Success, result);
            Assert.True(secondImage.GetPixel(8, 4).Blue > 200);
        }
    }

    [Fact]
    public async Task GenerateBlurhashAsync_EncodesLinearRgbWithTheSameComponentCounts()
    {
        using var source = EncodeImage(SKEncodedImageFormat.Png, 64, 32, new SKColor(128, 64, 32));
        source.Position = 5;

        var hash = await _service.GenerateBlurhashAsync(source);

        Assert.Equal(28, hash.Length);
        Assert.Equal('L', hash[0]);
        Assert.True(source.CanRead);

        var decoded = new Pixel[32, 32];
        Core.Decode(hash, decoded);
        Assert.Equal(128, MathUtils.LinearTosRgb(decoded[16, 16].Red));
        Assert.Equal(64, MathUtils.LinearTosRgb(decoded[16, 16].Green));
        Assert.Equal(32, MathUtils.LinearTosRgb(decoded[16, 16].Blue));
    }

    [Fact]
    public async Task ResizeToWebpAsync_RendersPhonePhotoUsingExifOrientation()
    {
        using var phonePhoto = new SKBitmap(32, 16);
        phonePhoto.Erase(SKColors.Red);
        using (var canvas = new SKCanvas(phonePhoto))
        using (var paint = new SKPaint { Color = SKColors.Blue })
            canvas.DrawRect(16, 0, 16, 16, paint);

        using var encoded = phonePhoto.Encode(SKEncodedImageFormat.Jpeg, 100);
        Assert.NotNull(encoded);
        var bytes = encoded.ToArray();

        // JPEG APP1 EXIF, little-endian TIFF, one Orientation=6 entry (90° clockwise).
        byte[] exif = [
            0xff, 0xe1, 0x00, 0x22, (byte)'E', (byte)'x', (byte)'i', (byte)'f', 0x00, 0x00,
            0x49, 0x49, 0x2a, 0x00, 0x08, 0x00, 0x00, 0x00,
            0x01, 0x00, 0x12, 0x01, 0x03, 0x00, 0x01, 0x00, 0x00, 0x00,
            0x06, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00
        ];
        using var source = new MemoryStream([..bytes.AsSpan(0, 2), ..exif, ..bytes.AsSpan(2)]);

        Assert.Equal((16, 32), await _service.IdentifyDimensionsAsync(source));
        source.Position = 0;
        var (output, width, height) = await _service.ResizeToWebpAsync(source, 8);
        using (output)
        using (var decoded = SKBitmap.Decode(output))
        {
            Assert.NotNull(decoded);
            Assert.Equal((8, 16), (width, height));
            Assert.True(decoded.GetPixel(4, 3).Red > 200);
            Assert.True(decoded.GetPixel(4, 12).Blue > 200);
        }
    }

    [Fact]
    public async Task IdentifyDimensionsAsync_RewindsAndLeavesSourceOpen()
    {
        using var source = EncodeImage(SKEncodedImageFormat.Png, 96, 48, SKColors.Blue);
        source.Position = 7;

        Assert.Equal((96, 48), await _service.IdentifyDimensionsAsync(source));
        Assert.True(source.CanRead);
    }

    [Fact]
    public async Task UnreadableInput_CannotBeIdentifiedOrConverted()
    {
        using var source = new MemoryStream([1, 2, 3, 4]);

        Assert.Null(await _service.IdentifyDimensionsAsync(source));
        source.Position = 0;
        await Assert.ThrowsAsync<InvalidDataException>(() => _service.ResizeToWebpAsync(source, 32));
        Assert.True(source.CanRead);
    }

    private static MemoryStream EncodeImage(SKEncodedImageFormat format, int width, int height, SKColor color)
    {
        using var image = new SKBitmap(width, height);
        image.Erase(color);
        using var encoded = image.Encode(format, 100);
        Assert.NotNull(encoded);
        return new MemoryStream(encoded.ToArray());
    }
}
