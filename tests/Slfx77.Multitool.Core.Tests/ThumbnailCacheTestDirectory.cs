using System.Globalization;
using System.Text;
using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Owns isolated cache fixtures below the test output directory.</summary>
internal sealed class ThumbnailCacheTestDirectory : IDisposable
{
    /// <summary>Creates an independently named directory, never using application cache or source paths.</summary>
    public ThumbnailCacheTestDirectory()
    {
        Root = Path.Combine(AppContext.BaseDirectory, "TestOutput", "thumbnail-cache-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Root);
    }

    /// <summary>The exact test-owned directory.</summary>
    public string Root { get; }

    /// <summary>Removes only this fixture's verified descendant of the test output directory.</summary>
    public void Dispose()
    {
        var expectedParent = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "TestOutput")) +
                             Path.DirectorySeparatorChar;
        if (!Path.GetFullPath(Root).StartsWith(expectedParent, StringComparison.Ordinal) ||
            !Path.GetFileName(Root).StartsWith("thumbnail-cache-", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("The cache fixture escaped its test output directory.");
        }

        Directory.Delete(Root, true);
    }

    /// <summary>Creates an identity from invariant test bytes.</summary>
    public static ThumbnailCacheKey Key(string text)
    {
        return new ThumbnailCacheKey(Encoding.UTF8.GetBytes(text));
    }

    /// <summary>Creates a small owned RGBA buffer with deterministic pixel values.</summary>
    public static DecodedImage Image(byte value, int width = 1, int height = 1)
    {
        var pixels = new byte[width * height * 4];
        pixels.AsSpan().Fill(value);
        return new DecodedImage(width, height, pixels);
    }

    /// <summary>Finds distinct complete identities assigned to the same shard to exercise its quota.</summary>
    public static ThumbnailCacheKey[] SameShardKeys(int count)
    {
        var keys = new List<ThumbnailCacheKey>();
        for (var index = 0; keys.Count < count; index++)
        {
            var key = Key("entry-" + index.ToString(CultureInfo.InvariantCulture));
            if (Convert.ToByte(key.Digest[..2], 16) % 16 == 0)
            {
                keys.Add(key);
            }
        }

        return keys.ToArray();
    }

    /// <summary>Locates an entry without opening source data.</summary>
    public string Entry(ThumbnailCacheKey key)
    {
        return Directory.EnumerateFiles(Root, key.Digest + ".thumb",
            SearchOption.AllDirectories).Single();
    }

    /// <summary>Sums logical cache-owned file lengths after all test operations have finished.</summary>
    public long TotalBytes()
    {
        return Directory.EnumerateFiles(Root, "*", SearchOption.AllDirectories)
            .Sum(path => new FileInfo(path).Length);
    }
}
