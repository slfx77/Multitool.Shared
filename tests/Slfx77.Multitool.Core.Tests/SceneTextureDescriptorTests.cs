using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks exact texture metadata, aggregate mip declarations and bounded ownership without invoking a decoder.</summary>
public sealed class SceneTextureDescriptorTests
{
    private static readonly int[] ExpectedMipIndices = [0, 3, 5, 7];

    /// <summary>
    ///     Unknown declarations do not acquire a 2D layout, RGB interpretation, opacity, missing mip or linear color
    ///     space.
    /// </summary>
    [Fact]
    public void UnknownFieldsRemainExplicitWithoutInferredTextureProperties()
    {
        var descriptor = new SceneTextureDescriptor();
        Assert.Null(descriptor.Width);
        Assert.Null(descriptor.Height);
        Assert.Null(descriptor.Depth);
        Assert.Null(descriptor.ArrayLayers);
        Assert.Null(descriptor.IsCube);
        Assert.Empty(descriptor.MipLevels);
        Assert.Null(descriptor.PixelFormatNamespace);
        Assert.Null(descriptor.PixelFormatCode);
        Assert.Null(descriptor.BitsPerPixel);
        Assert.Null(descriptor.Compression);
        Assert.Null(descriptor.Layout);
        Assert.Equal(SceneTextureChannels.Unknown, descriptor.Channels);
        Assert.Equal(SceneColorSpace.Unknown, descriptor.ColorSpace);
        Assert.Equal(SceneValueProvenance.Unknown, descriptor.ColorSpaceProvenance);
        Assert.Null(descriptor.ColorSpaceEvidence);
        Assert.Equal(SceneAlphaMeaning.Unknown, descriptor.AlphaMeaning);
        var mip = new SceneTextureMip(7, SceneTextureMipPresence.Unknown);
        Assert.Equal(7, mip.Level);
        Assert.Null(mip.Width);
        Assert.Null(mip.Height);
        Assert.Null(mip.Depth);
        Assert.NotEqual(SceneTextureMipPresence.Missing, mip.Presence);
        Assert.False(new SceneTextureDescriptor(isCube: false).IsCube);
    }

    /// <summary>
    ///     Exact format strings, fractional bits per pixel, provenance and nonstandard layout metadata survive without
    ///     conversion.
    /// </summary>
    [Fact]
    public void SourceDeclarationsPreserveValuesAndDoNotInferRenderingBehavior()
    {
        var bits = 1.0 / 3;
        var descriptor = new SceneTextureDescriptor(71, 53, 3, 2, true,
            pixelFormatNamespace: " Xenos ", pixelFormatCode: "0x71", bitsPerPixel: bits,
            channels: SceneTextureChannels.Rg, compression: " BC5 ",
            colorSpace: SceneColorSpace.Linear, colorSpaceProvenance: SceneValueProvenance.Assumed,
            colorSpaceEvidence: " shader sample declaration ", alphaMeaning: SceneAlphaMeaning.Auxiliary,
            layout: " tiled source ");
        Assert.Equal(71, descriptor.Width);
        Assert.Equal(53, descriptor.Height);
        Assert.Equal(3, descriptor.Depth);
        Assert.Equal(2, descriptor.ArrayLayers);
        Assert.True(descriptor.IsCube);
        Assert.Equal(" Xenos ", descriptor.PixelFormatNamespace);
        Assert.Equal("0x71", descriptor.PixelFormatCode);
        Assert.Equal(BitConverter.DoubleToInt64Bits(bits),
            BitConverter.DoubleToInt64Bits(descriptor.BitsPerPixel!.Value));
        Assert.Equal(SceneTextureChannels.Rg, descriptor.Channels);
        Assert.Equal(" BC5 ", descriptor.Compression);
        Assert.Equal(SceneColorSpace.Linear, descriptor.ColorSpace);
        Assert.Equal(SceneValueProvenance.Assumed, descriptor.ColorSpaceProvenance);
        Assert.Equal(" shader sample declaration ", descriptor.ColorSpaceEvidence);
        Assert.Equal(SceneAlphaMeaning.Auxiliary, descriptor.AlphaMeaning);
        Assert.Equal(" tiled source ", descriptor.Layout);
        Assert.Empty(descriptor.MipLevels);
        var indexed = new SceneTextureDescriptor(channels: SceneTextureChannels.Indexed);
        Assert.Equal(SceneAlphaMeaning.Unknown, indexed.AlphaMeaning);
        Assert.Equal(SceneColorSpace.Unknown, indexed.ColorSpace);
    }

