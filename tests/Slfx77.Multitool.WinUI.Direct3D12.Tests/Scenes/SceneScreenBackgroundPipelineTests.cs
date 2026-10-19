// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes;

/// <summary>Pins the screen background texture's growth-only capacity rule headless.</summary>
/// <remarks>
///     Every expectation is worked by hand from the rule (align the required length up; grow by at least a quarter of
///     the current capacity, aligned up; never past 4,096), not by calling the rule twice. Control: aligning alone, the
///     rule without the quarter step, replaces the texture 48 times while a window is dragged from 800 to 3,840 pixels
///     wide one pixel at a time; with the step it does so 8 times.
/// </remarks>
public sealed class SceneScreenBackgroundPipelineTests
{
    /// <summary>Capacity aligns up, grows by at least a quarter, never shrinks and never passes 4,096.</summary>
    /// <param name="current">The current capacity.</param>
    /// <param name="required">The described length.</param>
    /// <param name="alignment">The axis alignment.</param>
    /// <param name="expected">The capacity worked from the rule.</param>
    [Theory]
    [InlineData(0, 1, 64, 64)]
    [InlineData(0, 1920, 64, 1920)]
    [InlineData(0, 1366, 64, 1408)]
    [InlineData(1920, 1920, 64, 1920)]
    [InlineData(1920, 426, 64, 1920)]
    [InlineData(1920, 1921, 64, 2432)]
    [InlineData(3328, 3840, 64, 4096)]
    [InlineData(4096, 4096, 64, 4096)]
    [InlineData(0, 1080, 16, 1088)]
    [InlineData(1088, 1089, 16, 1360)]
    [InlineData(0, 4096, 16, 4096)]
    public void CapacityGrowsByAlignedQuarters(int current, int required, int alignment, int expected)
    {
        Assert.Equal(expected, SceneScreenBackgroundPipeline.GrowCapacity(current, required, alignment));
    }

    /// <summary>Dragging a window wider one pixel at a time replaces the texture 8 times between 800 and 3,840 pixels.</summary>
    [Fact]
    public void DraggingWiderReplacesTheTextureRarely()
    {
        var capacity = 0;
        var replacements = 0;
        for (var width = 800; width <= 3840; width++)
        {
            var grown = SceneScreenBackgroundPipeline.GrowCapacity(capacity, width,
                SceneScreenBackgroundPipeline.CapacityColumnAlignment);
            Assert.True(grown >= width && grown % 64 == 0, "Capacity must hold the width in whole 64-texel columns.");
            if (grown != capacity)
            {
                replacements++;
                capacity = grown;
            }
        }

        Assert.Equal(8, replacements);
    }

    /// <summary>Alignments that do not divide the image limit, misaligned capacities and invalid lengths are refused.</summary>
    /// <param name="current">The current capacity.</param>
    /// <param name="required">The described length.</param>
    /// <param name="alignment">The axis alignment.</param>
    [Theory]
    [InlineData(0, 1, 0)]
    [InlineData(0, 1, 48)]
    [InlineData(32, 1, 64)]
    [InlineData(-64, 1, 64)]
    [InlineData(4160, 1, 64)]
    [InlineData(0, 0, 64)]
    [InlineData(0, 4097, 64)]
    public void InvalidCapacityArgumentsAreRefused(int current, int required, int alignment)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SceneScreenBackgroundPipeline.GrowCapacity(current, required, alignment));
    }
}
