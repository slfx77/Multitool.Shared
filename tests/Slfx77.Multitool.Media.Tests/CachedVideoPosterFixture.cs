using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Video;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Owns format-neutral loose input and isolated cache storage for shared producer tests.</summary>
internal sealed class CachedVideoPosterFixture : IAsyncDisposable
{
    private readonly string _directory;

    /// <summary>Creates a private source containing four synthetic bytes; cache storage remains lazy.</summary>
    public CachedVideoPosterFixture()
    {
        _directory = Path.Combine(AppContext.BaseDirectory, "TestOutput",
            "cached-video-" + Guid.NewGuid().ToString("N"));
        var sourcePath = Path.Combine(_directory, "source");
        Directory.CreateDirectory(sourcePath);
        Source = new FolderAssetSource(sourcePath);
        Reference = new AssetReference(Source.Id, "example.media");
        InputPath = Path.Combine(sourcePath, "example.media");
        File.WriteAllBytes(InputPath, [11, 22, 33, 44]);
        CachePath = Path.Combine(_directory, "cache");
        Cache = new ApplicationThumbnailCache("SharedPosterTests", CachePath);
    }

    /// <summary>The private caller-owned source.</summary>
    public FolderAssetSource Source { get; }

    /// <summary>The exact synthetic occurrence.</summary>
    public AssetReference Reference { get; }

    /// <summary>The mutable test file path.</summary>
    public string InputPath { get; }

    /// <summary>The lazy cache location.</summary>
    public string CachePath { get; }

    /// <summary>The shared optional storage owner.</summary>
    public ApplicationThumbnailCache Cache { get; }

    /// <summary>A format-neutral policy with no application or game assumptions.</summary>
    public VideoPosterCachePolicy Policy { get; } = new("synthetic-key-v1", "synthetic-decoder-v1", "color=1");

    /// <summary>Retires the source and removes only the verified private fixture descendant.</summary>
    public async ValueTask DisposeAsync()
    {
        await Source.DisposeAsync();
        var parent = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "TestOutput")) +
                     Path.DirectorySeparatorChar;
        if (!Path.GetFullPath(_directory).StartsWith(parent, StringComparison.Ordinal) ||
            !Path.GetFileName(_directory).StartsWith("cached-video-", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("The poster fixture escaped its private directory.");
        }

        Directory.Delete(_directory, true);
    }

    /// <summary>Runs the actual shared pipeline against this private source and supplied borrowing callbacks.</summary>
    /// <param name="validate">Format admission callback.</param>
    /// <param name="decode">Owned-pixel decoder callback.</param>
    /// <param name="token">Request cancellation.</param>
    /// <param name="policy">Optional independent format recipe.</param>
    /// <param name="cache">Optional alternate storage owner.</param>
    /// <returns>The shared pipeline result.</returns>
    public ValueTask<DecodedImage?> ReadAsync(Func<Stream, CancellationToken, ValueTask> validate,
        Func<Stream, int, CancellationToken, ValueTask<DecodedImage?>> decode, CancellationToken token,
        VideoPosterCachePolicy? policy = null, ApplicationThumbnailCache? cache = null)
    {
        return CachedVideoPoster.ReadAsync(Source, Reference, "example.media", 8, policy ?? Policy, cache ?? Cache,
            validate, decode, token);
    }

    /// <summary>Returns deterministic independently owned RGBA pixels.</summary>
    /// <param name="value">The fixture's grayscale channel.</param>
    /// <returns>A one-pixel image.</returns>
    public static DecodedImage Image(byte value)
    {
        return new DecodedImage(1, 1, new byte[] { value, value, value, 255 });
    }

    /// <summary>Creates an optional cache blocked by a fixture-owned regular file.</summary>
    /// <returns>An owner whose storage initialization fails without affecting decoding.</returns>
    public ApplicationThumbnailCache UnavailableCache()
    {
        var path = Path.Combine(_directory, "blocked");
        File.WriteAllBytes(path, [1]);
        return new ApplicationThumbnailCache("SharedPosterTests", path);
    }
}
