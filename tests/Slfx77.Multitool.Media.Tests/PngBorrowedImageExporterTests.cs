// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Metadata;
using SixLabors.ImageSharp.Metadata.Profiles.Exif;
using SixLabors.ImageSharp.Metadata.Profiles.Icc;
using SixLabors.ImageSharp.PixelFormats;
using Slfx77.Multitool.Media.Images;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks complete borrowed images against the prior PNG policy without normalizing pixels or metadata.</summary>
public sealed class PngBorrowedImageExporterTests : IDisposable
{
    private readonly string _directory = Path.Combine(AppContext.BaseDirectory, "TestOutput",
        "png-borrowed-image-" + Guid.NewGuid().ToString("N"));

    /// <summary>Creates one uniquely owned directory for small direct-file PNG checks.</summary>
    public PngBorrowedImageExporterTests()
    {
        Directory.CreateDirectory(_directory);
    }

    /// <summary>Native sixteen-bit samples retain their low bits and source storage under the original PNG metadata policy.</summary>
    [Fact]
    public void StreamRetainsSixteenBitSamplesWithoutOwningImageOrDestination()
    {
        Rgba64[] pixels =
        [
            new(0x1234, 0x5678, 0x9abc, 0xffff), new(0x8001, 0x4001, 0xfffe, 0x8001),
            new(1, 0x0100, 0xff00, 0xffff), new(0xabcd, 0x2345, 0x6789, 0x4567)
        ];
        var original = pixels.ToArray();
        using var image = Image.WrapMemory<Rgba64>(pixels.AsMemory(), 2, 2);
        image.Metadata.GetPngMetadata().BitDepth = PngBitDepth.Bit16;
        image.Metadata.GetPngMetadata().ColorType = PngColorType.RgbWithAlpha;
        var expected = LegacyPng(image);
        using var destination = new MemoryStream();

        PngExporter.WriteImage(image, destination, TestContext.Current.CancellationToken);

        var encoded = destination.ToArray();
        Assert.Equal(expected, encoded);
        Assert.True(encoded.AsSpan(12, 4).SequenceEqual("IHDR"u8));
        Assert.Equal((byte)16, encoded[24]);
        Assert.Equal((byte)6, encoded[25]);
        using var decoded = Image.Load<Rgba64>(encoded);
        Assert.Equal((2, 2), (decoded.Width, decoded.Height));
        Assert.Equal(original[0], decoded[0, 0]);
        Assert.Equal(original[1], decoded[1, 0]);
        Assert.Equal(original[2], decoded[0, 1]);
        Assert.Equal(original[3], decoded[1, 1]);
        Assert.Equal(original, pixels);
        Assert.True(destination.CanWrite);
        image[0, 0] = new Rgba64(2, 3, 4, 5);
        Assert.Equal(new Rgba64(2, 3, 4, 5), pixels[0]);
    }

