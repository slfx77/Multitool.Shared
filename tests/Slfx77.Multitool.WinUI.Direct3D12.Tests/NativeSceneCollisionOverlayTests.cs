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
        Assert.Equal(new Vector3(1, 0.5f, 0), overlay.Color);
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
}
