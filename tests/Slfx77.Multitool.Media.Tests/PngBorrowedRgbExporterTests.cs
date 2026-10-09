// SPDX-License-Identifier: 0BSD

using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Slfx77.Multitool.Media.Images;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks borrowed RGB24 pixels and staged file publication against independent colors and PNG headers.</summary>
public sealed class PngBorrowedRgbExporterTests : IDisposable
{
    private readonly string _directory = Path.Combine(AppContext.BaseDirectory, "TestOutput",
        "png-borrowed-rgb-" + Guid.NewGuid().ToString("N"));

    /// <summary>Creates one uniquely owned fixture directory without preparing any output destination.</summary>
    public PngBorrowedRgbExporterTests()
    {
        Directory.CreateDirectory(_directory);
    }

    /// <summary>Opaque colors retain row order and RGB24 encoding while trailing bytes and input ownership remain unchanged.</summary>
    [Fact]
    public async Task SavingPreservesOpaqueRowsAndBorrowedTrailingBytes()
    {
        byte[] pixels = [11, 22, 33, 44, 55, 66, 77, 88, 99, 101, 102, 103, 201, 202, 203];
        var original = pixels.ToArray();
        var path = Path.Combine(_directory, "nested", "colors.png");

        PngExporter.WritePngRgb(path, 2, 2, pixels);

        Assert.Equal(original, pixels);
        var png = await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken);
        Array.Clear(pixels);
        using var decoded = await Image.LoadAsync<Rgba32>(path, TestContext.Current.CancellationToken);
        Assert.Equal((2, 2), (decoded.Width, decoded.Height));
        Assert.Equal(new Rgba32(11, 22, 33, 255), decoded[0, 0]);
        Assert.Equal(new Rgba32(44, 55, 66, 255), decoded[1, 0]);
        Assert.Equal(new Rgba32(77, 88, 99, 255), decoded[0, 1]);
        Assert.Equal(new Rgba32(101, 102, 103, 255), decoded[1, 1]);
        Assert.True(png.AsSpan(12, 4).SequenceEqual("IHDR"u8));
        Assert.Equal((byte)8, png[24]);
        Assert.Equal((byte)2, png[25]); // PNG truecolor RGB has no alpha channel.
        Assert.Equal(path, Assert.Single(Directory.GetFiles(_directory, "*", SearchOption.AllDirectories)));
    }

    /// <summary>Nonpositive dimensions fail before the staged writer can create an output parent.</summary>
    /// <param name="width">The supplied image width.</param>
    /// <param name="height">The supplied image height.</param>
    [Theory]
    [InlineData(0, 1)]
    [InlineData(-1, 1)]
    [InlineData(1, 0)]
    [InlineData(1, -1)]
    public void InvalidDimensionsDoNotCreateOutputParents(int width, int height)
    {
        var parent = Path.Combine(_directory, "uncreated");
        var path = Path.Combine(parent, "invalid.png");
        byte[] pixels = [1, 2, 3];
        var original = pixels.ToArray();

        Assert.ThrowsAny<ArgumentException>(() => PngExporter.WritePngRgb(path, width, height, pixels));

        Assert.Equal(original, pixels);
        Assert.False(Directory.Exists(parent));
    }

    /// <summary>A missing buffer, incomplete final pixel and overflowing extent all reject before filesystem work.</summary>
    [Fact]
    public void InvalidBuffersAndOverflowDoNotCreateOutputParents()
    {
        var parent = Path.Combine(_directory, "uncreated");
        var path = Path.Combine(parent, "invalid.png");
        byte[] pixels = [1, 2, 3, 4, 5];
        var original = pixels.ToArray();

        Assert.Throws<ArgumentNullException>(() => PngExporter.WritePngRgb(path, 1, 1, null!));
        Assert.ThrowsAny<ArgumentException>(() => PngExporter.WritePngRgb(path, 2, 1, pixels));
        Assert.Throws<OverflowException>(() => PngExporter.WritePngRgb(path, int.MaxValue, 2, pixels));

        Assert.Equal(original, pixels);
        Assert.False(Directory.Exists(parent));
    }

    /// <summary>Preflight rejection retains an existing output and leaves no temporary sibling behind.</summary>
    [Fact]
    public async Task RejectedPixelsPreserveExistingOutput()
    {
        var path = Path.Combine(_directory, "existing.png");
        byte[] previous = [91, 92, 93, 94];
        await File.WriteAllBytesAsync(path, previous, TestContext.Current.CancellationToken);
        byte[] pixels = [1, 2];

        Assert.ThrowsAny<ArgumentException>(() => PngExporter.WritePngRgb(path, 1, 1, pixels));

        Assert.Equal(previous, await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken));
        Assert.Equal(path, Assert.Single(Directory.GetFiles(_directory)));
    }

    /// <summary>A completed RGB PNG replaces an earlier file and leaves no staging payload beside it.</summary>
    [Fact]
    public async Task SuccessfulReplacementPublishesOnlyCompletedPng()
    {
        var path = Path.Combine(_directory, "existing.png");
        byte[] previous = [81, 82, 83];
        await File.WriteAllBytesAsync(path, previous, TestContext.Current.CancellationToken);
        byte[] pixels = [21, 43, 65, 201];
        var original = pixels.ToArray();

        PngExporter.WritePngRgb(path, 1, 1, pixels);

        Assert.Equal(original, pixels);
        using var decoded = await Image.LoadAsync<Rgba32>(path, TestContext.Current.CancellationToken);
        Assert.Equal(new Rgba32(21, 43, 65, 255), decoded[0, 0]);
        Assert.Equal(path, Assert.Single(Directory.GetFiles(_directory)));
    }

    /// <summary>A conflicting destination directory rejects publication without changing its contents or earlier output.</summary>
    [Fact]
    public async Task PublicationFailurePreservesDestinationAndRemovesTemporary()
    {
        var completedPath = Path.Combine(_directory, "completed.png");
        PngExporter.WritePngRgb(completedPath, 1, 1, [7, 8, 9]);
        var completed = await File.ReadAllBytesAsync(completedPath, TestContext.Current.CancellationToken);
        var blockedPath = Path.Combine(_directory, "blocked.png");
        Directory.CreateDirectory(blockedPath);
        var sentinelPath = Path.Combine(blockedPath, "sentinel.bin");
        byte[] sentinel = [71, 72, 73, 74];
        await File.WriteAllBytesAsync(sentinelPath, sentinel, TestContext.Current.CancellationToken);
        byte[] pixels = [31, 32, 33];
        var original = pixels.ToArray();

        var failure = Record.Exception(() => PngExporter.WritePngRgb(blockedPath, 1, 1, pixels));

        Assert.NotNull(failure);
        Assert.True(failure is IOException or UnauthorizedAccessException,
            "A directory at the destination must reject publication of a PNG file.");
        Assert.Equal(original, pixels);
        Assert.True(Directory.Exists(blockedPath));
        Assert.Equal(sentinel, await File.ReadAllBytesAsync(sentinelPath, TestContext.Current.CancellationToken));
        Assert.Equal(completed, await File.ReadAllBytesAsync(completedPath, TestContext.Current.CancellationToken));
        string[] expectedFiles = [completedPath, sentinelPath];
        Assert.Equal(expectedFiles.Order(StringComparer.Ordinal),
            Directory.GetFiles(_directory, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal));
    }

    /// <summary>Removes only this fixture's unique direct child of the test-output directory.</summary>
    public void Dispose()
    {
        var resolved = Path.GetFullPath(_directory);
        var parent = Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
            "TestOutput")));
        if (!string.Equals(Path.GetDirectoryName(resolved), parent, StringComparison.OrdinalIgnoreCase) ||
            !Path.GetFileName(resolved).StartsWith("png-borrowed-rgb-", StringComparison.Ordinal))
        {
            // A broken fixture path must fail cleanup rather than authorize recursive deletion elsewhere.
#pragma warning disable S3877 // Test-only disposal ownership guard deliberately reports an invalid cleanup target.
            throw new InvalidOperationException("The RGB fixture escaped its owned test-output directory.");
#pragma warning restore S3877
        }

        if (Directory.Exists(resolved))
        {
            Directory.Delete(resolved, true);
        }

        GC.SuppressFinalize(this);
    }
}