    /// <summary>Metadata from an actual decoded image survives without replacement by a metadata-free pixel wrapper.</summary>
    [Fact]
    public void DecodedResolutionProfilesAndGammaRetainLegacyPngPolicy()
    {
        using var authored = new Image<Rgba32>(1, 1);
        authored[0, 0] = new Rgba32(11, 31, 71, 255);
        authored.Metadata.HorizontalResolution = 300;
        authored.Metadata.VerticalResolution = 150;
        authored.Metadata.ResolutionUnits = PixelResolutionUnit.PixelsPerInch;
        authored.Metadata.IccProfile = CreateIccProfile();
        authored.Metadata.ExifProfile = new ExifProfile();
        authored.Metadata.ExifProfile.SetValue(ExifTag.ImageDescription, "borrowed source description");
        authored.Metadata.GetPngMetadata().Gamma = 0.45455F;
        var authoredProfile = authored.Metadata.IccProfile.ToByteArray();
        using var image = Image.Load<Rgba32>(LegacyPng(authored));
        AssertResolution(image, 300, 150);
        Assert.NotNull(image.Metadata.IccProfile);
        Assert.Equal(authoredProfile, image.Metadata.IccProfile.ToByteArray());
        Assert.NotNull(image.Metadata.ExifProfile);
        Assert.True(image.Metadata.ExifProfile.TryGetValue(ExifTag.ImageDescription, out var description));
        Assert.NotNull(description);
        Assert.Equal("borrowed source description", description.Value);
        var expected = LegacyPng(image);
        var metadata = image.Metadata;
        var profile = metadata.IccProfile;
        var exif = metadata.ExifProfile;
        var profileBytes = profile.ToByteArray();
        var exifBytes = exif.ToByteArray();
        using var destination = new MemoryStream();

        PngExporter.WriteImage(image, destination, TestContext.Current.CancellationToken);

        Assert.Equal(expected, destination.ToArray());
        Assert.Same(metadata, image.Metadata);
        Assert.Same(profile, image.Metadata.IccProfile);
        Assert.Same(exif, image.Metadata.ExifProfile);
        Assert.Equal(profileBytes, profile.ToByteArray());
        Assert.Equal(exifBytes, exif.ToByteArray());
        using var decoded = Image.Load<Rgba32>(destination.ToArray());
        AssertResolution(decoded, 300, 150);
        Assert.Equal(image.Metadata.ResolutionUnits, decoded.Metadata.ResolutionUnits);
        Assert.Equal(0.45455F, decoded.Metadata.GetPngMetadata().Gamma);
        Assert.NotNull(decoded.Metadata.IccProfile);
        Assert.Equal(profileBytes, decoded.Metadata.IccProfile.ToByteArray());
        Assert.NotNull(decoded.Metadata.ExifProfile);
        Assert.True(decoded.Metadata.ExifProfile.TryGetValue(ExifTag.ImageDescription, out var decodedDescription));
        Assert.NotNull(decodedDescription);
        Assert.Equal("borrowed source description", decodedDescription.Value);
        Assert.Equal(new Rgba32(11, 31, 71, 255), decoded[0, 0]);
    }

    /// <summary>Every decoded animation frame and the existing cross-format timing policy reach the original PNG encoder.</summary>
    [Fact]
    public void CompleteFramesRetainLegacyEncodingAndSourceTiming()
    {
        using var image = Image.Load<Rgba32>(ImageNormalizationFixture.TwoFrameGif());
        image.Metadata.GetGifMetadata().RepeatCount = 3;
        image.Frames[0].Metadata.GetGifMetadata().FrameDelay = 7;
        image.Frames[1].Metadata.GetGifMetadata().FrameDelay = 13;
        var expected = LegacyPng(image);
        using var destination = new MemoryStream();

        PngExporter.WriteImage(image, destination, TestContext.Current.CancellationToken);

        Assert.Equal(expected, destination.ToArray());
        Assert.Equal(2, image.Frames.Count);
        Assert.Equal(3, image.Metadata.GetGifMetadata().RepeatCount);
        Assert.Equal(7, image.Frames[0].Metadata.GetGifMetadata().FrameDelay);
        Assert.Equal(13, image.Frames[1].Metadata.GetGifMetadata().FrameDelay);
        using var decoded = Image.Load<Rgba32>(destination.ToArray());
        Assert.Equal(2, decoded.Frames.Count);
        Assert.Equal(new Rgba32(255, 0, 0, 255), decoded.Frames[0][0, 0]);
        Assert.Equal(new Rgba32(0, 0, 255, 255), decoded.Frames[1][0, 0]);
    }