    /// <summary>Partial non-halving chains preserve authored, missing and unknown rows without generating intervening levels.</summary>
    [Fact]
    public void MipSnapshotPreservesGapsUnknownAxesAndPresence()
    {
        List<SceneTextureMip> source =
        [
            new(0, SceneTextureMipPresence.Authored, 71, 53, 9),
            new(3, SceneTextureMipPresence.Missing, 61, 29),
            new(5, SceneTextureMipPresence.Unknown),
            new(7, SceneTextureMipPresence.Authored, 47, 29, 3)
        ];
        var descriptor = new SceneTextureDescriptor(71, 53, 9, mipLevels: source);
        var authored = source[0];
        source.Clear();
        Assert.Equal(ExpectedMipIndices, descriptor.MipLevels.Select(row => row.Level).ToArray());
        Assert.Same(authored, descriptor.MipLevels[0]);
        Assert.Equal(SceneTextureMipPresence.Missing, descriptor.MipLevels[1].Presence);
        Assert.Null(descriptor.MipLevels[1].Depth);
        Assert.Equal(SceneTextureMipPresence.Unknown, descriptor.MipLevels[2].Presence);
        Assert.Null(descriptor.MipLevels[2].Width);
        Assert.Equal(47, descriptor.MipLevels[3].Width);
        Assert.Equal(29, descriptor.MipLevels[3].Height);
        Assert.Throws<NotSupportedException>(() => ((IList<SceneTextureMip>)descriptor.MipLevels).Clear());
    }

    /// <summary>Known per-axis bounds survive unknown rows; no row may quietly grow beyond previously declared dimensions.</summary>
    [Fact]
    public void DimensionBoundsRemainEffectiveAcrossUnknownRows()
    {
        Assert.Throws<ArgumentException>(() => new SceneTextureDescriptor(8,
            mipLevels:
            [
                new SceneTextureMip(2, SceneTextureMipPresence.Unknown),
                new SceneTextureMip(4, SceneTextureMipPresence.Authored, 9)
            ]));
        Assert.Throws<ArgumentException>(() => new SceneTextureDescriptor(mipLevels:
        [
            new SceneTextureMip(0, SceneTextureMipPresence.Authored, height: 7),
            new SceneTextureMip(2, SceneTextureMipPresence.Unknown),
            new SceneTextureMip(3, SceneTextureMipPresence.Missing, height: 8)
        ]));
        Assert.Throws<ArgumentException>(() => new SceneTextureDescriptor(depth: 3, mipLevels:
        [
            new SceneTextureMip(1, SceneTextureMipPresence.Authored, depth: 2),
            new SceneTextureMip(2, SceneTextureMipPresence.Unknown),
            new SceneTextureMip(3, SceneTextureMipPresence.Authored, depth: 3)
        ]));
        var descriptor = new SceneTextureDescriptor(mipLevels:
        [
            new SceneTextureMip(2, SceneTextureMipPresence.Unknown),
            new SceneTextureMip(8, SceneTextureMipPresence.Authored, 7, 5, 3)
        ]);
        Assert.Equal(7, descriptor.MipLevels[1].Width);
        Assert.Null(descriptor.Width);
    }

    /// <summary>Level zero cannot contradict known base dimensions, while independently unknown axes remain unknown.</summary>
    /// <param name="axis">The source axis whose level-zero dimension contradicts its declared base dimension.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void LevelZeroMustAgreeWithCorrespondingKnownBaseDimensions(int axis)
    {
        var mip = new SceneTextureMip(0, SceneTextureMipPresence.Authored,
            axis == 0 ? 4 : 8, axis == 1 ? 4 : 8, axis == 2 ? 4 : 8);
        Assert.Throws<ArgumentException>(() => new SceneTextureDescriptor(8, 8, 8, mipLevels: [mip]));
        var descriptor = new SceneTextureDescriptor(8, mipLevels:
        [
            new SceneTextureMip(0, SceneTextureMipPresence.Authored, height: 5)
        ]);
        Assert.Null(descriptor.Height);
        Assert.Null(descriptor.MipLevels[0].Width);
        Assert.Equal(5, descriptor.MipLevels[0].Height);
    }

