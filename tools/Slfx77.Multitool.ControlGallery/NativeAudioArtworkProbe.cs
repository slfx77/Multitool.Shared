using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.Media.Playback;
using Slfx77.Multitool.WinUI.Playback;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Checks real Windows artwork, optional-image failures and retained input ownership without playback.</summary>
internal sealed class NativeAudioArtworkProbe
{
    private readonly string _reportPath;
    private readonly string _fixtures;
    private readonly Action<string, bool, JsonObject?> _check;
    private readonly NativeMediaProbeDecoderProvider _provider = new();

    /// <summary>Retains the existing probe's evidence callback and small owned fixture directory.</summary>
    /// <param name="reportPath">Fresh receipt path whose parent receives the bounded artwork image and cache.</param>
    /// <param name="fixtures">Directory containing artwork.mp3, no-art.mp3 and malformed-art.mp3.</param>
    /// <param name="check">The existing assertion recorder, which throws on failure.</param>
    internal NativeAudioArtworkProbe(string reportPath, string fixtures, Action<string, bool, JsonObject?> check)
    { _reportPath = reportPath; _fixtures = fixtures; _check = check; }

    /// <summary>Checks direct native pixels, persistent reuse, metadata preservation and cancellation retirement.</summary>
    /// <param name="cancellationToken">The probe deadline and window lifetime.</param>
    /// <returns>Completion only after all native operations and transferred input owners have retired.</returns>
    internal async Task RunAsync(CancellationToken cancellationToken)
    {
        var artworkPath = Path.Combine(_fixtures, "artwork.mp3");
        var initialHash = await HashAsync(artworkPath, cancellationToken);
        var image = await NativeFileAudioArtwork.ReadAsync(artworkPath, 64, cancellationToken);
        CheckArtwork("native", image, 64);
        CheckReleased(artworkPath, "native-artwork-releases-input");
        await PngExporter.SavePngAsync(image!, Path.ChangeExtension(_reportPath, ".png"), false, cancellationToken);

        var small = await NativeFileAudioArtwork.ReadAsync(artworkPath, 17, cancellationToken);
        CheckArtwork("small-cell", small, 17);
        CheckReleased(artworkPath, "small-cell-releases-input");
        var noArtPath = Path.Combine(_fixtures, "no-art.mp3");
        var noArt = await NativeFileAudioArtwork.ReadAsync(noArtPath, 64, cancellationToken);
        _check("generic-icon-not-artwork", noArt is null, null);
        CheckReleased(noArtPath, "absent-artwork-releases-input");

        var cachePath = Path.Combine(Path.GetDirectoryName(_reportPath)!, Path.GetFileNameWithoutExtension(_reportPath) + "-cache");
        _check("fresh-cache-directory", !Directory.Exists(cachePath), null);
        var cache = new ApplicationThumbnailCache("native-audio-artwork-probe", cachePath);
        var cold = await ReadOwnedAsync("artwork.mp3", cache, cancellationToken);
        CheckArtwork("windows-first", cold.Poster, 64);
        _check("valid-artwork-no-diagnostic", cold.PosterFailure is null, null);
        var disk = cache.TryOpen(cancellationToken);
        _check("shared-cache-budget", disk?.MaximumBytes == 512L * 1024 * 1024,
            new JsonObject { ["maximumBytes"] = disk?.MaximumBytes, ["storageError"] = cache.LastError });
        var files = Directory.GetFiles(cachePath, "*.thumb", SearchOption.AllDirectories);
        _check("artwork-persisted-once", files.Length == 1, new JsonObject { ["entries"] = files.Length });
        var warm = await ReadOwnedAsync("artwork.mp3", new("native-audio-artwork-probe", cachePath), cancellationToken);
        _check("cache-repeat-same-pixels", warm.Poster is { } repeated && cold.Poster is { } original &&
            original.Width == repeated.Width && original.Height == repeated.Height &&
            original.Pixels.Span.SequenceEqual(repeated.Pixels.Span), null);
        _check("cache-repeat-single-entry", Directory.GetFiles(cachePath, "*.thumb", SearchOption.AllDirectories).Length == 1, null);

        var missing = await ReadOwnedAsync("no-art.mp3", cache, cancellationToken);
        _check("no-art-retains-metadata", missing.Poster is null && missing.PosterFailure is null, null);
        var malformed = await ReadOwnedAsync("malformed-art.mp3", cache, cancellationToken);
        _check("malformed-art-does-not-publish-icon", malformed.Poster is null,
            new JsonObject { ["optionalArtworkFailure"] = malformed.PosterFailure?.GetType().FullName });
        await CheckCancellationAsync(artworkPath, cache);
        _check("no-decoded-provider-invoked", _provider.Calls == 0, new JsonObject { ["calls"] = _provider.Calls });
        _check("fixture-unchanged", initialHash == await HashAsync(artworkPath, cancellationToken),
            new JsonObject { ["sha256"] = initialHash });
    }