    /// <summary>The default transparent-color policy is unchanged and cannot alter the caller's hidden RGB samples.</summary>
    [Fact]
    public void TransparentRgbRetainsDefaultPolicyAndBorrowedPixels()
    {
        using var image = new Image<Rgba32>(2, 1);
        var hidden = new Rgba32(19, 41, 73, 0);
        var visible = new Rgba32(13, 29, 61, 128);
        image[0, 0] = hidden;
        image[1, 0] = visible;
        image.Metadata.GetPngMetadata().ColorType = PngColorType.RgbWithAlpha;
        var expected = LegacyPng(image);
        using var baseline = Image.Load<Rgba32>(expected);
        using var destination = new MemoryStream();

        PngExporter.WriteImage(image, destination, TestContext.Current.CancellationToken);

        Assert.Equal(expected, destination.ToArray());
        Assert.Equal(hidden, image[0, 0]);
        Assert.Equal(visible, image[1, 0]);
        using var decoded = Image.Load<Rgba32>(destination.ToArray());
        Assert.Equal(baseline[0, 0], decoded[0, 0]);
        Assert.Equal((byte)0, decoded[0, 0].A);
        Assert.Equal(visible, decoded[1, 0]);
    }

    /// <summary>Direct output follows the old file encoder, closes its handle and never takes ownership of the image.</summary>
    /// <param name="existing">Whether the caller already has an output file to replace directly.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DirectPathMatchesLegacyAndClosesItsFile(bool existing)
    {
        using var image = new Image<Rgba32>(1, 1);
        image[0, 0] = new Rgba32(21, 43, 65, 87);
        var expected = LegacyPng(image);
        var path = Path.Combine(_directory, "result.png");
        if (existing)
        {
            File.WriteAllBytes(path, [91, 92, 93]);
        }

        PngExporter.WriteImage(image, path, TestContext.Current.CancellationToken);

        using var exclusive = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        using var readback = new MemoryStream();
        exclusive.CopyTo(readback);
        Assert.Equal(expected, readback.ToArray());
        Assert.Equal(path, Assert.Single(Directory.GetFiles(_directory)));
        Assert.Equal(new Rgba32(21, 43, 65, 87), image[0, 0]);
    }

    /// <summary>Missing parents and directory destinations preserve the direct encoder's existing failure conventions.</summary>
    /// <param name="directoryDestination">Whether the conflicting destination itself is a directory.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DirectPathRetainsParentAndDirectoryFailurePolicy(bool directoryDestination)
    {
        using var image = new Image<Rgba32>(1, 1);
        var path = directoryDestination ? Path.Combine(_directory, "blocked.png")
            : Path.Combine(_directory, "missing", "result.png");
        if (directoryDestination)
        {
            Directory.CreateDirectory(path);
        }
        var baseline = Record.Exception(() => image.SaveAsPng(path));

        var failure = Record.Exception(() => PngExporter.WriteImage(image, path, TestContext.Current.CancellationToken));

        Assert.NotNull(baseline);
        Assert.NotNull(failure);
        Assert.Equal(baseline.GetType(), failure.GetType());
        Assert.Empty(Directory.GetFiles(_directory, "*", SearchOption.AllDirectories));
        Assert.Equal(directoryDestination, Directory.Exists(path));
        Assert.False(Directory.Exists(Path.Combine(_directory, "missing")));
        Assert.Equal(1, image.Width);
    }

    /// <summary>Pre-cancellation cannot touch a borrowed image, output stream or its existing bytes.</summary>
    [Fact]
    public void PreCanceledStreamRetainsExistingBytesAndCallerOwnership()
    {
        using var image = new Image<Rgba32>(1, 1);
        image[0, 0] = new Rgba32(3, 5, 7, 11);
        using var destination = new MemoryStream();
        destination.Write([91, 92, 93]);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.Cancel();

        var failure = Assert.ThrowsAny<OperationCanceledException>(() =>
            PngExporter.WriteImage(image, destination, cancellation.Token));

        Assert.Equal(cancellation.Token, failure.CancellationToken);
        Assert.Equal(new byte[] { 91, 92, 93 }, destination.ToArray());
        Assert.True(destination.CanWrite);
        Assert.Equal(new Rgba32(3, 5, 7, 11), image[0, 0]);
    }

