using System.Buffers.Binary;
using System.Text;
using CountOrSell.Api.Services;
using CountOrSell.Data.Images;
using Moq;
using SkiaSharp;
using Xunit;

namespace CountOrSell.Tests.Unit.Services;

// Avatar uploads are untrusted user input decoded by a native library. These cover the
// accepted formats, the output contract (JPEG, at most 200px on each side), and every
// rejection path: declared type, magic bytes, decoder-detected format, size cap,
// decode-bomb dimensions and undecodable content.
public class AvatarServiceTests
{
    private readonly AvatarService _service = new(new Mock<IImageStore>().Object);

    private Task<(byte[]? jpeg, string? error)> Process(byte[] data, string contentType) =>
        _service.ProcessAvatarAsync(new MemoryStream(data), contentType, CancellationToken.None);

    private static byte[] Encode(int width, int height, SKEncodedImageFormat format, SKColor colour)
    {
        using var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        bitmap.Erase(colour);
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(format, 90);
        return data.ToArray();
    }

    private static SKBitmap DecodeJpeg(byte[] jpeg)
    {
        using var codec = SKCodec.Create(SKData.CreateCopy(jpeg));
        Assert.NotNull(codec);
        Assert.Equal(SKEncodedImageFormat.Jpeg, codec.EncodedFormat);
        return SKBitmap.Decode(codec);
    }

    // A 1x1 GIF89a (Skia cannot encode GIF).
    private static readonly byte[] TinyGif = Convert.FromBase64String(
        "R0lGODlhAQABAIAAAP///wAAACH5BAEAAAAALAAAAAABAAEAAAICRAEAOw==");

