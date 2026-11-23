// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks the importer's Float32 normal storage, including zero and failed normalization branches.</summary>
public sealed class BlendStoredNormalBoundsTests
{
    /// <summary>Every three-term Float32 reduction order fits the stored component enclosure for a nonunit normal.</summary>
    [Fact]
    public void ContainsEveryReductionOrder()
    {
        var token = TestContext.Current.CancellationToken;
        var normal = new Vector3(2, -.37f, .015f);
        var result = new SceneClockInterval[3];
        BlendStoredNormalBounds.Enclose(normal, result, token);
        float[] squares = [normal.X * normal.X, normal.Y * normal.Y, normal.Z * normal.Z];
        for (var last = 0; last < 3; last++)
        {
            var pair = squares[(last + 1) % 3] + squares[(last + 2) % 3];
            var length = MathF.Sqrt(pair + squares[last]);
            Assert.InRange(normal.X / length, result[0].Low, result[0].High);
            Assert.InRange(normal.Y / length, result[1].Low, result[1].High);
            Assert.InRange(normal.Z / length, result[2].Low, result[2].High);
        }
    }

    /// <summary>Source zeros remain stored zeros; direction admission is a separate obligation.</summary>
    [Fact]
    public void ZeroUsesUnchangedStorageBranch()
    {
        var result = new SceneClockInterval[3];
        BlendStoredNormalBounds.Enclose(Vector3.Zero, result, TestContext.Current.CancellationToken);
        Assert.All(result, component =>
        {
            Assert.Equal(0, component.Low);
            Assert.Equal(0, component.High);
        });
    }

    /// <summary>Subnormal square flushing can select different branches and must not invent one normalized value.</summary>
    [Fact]
    public void UnresolvedNormalizationLeavesDestinationUntouched()
    {
        var result = new[] { SceneClockInterval.Exact(7), SceneClockInterval.Exact(7), SceneClockInterval.Exact(7) };
        Assert.Throws<NotSupportedException>(() => BlendStoredNormalBounds.Enclose(new Vector3(1e-20f, 0, 0),
            result, TestContext.Current.CancellationToken));
        Assert.All(result, component => Assert.Equal(7, component.Low));
    }

    /// <summary>Possible Float32 overflow stays unsupported instead of being treated as successful normalization.</summary>
    [Fact]
    public void OverflowLeavesDestinationUntouched()
    {
        var result = new[] { SceneClockInterval.Exact(7), SceneClockInterval.Exact(7), SceneClockInterval.Exact(7) };
        Assert.Throws<NotSupportedException>(() => BlendStoredNormalBounds.Enclose(new Vector3(float.MaxValue, 1, 0),
            result, TestContext.Current.CancellationToken));
        Assert.All(result, component => Assert.Equal(7, component.Low));
    }

    /// <summary>Cancellation retains its original token and never publishes even a partial component array.</summary>
    [Fact]
    public void CancellationLeavesDestinationUntouched()
    {
        var token = new CancellationToken(true);
        var result = new[] { SceneClockInterval.Exact(7), SceneClockInterval.Exact(7), SceneClockInterval.Exact(7) };
        var error = Assert.Throws<OperationCanceledException>(() =>
            BlendStoredNormalBounds.Enclose(Vector3.UnitZ, result, token));
        Assert.Equal(token, error.CancellationToken);
        Assert.All(result, component => Assert.Equal(7, component.Low));
    }
}
