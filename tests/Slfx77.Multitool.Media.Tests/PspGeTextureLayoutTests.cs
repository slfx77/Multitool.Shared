// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Media.Images;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks fixed hardware tile boundaries, padded pitch and partial mip addressing.</summary>
public sealed class PspGeTextureLayoutTests
{
    /// <summary>Known byte locations retain tile-major storage with rows inside each tile.</summary>
    /// <param name="xByte">The logical byte column.</param>
    /// <param name="y">The logical row.</param>
    /// <param name="rowBytes">The physical row pitch in bytes.</param>
    /// <param name="expected">The independently enumerated tile location.</param>
    [Theory]
    [InlineData(0, 0, 16, 0)]
    [InlineData(15, 0, 16, 15)]
    [InlineData(0, 1, 16, 16)]
    [InlineData(15, 7, 16, 127)]
    [InlineData(16, 0, 32, 128)]
    [InlineData(31, 7, 32, 255)]
    [InlineData(0, 8, 32, 256)]
    [InlineData(0, 8, 48, 384)]
    [InlineData(17, 9, 48, 529)]
    public void TileLocationsRemainFixed(int xByte, int y, int rowBytes, int expected)
    {
        Assert.Equal(expected, PspGeTextureLayout.SwizzledByteOffset(xByte, y, rowBytes));
    }

    /// <summary>A two-row wide mip still samples its fourth full tile, beyond pitch times height.</summary>
    [Fact]
    public void ShortWideMipDoesNotCompactTileRows()
    {
        const int rowBytes = 64;
        const int height = 2;
        var last = PspGeTextureLayout.SwizzledByteOffset(63, height - 1, rowBytes);
        Assert.Equal(415, last);
        Assert.True(last >= rowBytes * height);
    }

    /// <summary>Out-of-range address arithmetic fails instead of wrapping into an earlier payload region.</summary>
    [Fact]
    public void AddressOverflowIsChecked()
    {
        Assert.Throws<OverflowException>(() => PspGeTextureLayout.SwizzledByteOffset(0, int.MaxValue, 32));
    }
}