    // A PNG whose header claims the given dimensions, with a valid IHDR CRC but no
    // pixel data. Lets the decode-bomb check be tested without allocating the bitmap.
    private static byte[] PngHeaderOnly(int width, int height)
    {
        var ihdr = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(0), width);
        BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(4), height);
        ihdr[8] = 8;  // bit depth
        ihdr[9] = 6;  // colour type RGBA
        using var ms = new MemoryStream();
        ms.Write(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });
        WriteChunk(ms, "IHDR", ihdr);
        WriteChunk(ms, "IDAT", Array.Empty<byte>());
        WriteChunk(ms, "IEND", Array.Empty<byte>());
        return ms.ToArray();
    }

    private static void WriteChunk(Stream s, string type, byte[] body)
    {
        var len = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(len, body.Length);
        s.Write(len);
        var typeAndBody = Encoding.ASCII.GetBytes(type).Concat(body).ToArray();
        s.Write(typeAndBody);
        var crc = new byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(crc, Crc32(typeAndBody));
        s.Write(crc);
    }

    private static uint Crc32(byte[] bytes)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var b in bytes)
        {
            crc ^= b;
            for (var k = 0; k < 8; k++)
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
        }
        return ~crc;
    }

    [Theory]
    [InlineData(SKEncodedImageFormat.Png, "image/png")]
    [InlineData(SKEncodedImageFormat.Jpeg, "image/jpeg")]
    [InlineData(SKEncodedImageFormat.Webp, "image/webp")]
    public async Task Accepts_Supported_Formats_And_Returns_Jpeg(SKEncodedImageFormat format, string mime)
    {
        var (jpeg, error) = await Process(Encode(50, 40, format, SKColors.Red), mime);

        Assert.Null(error);
        using var result = DecodeJpeg(jpeg!);
        Assert.Equal(50, result.Width);   // small images are not upscaled or resized
        Assert.Equal(40, result.Height);
    }

    [Fact]
    public async Task Accepts_Gif()
    {
        var (jpeg, error) = await Process(TinyGif, "image/gif");

        Assert.Null(error);
        using var result = DecodeJpeg(jpeg!);
        Assert.Equal(1, result.Width);
    }

    [Fact]
    public async Task Accepts_Content_Type_Parameters()
    {
        var (jpeg, error) = await Process(Encode(10, 10, SKEncodedImageFormat.Png, SKColors.Red), "image/png; charset=binary");

        Assert.Null(error);
        Assert.NotNull(jpeg);
    }

    [Theory]
    [InlineData(800, 400, 200, 100)]
    [InlineData(300, 900, 67, 200)]
    [InlineData(1000, 1000, 200, 200)]
    public async Task Shrinks_Large_Images_To_Fit_Preserving_Aspect(int w, int h, int expectedW, int expectedH)
    {
        var (jpeg, error) = await Process(Encode(w, h, SKEncodedImageFormat.Png, SKColors.Blue), "image/png");

        Assert.Null(error);
        using var result = DecodeJpeg(jpeg!);
        Assert.Equal(expectedW, result.Width);
        Assert.Equal(expectedH, result.Height);
    }

    [Fact]
    public async Task Flattens_Transparency_Onto_White()
    {
        var (jpeg, error) = await Process(Encode(20, 20, SKEncodedImageFormat.Png, SKColors.Transparent), "image/png");

        Assert.Null(error);
        using var result = DecodeJpeg(jpeg!);
        var pixel = result.GetPixel(10, 10);
        Assert.True(pixel.Red > 245 && pixel.Green > 245 && pixel.Blue > 245, $"expected white, got {pixel}");
    }

    [Theory]
    [InlineData("image/tiff")]
    [InlineData("image/svg+xml")]
    [InlineData("application/octet-stream")]
    [InlineData("")]
    public async Task Rejects_Unsupported_Content_Types(string mime)
    {
        var (jpeg, error) = await Process(Encode(10, 10, SKEncodedImageFormat.Png, SKColors.Red), mime);

        Assert.Null(jpeg);
        Assert.StartsWith("Unsupported image format", error);
    }

    [Fact]
    public async Task Rejects_Content_That_Does_Not_Match_The_Declared_Type()
    {
        var (jpeg, error) = await Process(Encode(10, 10, SKEncodedImageFormat.Png, SKColors.Red), "image/jpeg");

        Assert.Null(jpeg);
        Assert.Equal("File content does not match the declared image format.", error);
    }

    [Fact]
    public async Task Rejects_A_Tiff_Declared_As_Another_Type()
    {
        // TIFF ("II*\0") is never handed to the decoder: the magic check stops it.
        var tiff = new byte[] { 0x49, 0x49, 0x2A, 0x00, 0x08, 0x00, 0x00, 0x00, 0x00, 0x00 };

        var (jpeg, error) = await Process(tiff, "image/png");

        Assert.Null(jpeg);
        Assert.Equal("File content does not match the declared image format.", error);
    }

    [Fact]
    public async Task Rejects_A_Non_WebP_Riff_File_Declared_As_WebP()
    {
        // A WAV header passes the RIFF magic check; the decoder-detected format must not.
        var wav = Encoding.ASCII.GetBytes("RIFF\x24\0\0\0WAVEfmt \x10\0\0\0\x01\0\x01\0\x44\xAC\0\0\x88\x58\x01\0\x02\0\x10\0data\0\0\0\0");

        var (jpeg, error) = await Process(wav, "image/webp");

        Assert.Null(jpeg);
        Assert.NotNull(error);
    }

    [Fact]
    public async Task Rejects_Uploads_Over_The_Size_Limit()
    {
        var data = new byte[5 * 1024 * 1024 + 1];
        new byte[] { 0x89, 0x50, 0x4E, 0x47 }.CopyTo(data, 0);

        var (jpeg, error) = await Process(data, "image/png");

        Assert.Null(jpeg);
        Assert.Equal("Upload exceeds the 5 MB size limit.", error);
    }

    [Fact]
    public async Task Rejects_Files_Shorter_Than_The_Magic_Bytes()
    {
        var (jpeg, error) = await Process(new byte[] { 0x89, 0x50 }, "image/png");

        Assert.Null(jpeg);
        Assert.Equal("File too small to be a valid image.", error);
    }

    [Fact]
    public async Task Rejects_Decode_Bomb_Dimensions_Before_Decoding()
    {
        // 50,000 x 50,000 = 2.5 gigapixels claimed by a file of a few dozen bytes.
        var (jpeg, error) = await Process(PngHeaderOnly(50_000, 50_000), "image/png");

        Assert.Null(jpeg);
        Assert.Equal("Image dimensions are too large.", error);
    }

    [Fact]
    public async Task Rejects_Valid_Magic_Followed_By_Garbage()
    {
        var data = new byte[] { 0xFF, 0xD8, 0xFF }.Concat(Enumerable.Repeat((byte)0x41, 200)).ToArray();

        var (jpeg, error) = await Process(data, "image/jpeg");

        Assert.Null(jpeg);
        Assert.Equal("Could not decode image.", error);
    }

    [Fact]
    public async Task Rejects_A_Truncated_Image()
    {
        var full = Encode(300, 300, SKEncodedImageFormat.Png, SKColors.Green);
        var truncated = full.Take(60).ToArray();

        var (jpeg, error) = await Process(truncated, "image/png");

        Assert.Null(jpeg);
        Assert.NotNull(error);
    }
}