    /// <summary>Runs the production Windows-first route with an actual transferred retained source handle.</summary>
    /// <param name="file">A fixed synthetic MP3 filename.</param><param name="cache">Existing application thumbnail storage.</param>
    /// <param name="cancellationToken">Cancels metadata, artwork and cache work.</param>
    /// <returns>Independent pixels and metadata after exactly one underlying owner disposal.</returns>
    private async Task<MediaThumbnailResult> ReadOwnedAsync(string file, ApplicationThumbnailCache cache,
        CancellationToken cancellationToken)
    {
        var path = Path.Combine(_fixtures, file);
        var owner = new NativeMediaProbeInputOwner(path);
        var input = new MediaDecoderInput(path, file, new AssetReference("audio-artwork-probe", file, "embedded-art"));
        var result = await WindowsFirstMediaThumbnail.ReadAsync(input, new MediaInputOwner(owner),
            new DecodedMediaProviderChain([_provider]), 64, cache, cancellationToken);
        _check(file + "-tracks-and-duration", result.Metadata.AudioTrackCount == 1 && result.Metadata.VideoTrackCount == 0 &&
            result.Metadata.Duration is { } duration && Math.Abs(duration.TotalSeconds - 1) < 0.15,
            new JsonObject { ["audioTracks"] = result.Metadata.AudioTrackCount, ["videoTracks"] = result.Metadata.VideoTrackCount,
                ["durationSeconds"] = result.Metadata.Duration?.TotalSeconds });
        _check(file + "-owner-retired", owner.Disposals == 1, null);
        CheckReleased(path, file + "-exclusive-after-return");
        await owner.DisposeAsync();
        _check(file + "-retirement-idempotent", owner.Disposals == 1, null);
        return result;
    }

    /// <summary>Requires the original canceled token and input retirement for direct and owning APIs.</summary>
    /// <param name="path">The valid artwork fixture.</param><param name="cache">Existing cache whose ownership is unchanged.</param>
    /// <returns>Completion after both canceled operations and their source handles have retired.</returns>
    private async Task CheckCancellationAsync(string path, ApplicationThumbnailCache cache)
    {
        using var canceled = new CancellationTokenSource();
        await canceled.CancelAsync();
        await ExpectCancellationAsync("native-artwork-canceled",
            () => NativeFileAudioArtwork.ReadAsync(path, 64, canceled.Token), canceled.Token);
        CheckReleased(path, "native-cancellation-releases-input");
        var owner = new NativeMediaProbeInputOwner(path);
        await ExpectCancellationAsync("owning-artwork-canceled", () => WindowsFirstMediaThumbnail.ReadAsync(
            new(path, "artwork.mp3"), new MediaInputOwner(owner), new([_provider]), 64, cache, canceled.Token), canceled.Token);
        _check("canceled-owner-retired", owner.Disposals == 1, null);
        CheckReleased(path, "owning-cancellation-releases-input");
    }

    /// <summary>Checks independently authored green artwork, its two-to-one aspect and the requested output ceiling.</summary>
    /// <param name="label">Receipt prefix.</param><param name="image">Actual native pixels.</param>
    /// <param name="ceiling">The requested edge ceiling.</param>
    private void CheckArtwork(string label, DecodedImage? image, int ceiling)
    {
        _check(label + "-artwork-exists", image is not null, null);
        _check(label + "-bounded-artwork", image!.Width > 0 && image.Width <= ceiling && image.Height > 0 &&
            image.Height <= ceiling && image.Pixels.Length == image.Width * image.Height * 4 &&
            Math.Abs(image.Width / (double)image.Height - 2) < 0.15,
            new JsonObject { ["width"] = image.Width, ["height"] = image.Height, ["bytes"] = image.Pixels.Length });
        var center = image.Pixels.Span.Slice((image.Height / 2 * image.Width + image.Width / 2) * 4, 4);
        _check(label + "-authored-green", center[0] < 40 && center[1] > 200 && center[2] < 40 && center[3] == 255,
            new JsonObject { ["red"] = center[0], ["green"] = center[1], ["blue"] = center[2], ["alpha"] = center[3],
                ["pixelsSha256"] = Convert.ToHexStringLower(SHA256.HashData(image.Pixels.Span)) });
    }

    /// <summary>Checks that a canceled request throws instead of publishing artwork or swallowing cancellation.</summary>
    /// <param name="label">Receipt identifier.</param><param name="operation">Canceled operation to await.</param>
    /// <param name="cancellationToken">Exact original token expected in the exception.</param>
    /// <returns>Completion after observing cancellation.</returns>
    private async Task ExpectCancellationAsync(string label, Func<Task> operation, CancellationToken cancellationToken)
    {
        try { await operation(); }
        catch (OperationCanceledException error) { _check(label, error.CancellationToken == cancellationToken, null); return; }
        _check(label, false, null);
    }

    /// <summary>Requires all application and Windows source guards to be closed immediately after return.</summary>
    /// <param name="path">Borrowed synthetic fixture.</param><param name="label">Receipt identifier.</param>
    private void CheckReleased(string path, string label)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        _check(label, stream.Length > 0, null);
    }

    /// <summary>Hashes the small unchanged source through a borrowed stream, retaining no encoded payload.</summary>
    /// <param name="path">The fixture path.</param><param name="cancellationToken">Cancels file hashing.</param>
    /// <returns>Lowercase SHA-256 source identity.</returns>
    private static async Task<string> HashAsync(string path, CancellationToken cancellationToken)
    {
        await using var input = File.OpenRead(path);
        return Convert.ToHexStringLower(await SHA256.HashDataAsync(input, cancellationToken));
    }
}