    /// <summary>Pre-cancellation neither creates a new file nor truncates a prior direct output.</summary>
    /// <param name="existing">Whether the destination already contains caller-owned data.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PreCanceledPathDoesNotOpenDestination(bool existing)
    {
        using var image = new Image<Rgba32>(1, 1);
        var path = Path.Combine(_directory, "retained.png");
        byte[] previous = [41, 42, 43, 44];
        if (existing)
        {
            File.WriteAllBytes(path, previous);
        }
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.Cancel();

        var failure = Assert.ThrowsAny<OperationCanceledException>(() =>
            PngExporter.WriteImage(image, path, cancellation.Token));

        Assert.Equal(cancellation.Token, failure.CancellationToken);
        Assert.Equal(existing, File.Exists(path));
        if (existing)
        {
            Assert.Equal(previous, File.ReadAllBytes(path));
        }
        Assert.Equal(1, image.Width);
    }

    /// <summary>Cancellation raised by an actual PNG write escapes after synchronous encoding without closing either operand.</summary>
    [Fact]
    public void CancellationAfterOutputBeginsRetainsBorrowedOwners()
    {
        using var image = new Image<Rgba32>(1, 1);
        image[0, 0] = new Rgba32(3, 7, 11, 255);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        using var destination = new PngCancelAfterWriteStream(cancellation);

        var failure = Assert.ThrowsAny<OperationCanceledException>(() =>
            PngExporter.WriteImage(image, destination, cancellation.Token));

        Assert.Equal(cancellation.Token, failure.CancellationToken);
        Assert.True(destination.Length > 0);
        Assert.True(destination.CanWrite);
        Assert.Equal(new Rgba32(3, 7, 11, 255), image[0, 0]);
    }

    /// <summary>An actual destination failure retains its identity even if that same write also requests cancellation.</summary>
    /// <param name="cancelDuringFailure">Whether the failing physical write cancels the caller's token.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DestinationFailureRetainsOriginalExceptionAndBorrowedOwners(bool cancelDuringFailure)
    {
        using var image = new Image<Rgba32>(1, 1);
        image[0, 0] = new Rgba32(17, 29, 43, 255);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var original = new IOException("Injected original PNG destination failure.");
        using var destination = new PngBorrowedImageFailureStream(original,
            cancelDuringFailure ? () => cancellation.Cancel() : null);

        var failure = Assert.Throws<IOException>(() => PngExporter.WriteImage(image, destination, cancellation.Token));

        Assert.Same(original, failure);
        Assert.Equal(cancelDuringFailure, cancellation.IsCancellationRequested);
        Assert.True(destination.Length > 0);
        Assert.True(destination.CanWrite);
        Assert.Equal(new Rgba32(17, 29, 43, 255), image[0, 0]);
    }

    /// <summary>Missing arguments reject before a borrowed stream or image can be changed.</summary>
    [Fact]
    public void MissingArgumentsLeaveCallerResourcesUsable()
    {
        using var image = new Image<Rgba32>(1, 1);
        using var destination = new MemoryStream();
        var token = TestContext.Current.CancellationToken;

        Assert.Throws<ArgumentNullException>(() => PngExporter.WriteImage(null!, destination, token));
        Assert.Throws<ArgumentNullException>(() => PngExporter.WriteImage(image, (Stream)null!, token));
        Assert.Throws<ArgumentNullException>(() => PngExporter.WriteImage(null!, "unused.png", token));
        Assert.Throws<ArgumentNullException>(() => PngExporter.WriteImage(image, (string)null!, token));

        Assert.Equal(0, destination.Length);
        Assert.True(destination.CanWrite);
        Assert.Equal(1, image.Width);
    }

    /// <summary>A read-only destination retains the original encoder's rejection without changing its underlying bytes.</summary>
    [Fact]
    public void ReadOnlyDestinationRetainsLegacyFailurePolicy()
    {
        using var image = new Image<Rgba32>(1, 1);
        byte[] bytes = [71, 72, 73, 74];
        var original = bytes.ToArray();
        using var baselineStream = new MemoryStream(original, writable: false);
        using var destination = new MemoryStream(bytes, writable: false);
        var baseline = Record.Exception(() => image.SaveAsPng(baselineStream));

        var failure = Record.Exception(() =>
            PngExporter.WriteImage(image, destination, TestContext.Current.CancellationToken));

        Assert.NotNull(baseline);
        Assert.NotNull(failure);
        Assert.Equal(baseline.GetType(), failure.GetType());
        Assert.Equal(original, bytes);
        Assert.True(destination.CanRead);
        Assert.Equal(1, image.Width);
    }