    /// <summary>Duplicate or decreasing indices fail instead of merging rows or silently repairing source order.</summary>
    [Fact]
    public void DuplicateOutOfOrderAndNullMipRowsAreRejected()
    {
        Assert.Throws<ArgumentException>(() => new SceneTextureDescriptor(mipLevels:
        [
            new SceneTextureMip(3, SceneTextureMipPresence.Authored),
            new SceneTextureMip(3, SceneTextureMipPresence.Missing)
        ]));
        Assert.Throws<ArgumentException>(() => new SceneTextureDescriptor(mipLevels:
        [
            new SceneTextureMip(3, SceneTextureMipPresence.Authored),
            new SceneTextureMip(0, SceneTextureMipPresence.Authored)
        ]));
        Assert.Throws<ArgumentException>(() => new SceneTextureDescriptor(mipLevels: [null!]));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneTextureMip(-1, SceneTextureMipPresence.Unknown));
    }

    /// <summary>
    ///     Finite mip ownership stops at the first excessive row and disposes the source iterator without reading its
    ///     remainder.
    /// </summary>
    [Fact]
    public void MipBudgetIsInclusiveAndDisposesAnOverlongProducer()
    {
        var yielded = 0;
        var disposed = false;
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneTextureDescriptor(mipLevels:
            CountedMips(SceneTextureDescriptor.MaximumMipLevels + 2, () => yielded++, () => disposed = true)));
        Assert.Equal(SceneTextureDescriptor.MaximumMipLevels + 1, yielded);
        Assert.True(disposed);
        yielded = 0;
        disposed = false;
        var descriptor = new SceneTextureDescriptor(mipLevels:
            CountedMips(SceneTextureDescriptor.MaximumMipLevels, () => yielded++, () => disposed = true));
        Assert.Equal(SceneTextureDescriptor.MaximumMipLevels, descriptor.MipLevels.Count);
        Assert.Equal(SceneTextureDescriptor.MaximumMipLevels, yielded);
        Assert.True(disposed);
    }

    /// <summary>
    ///     Validation failures and producer exceptions both close a lazy producer, and the original producer failure is
    ///     preserved.
    /// </summary>
    [Fact]
    public void InvalidOrInterruptedMipEnumerationDisposesTheProducer()
    {
        var disposed = false;
        Assert.Throws<ArgumentException>(() => new SceneTextureDescriptor(mipLevels:
            InvalidMips(() => disposed = true)));
        Assert.True(disposed);
        disposed = false;
        var failure = new InvalidDataException("source mip table ended prematurely");
        Assert.Same(failure, Assert.Throws<InvalidDataException>(() => new SceneTextureDescriptor(mipLevels:
            InterruptedMips(failure, () => disposed = true))));
        Assert.True(disposed);
    }

    /// <summary>Known dimensions and array counts must be positive in both descriptor and individual mip declarations.</summary>
    /// <param name="dimension">An invalid source dimension or layer count.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void NonpositiveDimensionsAreRejected(int dimension)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneTextureDescriptor(dimension));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneTextureDescriptor(height: dimension));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneTextureDescriptor(depth: dimension));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneTextureDescriptor(arrayLayers: dimension));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SceneTextureMip(0, SceneTextureMipPresence.Unknown, dimension));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SceneTextureMip(0, SceneTextureMipPresence.Unknown, height: dimension));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SceneTextureMip(0, SceneTextureMipPresence.Unknown, depth: dimension));
    }

    /// <summary>Bits per pixel reject nonfinite and nonpositive values without substituting a channel-derived value.</summary>
    /// <param name="bits">The invalid source bits-per-pixel value.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void InvalidBitsPerPixelAreRejected(double bits)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneTextureDescriptor(bitsPerPixel: bits));
    }

    /// <summary>
    ///     Finite extreme bits-per-pixel values and source dimensions remain exact, independent of current decoder
    ///     capabilities.
    /// </summary>
    [Fact]
    public void ExtremePositiveDeclarationsAreRetainedWithoutDecoderRestrictions()
    {
        Assert.Equal(double.Epsilon, new SceneTextureDescriptor(bitsPerPixel: double.Epsilon).BitsPerPixel);
        Assert.Equal(double.MaxValue, new SceneTextureDescriptor(bitsPerPixel: double.MaxValue).BitsPerPixel);
        Assert.Equal(int.MaxValue, new SceneTextureDescriptor(int.MaxValue).Width);
        Assert.Equal(int.MaxValue, new SceneTextureMip(0, SceneTextureMipPresence.Authored, int.MaxValue).Width);
    }

    /// <summary>All enum domains reject undefined values while retaining the explicit unknown member.</summary>
    [Fact]
    public void UndefinedEnumValuesAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SceneTextureDescriptor(channels: (SceneTextureChannels)999));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneTextureDescriptor(colorSpace: (SceneColorSpace)999));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SceneTextureDescriptor(colorSpaceProvenance: (SceneValueProvenance)999));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SceneTextureDescriptor(alphaMeaning: (SceneAlphaMeaning)999));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneTextureMip(0, (SceneTextureMipPresence)999));
    }

    /// <summary>
    ///     Format identities require both fields, and optional machine descriptions reject blank text without trimming
    ///     nonblank values.
    /// </summary>
    [Fact]
    public void UnpairedOrBlankMachineDescriptionsAreRejected()
    {
        Assert.Throws<ArgumentException>(() => new SceneTextureDescriptor(pixelFormatNamespace: "DXGI"));
        Assert.Throws<ArgumentException>(() => new SceneTextureDescriptor(pixelFormatCode: "71"));
        foreach (var blank in new[] { "", " ", "\t\r\n" })
        {
            Assert.Throws<ArgumentException>(() =>
                new SceneTextureDescriptor(pixelFormatNamespace: blank, pixelFormatCode: "71"));
            Assert.Throws<ArgumentException>(() =>
                new SceneTextureDescriptor(pixelFormatNamespace: "DXGI", pixelFormatCode: blank));
            Assert.Throws<ArgumentException>(() => new SceneTextureDescriptor(compression: blank));
            Assert.Throws<ArgumentException>(() => new SceneTextureDescriptor(layout: blank));
        }

        Assert.Equal(" ", new SceneTextureDescriptor(colorSpaceEvidence: " ").ColorSpaceEvidence);
    }

    /// <summary>
    ///     Produces ordered unknown mip declarations and records enumeration and disposal without preallocating the
    ///     sequence.
    /// </summary>
    /// <param name="count">The number of source declarations available.</param>
    /// <param name="onYield">Receives a notification before each row is returned.</param>
    /// <param name="onDispose">Receives a notification when enumeration finishes or is abandoned.</param>
    /// <returns>A lazy source whose lifetime is observable by the caller.</returns>
    private static IEnumerable<SceneTextureMip> CountedMips(int count, Action onYield, Action onDispose)
    {
        try
        {
            for (var level = 0; level < count; level++)
            {
                onYield();
                yield return new SceneTextureMip(level, SceneTextureMipPresence.Unknown);
            }
        }
        finally
        {
            onDispose();
        }
    }

    /// <summary>Returns a valid row followed by an invalid null row so descriptor rejection exercises iterator disposal.</summary>
    /// <param name="onDispose">Receives a notification when the descriptor abandons enumeration.</param>
    /// <returns>A lazy sequence with an invalid second row.</returns>
    private static IEnumerable<SceneTextureMip> InvalidMips(Action onDispose)
    {
        try
        {
            yield return new SceneTextureMip(0, SceneTextureMipPresence.Authored);
            yield return null!;
        }
        finally
        {
            onDispose();
        }
    }

    /// <summary>Throws the supplied producer failure after one row while making iterator cleanup observable.</summary>
    /// <param name="failure">The original reader failure that must reach the caller unchanged.</param>
    /// <param name="onDispose">Receives a notification during cleanup after the failure.</param>
    /// <returns>A lazy sequence that cannot finish successfully.</returns>
    /// <exception cref="InvalidDataException">The caller-provided source failure after the first row.</exception>
    private static IEnumerable<SceneTextureMip> InterruptedMips(InvalidDataException failure, Action onDispose)
    {
        try
        {
            yield return new SceneTextureMip(0, SceneTextureMipPresence.Authored);
            throw failure;
        }
        finally
        {
            onDispose();
        }
    }
}
