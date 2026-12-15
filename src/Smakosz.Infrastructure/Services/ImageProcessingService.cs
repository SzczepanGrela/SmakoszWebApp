using System.Buffers.Binary;
using Blurhash;
using SkiaSharp;
using Smakosz.Application.Common.Interfaces;

namespace Smakosz.Infrastructure.Services;

public class ImageProcessingService : IImageProcessingService
{
    private const int BlurhashSize = 32;
    private static readonly SKSamplingOptions ResizeSampling = new(SKCubicResampler.Mitchell);
    private static readonly SKWebpEncoderOptions WebpOptions = new(SKWebpEncoderCompression.Lossy, 80);

    public Task<(MemoryStream Stream, int Width, int Height)> ResizeToWebpAsync(Stream input, int maxWidth)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxWidth);

        using var stream = new SKManagedStream(input, disposeManagedStream: false);
        using var codec = SKCodec.Create(stream)
            ?? throw new InvalidDataException("Unable to read image.");

        var source = GetOrientedSize(codec);
        var width = Math.Min(source.Width, maxWidth);
        var height = Math.Max(1, (int)((long)source.Height * width / source.Width));
        var animated = codec.FrameCount > 1;
        using var encoded = (animated
            ? EncodeAnimation(codec, width, height)
            : EncodeStillImage(codec, width, height))
            ?? throw new InvalidDataException("Unable to encode WebP image.");

        var data = encoded.ToArray();
        if (animated && codec.RepetitionCount >= 0)
            SetWebpLoopCount(data, (ushort)Math.Min(codec.RepetitionCount + 1L, ushort.MaxValue));

        return Task.FromResult((new MemoryStream(data), width, height));
    }

    public Task<string> GenerateBlurhashAsync(Stream input)
    {
        input.Position = 0;
        using var stream = new SKManagedStream(input, disposeManagedStream: false);
        using var codec = SKCodec.Create(stream)
            ?? throw new InvalidDataException("Unable to read image.");
        using var preview = DecodeFrame(codec, BlurhashSize, BlurhashSize, frameIndex: 0);
        var pixels = new Pixel[BlurhashSize, BlurhashSize];

        for (var y = 0; y < BlurhashSize; y++)
        {
            for (var x = 0; x < BlurhashSize; x++)
            {
                var color = preview.GetPixel(x, y);
                pixels[x, y] = new Pixel(
                    MathUtils.SRgbToLinear(color.Red),
                    MathUtils.SRgbToLinear(color.Green),
                    MathUtils.SRgbToLinear(color.Blue));
            }
        }

        return Task.FromResult(Core.Encode(pixels, 4, 3));
    }

    public Task<(int Width, int Height)?> IdentifyDimensionsAsync(Stream input)
    {
        if (input.CanSeek)
            input.Position = 0;

        using var stream = new SKManagedStream(input, disposeManagedStream: false);
        using var codec = SKCodec.Create(stream);
        (int Width, int Height)? dimensions = codec is null ? null : GetOrientedSize(codec);
        return Task.FromResult(dimensions);
    }

    private static SKData? EncodeStillImage(SKCodec codec, int width, int height)
    {
        using var image = DecodeFrame(codec, width, height, frameIndex: 0);
        using var pixels = image.PeekPixels();
        return SKWebpEncoder.Encode(pixels, WebpOptions);
    }

    private static SKData? EncodeAnimation(SKCodec codec, int width, int height)
    {
        var frameInfo = codec.FrameInfo;
        var bitmaps = new SKBitmap?[frameInfo.Length];
        var frames = new SKWebpEncoderFrame[frameInfo.Length];

        try
        {
            for (var index = 0; index < frameInfo.Length; index++)
            {
                var bitmap = DecodeFrame(codec, width, height, index);
                bitmaps[index] = bitmap;
                frames[index] = new SKWebpEncoderFrame(bitmap, TimeSpan.FromMilliseconds(frameInfo[index].Duration));
            }

            return SKWebpEncoder.EncodeAnimated(frames, WebpOptions);
        }
        finally
        {
            for (var index = 0; index < frames.Length; index++)
            {
                frames[index].Pixmap?.Dispose();
                bitmaps[index]?.Dispose();
            }
        }
    }

    private static void SetWebpLoopCount(Span<byte> webp, ushort loopCount)
    {
        // Skia writes an infinite loop. Preserve finite loops in the encoder's ANIM chunk.
        const int riffHeaderSize = 12;
        const int chunkHeaderSize = 8;
        const int backgroundColorSize = 4;
        for (var offset = riffHeaderSize; offset <= webp.Length - chunkHeaderSize;)
        {
            var chunk = webp[offset..];
            var size = BinaryPrimitives.ReadUInt32LittleEndian(chunk[4..]);
            var paddedSize = size + (size & 1L);
            if (paddedSize > chunk.Length - chunkHeaderSize)
                break;

            if (chunk[..4].SequenceEqual("ANIM"u8) && size >= backgroundColorSize + sizeof(ushort))
            {
                BinaryPrimitives.WriteUInt16LittleEndian(chunk[(chunkHeaderSize + backgroundColorSize)..], loopCount);
                return;
            }

            offset += chunkHeaderSize + (int)paddedSize;
        }
    }

    private static (int Width, int Height) GetOrientedSize(SKCodec codec) =>
        codec.EncodedOrigin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop
            or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom
            ? (codec.Info.Height, codec.Info.Width)
            : (codec.Info.Width, codec.Info.Height);

    private static SKBitmap DecodeFrame(SKCodec codec, int width, int height, int frameIndex)
    {
        var info = codec.Info.WithColorType(SKColorType.Rgba8888).WithAlphaType(SKAlphaType.Premul);
        var bitmap = new SKBitmap(info);

        try
        {
            if (codec.GetPixels(info, bitmap.GetPixels(), new SKCodecOptions(frameIndex)) != SKCodecResult.Success)
                throw new InvalidDataException("Unable to decode image.");

            if (codec.EncodedOrigin == SKEncodedOrigin.TopLeft)
            {
                if (width == info.Width && height == info.Height)
                    return bitmap;

                var resized = bitmap.Resize(info.WithSize(width, height), ResizeSampling)
                    ?? throw new InvalidDataException("Unable to resize image.");
                bitmap.Dispose();
                return resized;
            }

            var oriented = new SKBitmap(info.WithSize(width, height));
            using var canvas = new SKCanvas(oriented);
            canvas.Clear(SKColors.Transparent);
            var (orientedWidth, orientedHeight) = GetOrientedSize(codec);
            canvas.Scale((float)width / orientedWidth, (float)height / orientedHeight);
            canvas.Concat(GetOrientationMatrix(codec.EncodedOrigin, info.Width, info.Height));
            canvas.DrawBitmap(bitmap, new SKRect(0, 0, info.Width, info.Height), ResizeSampling);
            bitmap.Dispose();
            return oriented;
        }
        catch
        {
            bitmap.Dispose();
            throw;
        }
    }

    private static SKMatrix GetOrientationMatrix(SKEncodedOrigin origin, int width, int height) => origin switch
    {
        SKEncodedOrigin.TopRight => new(-1, 0, width, 0, 1, 0, 0, 0, 1),
        SKEncodedOrigin.BottomRight => new(-1, 0, width, 0, -1, height, 0, 0, 1),
        SKEncodedOrigin.BottomLeft => new(1, 0, 0, 0, -1, height, 0, 0, 1),
        SKEncodedOrigin.LeftTop => new(0, 1, 0, 1, 0, 0, 0, 0, 1),
        SKEncodedOrigin.RightTop => new(0, -1, height, 1, 0, 0, 0, 0, 1),
        SKEncodedOrigin.RightBottom => new(0, -1, height, -1, 0, width, 0, 0, 1),
        SKEncodedOrigin.LeftBottom => new(0, 1, 0, -1, 0, width, 0, 0, 1),
        _ => SKMatrix.Identity
    };
}
