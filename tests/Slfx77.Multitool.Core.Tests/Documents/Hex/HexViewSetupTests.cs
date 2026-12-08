// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Documents.Hex;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Documents.Hex;

/// <summary>The setup a host gives with a new byte source: its defaults, its checks and its region factory.</summary>
public sealed class HexViewSetupTests
{
    /// <summary>By default byte 0 is shown as offset 0, the user's choices stay, and nothing is highlighted.</summary>
    [Fact]
    public void TheDefaultKeepsTheUsersChoices()
    {
        var setup = HexViewSetup.Default;

        Assert.Equal(0, setup.OffsetBase);
        Assert.Null(setup.Mode);
        Assert.Null(setup.Encoding);
        Assert.Equal(0, setup.InitialOffset);
        Assert.Equal(0, setup.InitialHighlightLength);
        Assert.Null(setup.Regions);
    }

    /// <summary>A negative shown base, first offset or highlight length is refused.</summary>
    [Fact]
    public void NegativeOffsetsAndLengthsAreRefused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new HexViewSetup { OffsetBase = -1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new HexViewSetup { InitialOffset = -1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new HexViewSetup { InitialHighlightLength = -1 });
    }

    /// <summary>A copy with one change keeps every other value, including the region factory.</summary>
    [Fact]
    public async Task ACopyKeepsTheOtherValuesAndTheRegionFactory()
    {
        var regions = HexRegionSet.Create([], []);
        var setup = new HexViewSetup
        {
            OffsetBase = 0x1_0000_0000,
            Encoding = AssetContentEncoding.Utf16LittleEndian,
            InitialOffset = 300,
            InitialHighlightLength = 4,
            Regions = _ => ValueTask.FromResult(regions)
        };

        var text = setup with { Mode = HexViewMode.Text };

        Assert.Equal(HexViewMode.Text, text.Mode);
        Assert.Null(setup.Mode);
        Assert.Equal(0x1_0000_0000, text.OffsetBase);
        Assert.Equal(AssetContentEncoding.Utf16LittleEndian, text.Encoding);
        Assert.Equal(300, text.InitialOffset);
        Assert.Equal(4, text.InitialHighlightLength);
        Assert.Same(regions, await text.Regions!(TestContext.Current.CancellationToken));
    }
}