    /// <summary>Freezes the pre-extraction complete-image PNG policy without invoking Shared's exporter.</summary>
    /// <param name="image">The complete borrowed image whose native pixels, metadata and frames reach the old encoder.</param>
    /// <returns>Owned bytes produced by the previous direct default-policy call.</returns>
    private static byte[] LegacyPng(Image image)
    {
        using var destination = new MemoryStream();
        image.SaveAsPng(destination);
        return destination.ToArray();
    }

    /// <summary>Checks physical DPI independently of PNG's conversion to integer pixels per meter.</summary>
    /// <param name="image">The decoded complete image whose original physical resolution must remain available.</param>
    /// <param name="horizontalDpi">The independently authored horizontal pixels per inch.</param>
    /// <param name="verticalDpi">The independently authored vertical pixels per inch.</param>
    private static void AssertResolution(Image image, double horizontalDpi, double verticalDpi)
    {
        var scale = image.Metadata.ResolutionUnits switch
        {
            PixelResolutionUnit.PixelsPerInch => 1,
            PixelResolutionUnit.PixelsPerCentimeter => 2.54,
            PixelResolutionUnit.PixelsPerMeter => 0.0254,
            _ => double.NaN
        };
        Assert.InRange(image.Metadata.HorizontalResolution * scale, horizontalDpi - 0.02, horizontalDpi + 0.02);
        Assert.InRange(image.Metadata.VerticalResolution * scale, verticalDpi - 0.02, verticalDpi + 0.02);
    }

    /// <summary>Builds a small self-contained ICC header to check opaque profile retention without an external fixture.</summary>
    /// <returns>An owned RGB display profile carrying the ICC signature and zero tag entries.</returns>
    private static IccProfile CreateIccProfile()
    {
        var bytes = new byte[132];
        BinaryPrimitives.WriteUInt32BigEndian(bytes, (uint)bytes.Length);
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(8), 0x02100000);
        "mntr"u8.CopyTo(bytes.AsSpan(12));
        "RGB "u8.CopyTo(bytes.AsSpan(16));
        "XYZ "u8.CopyTo(bytes.AsSpan(20));
        BinaryPrimitives.WriteUInt16BigEndian(bytes.AsSpan(24), 2026);
        BinaryPrimitives.WriteUInt16BigEndian(bytes.AsSpan(26), 1);
        BinaryPrimitives.WriteUInt16BigEndian(bytes.AsSpan(28), 1);
        "acsp"u8.CopyTo(bytes.AsSpan(36));
        "MSFT"u8.CopyTo(bytes.AsSpan(40));
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(68), 0x0000f6d6);
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(72), 0x00010000);
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(76), 0x0000d32d);
        return new IccProfile(bytes);
    }

    /// <summary>Removes only this fixture's verified unique direct child of the test-output directory.</summary>
    public void Dispose()
    {
        var resolved = Path.GetFullPath(_directory);
        var parent = Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "TestOutput")));
        if (!string.Equals(Path.GetDirectoryName(resolved), parent, StringComparison.OrdinalIgnoreCase) ||
            !Path.GetFileName(resolved).StartsWith("png-borrowed-image-", StringComparison.Ordinal))
        {
#pragma warning disable S3877 // A test fixture must reject cleanup outside its uniquely owned output directory.
            throw new InvalidOperationException("The borrowed-image fixture escaped its test-output directory.");
#pragma warning restore S3877
        }
        if (Directory.Exists(resolved))
        {
            Directory.Delete(resolved, recursive: true);
        }
        GC.SuppressFinalize(this);
    }
}
