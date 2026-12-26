using CountOrSell.Data.Images;
using SkiaSharp;

namespace CountOrSell.Api.Services;

public class AvatarService : IAvatarService
{
    private const int MaxDimension = 200;
    private const int MaxUploadBytes = 5 * 1024 * 1024; // 5 MB
    // Reject source images above this pixel count before decoding. A 5 MB deflate
    // stream can expand to a multi-gigapixel bitmap, so the header is inspected first.
    private const long MaxSourcePixels = 40_000_000; // 40 megapixels
    private readonly IImageStore _imageStore;

    // Permitted MIME types and their required magic bytes (offset 0)
    private static readonly IReadOnlyDictionary<string, byte[]> AllowedMagic = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase)
    {
        ["image/jpeg"] = new byte[] { 0xFF, 0xD8, 0xFF },
        ["image/png"]  = new byte[] { 0x89, 0x50, 0x4E, 0x47 },
        ["image/gif"]  = new byte[] { 0x47, 0x49, 0x46, 0x38 },
        ["image/webp"] = new byte[] { 0x52, 0x49, 0x46, 0x46 }, // RIFF header; the decoder's format is checked below
    };

    // The format the decoder must detect for each permitted MIME type. Magic bytes alone
    // are not enough: a RIFF header is shared by WebP, WAV and AVI.
    private static readonly IReadOnlyDictionary<string, SKEncodedImageFormat> ExpectedFormat = new Dictionary<string, SKEncodedImageFormat>(StringComparer.OrdinalIgnoreCase)
    {
        ["image/jpeg"] = SKEncodedImageFormat.Jpeg,
        ["image/png"]  = SKEncodedImageFormat.Png,
        ["image/gif"]  = SKEncodedImageFormat.Gif,
        ["image/webp"] = SKEncodedImageFormat.Webp,
    };

    public AvatarService(IImageStore imageStore)
    {
        _imageStore = imageStore;
    }

    public async Task<(byte[]? jpeg, string? error)> ProcessAvatarAsync(
        Stream input, string contentType, CancellationToken ct)
    {
        // Strip parameters from content type (e.g. "image/jpeg; charset=...")
        var mime = contentType.Split(';')[0].Trim();

        if (!AllowedMagic.TryGetValue(mime, out var expectedMagic))
            return (null, "Unsupported image format. Allowed formats: JPEG, PNG, GIF, WebP.");

        // Read upload into memory with size cap
        using var ms = new MemoryStream();
        var buffer = new byte[8192];
        int read;
        while ((read = await input.ReadAsync(buffer, ct)) > 0)
        {
            ms.Write(buffer, 0, read);
            if (ms.Length > MaxUploadBytes)
                return (null, "Upload exceeds the 5 MB size limit.");
        }

        var data = ms.ToArray();
        if (data.Length < expectedMagic.Length)
            return (null, "File too small to be a valid image.");

        // Verify magic bytes match declared content type
        for (int i = 0; i < expectedMagic.Length; i++)
        {
            if (data[i] != expectedMagic[i])
                return (null, "File content does not match the declared image format.");
        }

        try
        {
            return EncodeAvatar(data, ExpectedFormat[mime]);
        }
        catch (Exception)
        {
            // Skia reports most failures by returning null, handled inside. Anything that
            // still throws is a malformed upload, not a server fault; the exception text is
            // not returned because it can describe internals.
            return (null, "Could not decode image.");
        }
    }

    // Decode, shrink to fit MaxDimension, flatten onto white and re-encode as JPEG.
    // Re-encoding means the stored file never carries the uploaded bytes (metadata,
    // embedded profiles, trailing payloads) forward.
    private static (byte[]? jpeg, string? error) EncodeAvatar(byte[] data, SKEncodedImageFormat expected)
    {
        const string decodeError = "Could not decode image.";

        using var skData = SKData.CreateCopy(data);
        using var codec = SKCodec.Create(skData);
        if (codec == null)
            return (null, decodeError);

        if (codec.EncodedFormat != expected)
            return (null, "File content does not match the declared image format.");

        // The codec reads dimensions from the header without decoding pixels, so an
        // oversized image is rejected before a small compressed file can expand to a
        // gigapixel bitmap (decode bomb).
        var width = codec.Info.Width;
        var height = codec.Info.Height;
        if (width <= 0 || height <= 0)
            return (null, decodeError);
        if ((long)width * height > MaxSourcePixels)
            return (null, "Image dimensions are too large.");

        // Decode explicitly rather than via SKBitmap.Decode, which also accepts
        // IncompleteInput and would store a truncated upload as a partly blank avatar.
        var decodeInfo = new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var bitmap = new SKBitmap();
        if (!bitmap.TryAllocPixels(decodeInfo))
            return (null, decodeError);
        if (codec.GetPixels(decodeInfo, bitmap.GetPixels()) != SKCodecResult.Success)
            return (null, decodeError);

        // Fit within MaxDimension x MaxDimension, preserving aspect ratio; never upscale.
        var scale = Math.Min(1.0, Math.Min((double)MaxDimension / width, (double)MaxDimension / height));
        var targetWidth = Math.Max(1, (int)Math.Round(width * scale));
        var targetHeight = Math.Max(1, (int)Math.Round(height * scale));

        // JPEG has no alpha channel. Draw onto an opaque white surface so transparent
        // regions become white rather than whatever colour the encoder leaves behind.
        var targetInfo = new SKImageInfo(targetWidth, targetHeight, SKColorType.Rgba8888, SKAlphaType.Opaque);
        using var surface = SKSurface.Create(targetInfo);
        if (surface == null)
            return (null, decodeError);

        using (var source = SKImage.FromBitmap(bitmap))
        {
            surface.Canvas.Clear(SKColors.White);
            // Mipmapped sampling keeps large reductions (e.g. 6000px -> 200px) from aliasing.
            surface.Canvas.DrawImage(
                source,
                new SKRect(0, 0, targetWidth, targetHeight),
                new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        }

        using var snapshot = surface.Snapshot();
        using var encoded = snapshot.Encode(SKEncodedImageFormat.Jpeg, 85);
        if (encoded == null)
            return (null, decodeError);

        return (encoded.ToArray(), null);
    }

    public Task<byte[]?> GetAvatarAsync(Guid userId, CancellationToken ct) =>
        _imageStore.GetImageAsync(AvatarPath(userId), ct);

    public Task SaveAvatarAsync(Guid userId, byte[] jpeg, CancellationToken ct) =>
        _imageStore.SaveImageAsync(AvatarPath(userId), jpeg, ct);

    public Task DeleteAvatarAsync(Guid userId, CancellationToken ct) =>
        _imageStore.DeleteImageAsync(AvatarPath(userId), ct);

    public Task<bool> HasAvatarAsync(Guid userId, CancellationToken ct) =>
        _imageStore.ExistsAsync(AvatarPath(userId), ct);

    private static string AvatarPath(Guid userId) => $"avatars/{userId}.jpg";
}
