// SPDX-License-Identifier: 0BSD

using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

public sealed class BlendDirectRigVertexCoverageTests
{
    [Fact]
    public void CompleteParentBoundSurvivesBothChildrenAndRetainsAllThreeMaxima()
    {
        var coverage = new BlendDirectRigVertexCoverage(2);
        var parent = new BlendDirectRigVertexCoverage.Bounds(.0001, .02, .03);
        coverage.Remember(1, 0, 1, 2, parent);
        Assert.True(coverage.TryGet(1, 0, 1, 1.5f, out var left));
        Assert.True(coverage.TryGet(1, 0, 1.5f, 2, out var right));
        Assert.Equal(parent, left);
        Assert.Equal(parent, right);
        Assert.False(coverage.TryGet(1, 0, .999f, 2, out _));
        Assert.False(coverage.TryGet(1, 0, 2, 2.001f, out _));
        Assert.False(coverage.TryGet(1, 1, 1, 2, out _));
        Assert.False(coverage.TryGet(1, 0, 1.5f, 1.5f, out _));
    }

    [Fact]
    public void AnotherClipOrAnUncachedVertexStillRequiresFullMeasurement()
    {
        var coverage = new BlendDirectRigVertexCoverage(2);
        var first = new BlendDirectRigVertexCoverage.Bounds(.0002, .04, .06);
        coverage.Remember(0, 1, 0, 4, first);
        Assert.False(coverage.TryGet(1, 1, 0, 4, out _));
        coverage.Remember(1, 0, 0, 4, first);
        Assert.False(coverage.TryGet(1, 1, 1, 2, out _));
        Assert.False(coverage.TryGet(0, 1, 1, 2, out _));
        coverage.Remember(1, 2, 0, 4, first);
        Assert.False(coverage.TryGet(1, 2, 1, 2, out _));
    }
}
