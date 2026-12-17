using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Checks that every supported fixed-function combination owns a distinct, bounded pipeline slot.</summary>
public sealed class ScenePipelineVariantsTests
{
    private static readonly bool[] Flags = [false, true];

    /// <summary>Explicit test-depth variants cover only the admitted world surfaces with distinct bounded slots.</summary>
    [Fact]
    public void ViewDepthSurfacesHaveSixteenDistinctSlots()
    {
        var slots = new HashSet<int>();
        foreach (var alpha in new[] { SceneAlphaMode.Opaque, SceneAlphaMode.Mask })
        {
            foreach (var sided in Flags)
            {
                foreach (var winding in Flags)
                {
                    foreach (var wireframe in Flags)
                    {
                        var slot = ScenePipelineVariants.GetViewDepthOffsetIndex(alpha, sided, winding, wireframe);
                        Assert.InRange(slot, 0, 15);
                        Assert.True(slots.Add(slot));
                    }
                }
            }
        }

        Assert.Equal(ScenePipelineVariants.ViewDepthOffsetCount, slots.Count);
    }

    /// <summary>Transparent or undefined alpha cannot silently reuse a depth-writing variant.</summary>
    /// <param name="alpha">A nonadmitted source alpha value.</param>
    [Theory]
    [InlineData(-1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void ViewDepthRejectsNonOpaquePasses(int alpha)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ScenePipelineVariants.GetViewDepthOffsetIndex((SceneAlphaMode)alpha, false, false, false));
    }

    /// <summary>Wireframe retains back-facing edges without changing filled material culling.</summary>
    [Theory]
    [InlineData(false, false, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, true, false)]
    public void BackFaceEdgesRemainVisible(bool doubleSided, bool wireframe, bool cullBackFaces)
    {
        Assert.Equal(cullBackFaces, ScenePipelineVariants.ShouldCullBackFaces(doubleSided, wireframe));
    }

    /// <summary>Wireframe toggles cannot alias or overwrite a solid pipeline or another material's pipeline.</summary>
    [Fact]
    public void EveryCombinationHasOneDistinctOwnershipSlot()
    {
        var slots = new HashSet<int>();
        foreach (var alpha in Enum.GetValues<SceneAlphaMode>())
        foreach (var doubleSided in Flags)
        foreach (var flipWinding in Flags)
        foreach (var sky in Flags)
        foreach (var wireframe in Flags)
        {
            var slot = ScenePipelineVariants.GetIndex(alpha, doubleSided, flipWinding, sky, wireframe);
            Assert.InRange(slot, 0, ScenePipelineVariants.Count - 1);
            Assert.True(slots.Add(slot), $"Duplicate native pipeline slot {slot}.");
        }

        Assert.Equal(ScenePipelineVariants.Count, slots.Count);
        Assert.Equal(Enum.GetValues<SceneAlphaMode>().Length * 16, ScenePipelineVariants.Count);
    }

    /// <summary>Invalid source alpha modes fail before indexing the native ownership array.</summary>
    [Theory]
    [InlineData(-1)]
    [InlineData(5)]
    [InlineData(int.MaxValue)]
    public void UndefinedAlphaModesAreRejected(int alphaMode)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ScenePipelineVariants.GetIndex((SceneAlphaMode)alphaMode, false, false, false, true));
    }
}
