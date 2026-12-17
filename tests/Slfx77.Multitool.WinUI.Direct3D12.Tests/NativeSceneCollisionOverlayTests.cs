// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

public sealed class NativeSceneCollisionOverlayTests
{
    [Fact]
    public void SnapshotRetainsTheOriginalLinePairsAndLinearColor()
    {
        Vector3[] data = [Vector3.Zero, Vector3.UnitX, Vector3.One, Vector3.UnitY];
        var overlay = new NativeSceneCollisionOverlay(data, new Vector3(1, 0.5f, 0));
        data[1] = Vector3.UnitZ;

        Assert.Equal(Vector3.UnitX, overlay.Vertices[1]);
        Assert.Equal(Vector3.UnitY, overlay.Vertices[3]);
        Assert.Equal(48, overlay.ByteLength);
        Assert.Equal(new NativeSceneCollisionColorRun(4, new Vector3(1, 0.5f, 0)), overlay.ColorRuns[0]);
    }

    [Fact]
    public void RejectsUnpairedOrNonFinitePointsAndOutOfRangeColors()
    {
        Assert.Throws<ArgumentException>(() => new NativeSceneCollisionOverlay([Vector3.Zero], Vector3.One));
        Assert.Throws<ArgumentException>(() =>
            new NativeSceneCollisionOverlay([Vector3.Zero, new Vector3(float.NaN)], Vector3.One));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new NativeSceneCollisionOverlay([Vector3.Zero, Vector3.One], new Vector3(2, 0, 0)));
    }

    [Fact]
    public void SnapshotCopiesColorsAndRetainsContiguousLineOrder()
    {
        Vector3[] vertices = [Vector3.Zero, Vector3.UnitX, Vector3.One, Vector3.UnitY, Vector3.One, Vector3.UnitZ];
        var first = new NativeSceneCollisionColorRun(2, new Vector3(1, 0.5f, 0));
        var second = new NativeSceneCollisionColorRun(4, new Vector3(0, 0.5f, 1));
        NativeSceneCollisionColorRun[] runs = [first, second];
        var overlay = NativeSceneCollisionOverlay.FromColorRuns(vertices, runs);

        vertices[3] = Vector3.Zero;
        runs[0] = second;

        Assert.Equal(Vector3.UnitY, overlay.Vertices[3]);
        Assert.Equal(Vector3.UnitZ, overlay.Vertices[5]);
        Assert.Equal(72, overlay.ByteLength);
        Assert.Equal([first, second], overlay.ColorRuns.ToArray());
    }

    [Fact]
    public void RunsMustCoverAllVerticesWithWholePairsAndValidColors()
    {
        Vector3[] vertices = [Vector3.Zero, Vector3.UnitX, Vector3.One, Vector3.UnitY];
        Assert.Throws<ArgumentException>(() => NativeSceneCollisionOverlay.FromColorRuns(vertices, []));
        Assert.Throws<ArgumentException>(() =>
            NativeSceneCollisionOverlay.FromColorRuns(vertices, [new(0, Vector3.One), new(4, Vector3.One)]));
        Assert.Throws<ArgumentException>(() =>
            NativeSceneCollisionOverlay.FromColorRuns(vertices, [new(3, Vector3.One), new(1, Vector3.One)]));
        Assert.Throws<ArgumentException>(() =>
            NativeSceneCollisionOverlay.FromColorRuns(vertices, [new(2, Vector3.One)]));
        Assert.Throws<ArgumentException>(() =>
            NativeSceneCollisionOverlay.FromColorRuns(vertices, [new(6, Vector3.One)]));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            NativeSceneCollisionOverlay.FromColorRuns(vertices, [new(4, new Vector3(0, float.NaN, 1))]));
    }
}
