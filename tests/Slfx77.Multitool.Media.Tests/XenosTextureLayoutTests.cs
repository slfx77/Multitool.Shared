// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Media.Images;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Literal address controls plus bounds, physical pitch, crop and permutation checks.</summary>
public sealed class XenosTextureLayoutTests
{
    // Literal checkpoints traced through the game upload address lanes, independent of this C# kernel.
    // See XenosTextureLayout.NOTICE.md for the evidence location and the limits of this source-only package.
    /// <summary>Compares a tiled element address with a literal checkpoint independently traced from upload address lanes.</summary>
    /// <param name="x">The source column in elements.</param>
    /// <param name="y">The source row in elements.</param>
    /// <param name="pitch">The supplied physical row pitch in elements, rounded up to 32 by the address calculation.</param>
    /// <param name="bytes">The bytes per element used by the address lanes.</param>
    /// <param name="expected">The independently recorded tiled element index.</param>
    [Theory]
    [InlineData(0, 0, 32, 8, 0)]
    [InlineData(1, 0, 32, 8, 1)]
    [InlineData(2, 0, 32, 8, 4)]
    [InlineData(0, 1, 32, 8, 2)]
    [InlineData(0, 2, 32, 8, 64)]
    [InlineData(0, 8, 32, 8, 528)]
    [InlineData(0, 16, 32, 8, 256)]
    [InlineData(32, 0, 64, 8, 1024)]
    [InlineData(0, 32, 32, 8, 1024)]
    [InlineData(0, 32, 33, 8, 2048)]
    [InlineData(0, 32, 64, 8, 2048)]
    [InlineData(31, 31, 32, 8, 1007)]
    [InlineData(0, 1, 32, 1, 16)]
    [InlineData(0, 1, 32, 2, 8)]
    [InlineData(0, 1, 32, 4, 4)]
    [InlineData(0, 1, 32, 16, 1)]
    public void AddressMatchesLiteralLaneCheckpoints(int x, int y, int pitch, int bytes, int expected)
    {
        Assert.Equal(expected, XenosTextureLayout.TiledElementIndex(x, y, pitch, bytes));
    }

    /// <summary>Checks that every coordinate of a padded 64-by-64 surface maps in range exactly once with no omitted element.</summary>
    /// <param name="bytesPerElement">The supported element width exercised by this theory row.</param>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(8)]
    [InlineData(16)]
    public void FullPaddedSurfaceIsABijection(int bytesPerElement)
    {
        var seen = new bool[64 * 64];
        for (var y = 0; y < 64; y++)
        {
            for (var x = 0; x < 64; x++)
            {
                var index = XenosTextureLayout.TiledElementIndex(x, y, 64, bytesPerElement);
                Assert.InRange(index, 0, seen.Length - 1);
                Assert.False(seen[index]);
                seen[index] = true;
            }
        }

        Assert.All(seen, value => Assert.True(value));
    }

    /// <summary>
    ///     Checks a two-by-two crop against four literal physical addresses while preserving sentinel bytes in
    ///     destination row padding.
    /// </summary>
    [Fact]
    public void CroppedWindowKeepsPhysicalAddressingAndDestinationPadding()
    {
        var source = new byte[71 * 8];
        // Coordinates (1,2), (2,2), (1,3), (2,3) are stored elements 65,68,67,70.
        source.AsSpan(65 * 8, 8).Fill(0x10);
        source.AsSpan(68 * 8, 8).Fill(0x21);
        source.AsSpan(67 * 8, 8).Fill(0x32);
        source.AsSpan(70 * 8, 8).Fill(0x43);
        var destination = Enumerable.Repeat((byte)0xCC, 48).ToArray();

        XenosTextureLayout.Untile(source, destination, 2, 2, 32, 8, 24, 1, 2);

        Assert.All(destination[..8], value => Assert.Equal((byte)0x10, value));
        Assert.All(destination[8..16], value => Assert.Equal((byte)0x21, value));
        Assert.All(destination[16..24], value => Assert.Equal((byte)0xCC, value));
        Assert.All(destination[24..32], value => Assert.Equal((byte)0x32, value));
        Assert.All(destination[32..40], value => Assert.Equal((byte)0x43, value));
        Assert.All(destination[40..], value => Assert.Equal((byte)0xCC, value));
    }

    /// <summary>Checks that copying one eight-byte element preserves every byte without origin bias or implicit swapping.</summary>
    [Fact]
    public void SingletonCopyHasNoImplicitBiasOrByteSwap()
    {
        byte[] source = [0x10, 0x21, 0x32, 0x43, 0x54, 0x65, 0x76, 0x87];
        var destination = new byte[8];
        XenosTextureLayout.Untile(source, destination, 1, 1, 1, 8, 8);
        Assert.Equal(source, destination);
    }

    /// <summary>
    ///     Checks that a source missing the final required byte throws InvalidDataException before changing any
    ///     destination sentinel.
    /// </summary>
    [Fact]
    public void ShortSourceFailsBeforeMutatingDestination()
    {
        var destination = Enumerable.Repeat((byte)0xCC, 32).ToArray();
        // The first row exists; the second row needs elements 2 and 3, the latter one byte short.
        Assert.Throws<InvalidDataException>(() =>
            XenosTextureLayout.Untile(new byte[31], destination, 2, 2, 32, 8, 16));
        Assert.All(destination, value => Assert.Equal((byte)0xCC, value));
    }

    /// <summary>
    ///     Checks that overlapping spans and a one-byte-short destination each throw ArgumentException without changing
    ///     shared storage.
    /// </summary>
    [Fact]
    public void OverlapAndShortDestinationFailBeforeMutation()
    {
        var allocation = Enumerable.Repeat((byte)0xCC, 32).ToArray();
        Assert.Throws<ArgumentException>(() =>
            XenosTextureLayout.Untile(allocation.AsSpan(0, 16), allocation.AsSpan(8, 16), 2, 1, 32, 8, 16));
        Assert.Throws<ArgumentException>(() =>
            XenosTextureLayout.Untile(new byte[32], allocation.AsSpan(0, 15), 2, 1, 32, 8, 16));
        Assert.All(allocation, value => Assert.Equal((byte)0xCC, value));
    }

    /// <summary>
    ///     Checks exact argument and overflow exception types for invalid coordinates, pitch, element width, output
    ///     stride and cropped origins.
    /// </summary>
    [Fact]
    public void InvalidExtentsAndOverflowAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => XenosTextureLayout.TiledElementIndex(-1, 0, 32, 8));
        Assert.Throws<ArgumentOutOfRangeException>(() => XenosTextureLayout.TiledElementIndex(0, -1, 32, 8));
        Assert.Throws<ArgumentOutOfRangeException>(() => XenosTextureLayout.TiledElementIndex(0, 0, 0, 8));
        Assert.Throws<ArgumentOutOfRangeException>(() => XenosTextureLayout.TiledElementIndex(32, 0, 32, 8));
        Assert.Throws<ArgumentOutOfRangeException>(() => XenosTextureLayout.TiledElementIndex(0, 0, 32, 3));
        Assert.Throws<OverflowException>(() => XenosTextureLayout.TiledElementIndex(0, int.MaxValue, int.MaxValue, 16));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            XenosTextureLayout.Untile(new byte[32], new byte[32], 2, 1, 1, 8, 16));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            XenosTextureLayout.Untile(new byte[32], new byte[32], 2, 1, 32, 8, 15));
        Assert.Throws<OverflowException>(() =>
            XenosTextureLayout.Untile(new byte[32], new byte[32], 1, 2, 32, 8, 8, sourceOriginY: int.MaxValue));
    }
}
