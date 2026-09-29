// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks source camera identity, exact declarations and explicitly qualified native projection recipes.</summary>
public sealed class BlendCameraTests
{
    /// <summary>Camera-bearing packages preserve unused declarations, shared instances, nullable limits and hidden rest.</summary>
    [Fact]
    public async Task CameraDeclarationsAndNodeAttachmentsSelectVersionTen()
    {
        using var tree = new BlendTestTree();
        var document = BlendTestDocuments.Single(nodes:
            [
                new SceneNode("same", Matrix4x4.Identity, [1], cameraIndex: 0) { Visible = false },
                new SceneNode("same", Matrix4x4.CreateTranslation(1, 2, 3), meshIndex: 0, cameraIndex: 0)
            ],
            cameras:
            [
                new SceneCamera("same", new ScenePerspectiveCamera(Math.PI / 3, .1, extrasJson: "{\"lens\":1}"),
                    extrasJson: "{\"camera\":2}"),
                new SceneCamera("unused", orthographic: new SceneOrthographicCamera(-2, 1, 0, 100, "{\"signed\":true}"))
            ]);
        using var package = await BlendTestPackage.WriteAsync(tree, document);
        Assert.Equal(10, package.Root.GetProperty("packageVersion").GetInt32());
        Assert.Equal(2, package.Root.GetProperty("evaluationVersion").GetInt32());
        var nodes = package.Root.GetProperty("nodes");
        Assert.Equal(0, nodes[0].GetProperty("camera").GetInt32());
        Assert.Equal(0, nodes[1].GetProperty("camera").GetInt32());
        Assert.False(nodes[0].GetProperty("visible").GetBoolean());
        var cameras = package.Root.GetProperty("cameras");
        Assert.Equal(2, cameras.GetArrayLength());
        Assert.Equal(Math.PI / 3,
            cameras[0].GetProperty("perspective").GetProperty("verticalFieldOfViewRadians").GetDouble());
        Assert.False(cameras[0].GetProperty("perspective").TryGetProperty("farPlane", out _));
        Assert.False(cameras[0].GetProperty("perspective").TryGetProperty("aspectRatio", out _));
        Assert.Equal(1, cameras[0].GetProperty("perspective").GetProperty("extras").GetProperty("lens").GetInt32());
        Assert.Equal(2, cameras[0].GetProperty("extras").GetProperty("camera").GetInt32());
        Assert.Equal(1e30, cameras[0].GetProperty("native").GetProperty("farPlane").GetDouble());
        Assert.Equal(-2, cameras[1].GetProperty("orthographic").GetProperty("xMagnitude").GetDouble());
        Assert.False(cameras[1].TryGetProperty("native", out _));
        var plan = await BlendTestWriter.PlanAsync(tree, document);
        Assert.Contains(plan.Fidelity.Rows, row => row.Target == new SceneElementRef(SceneElementKind.Camera, 0)
                                                   && row.ReasonCode == "camera-infinite-far" &&
                                                   row.Outcome == ModelFidelityOutcome.Degraded && row.Bounds is null);
        Assert.Contains(plan.Fidelity.Rows, row => row.Target == new SceneElementRef(SceneElementKind.Camera, 1)
                                                   && row.ReasonCode == "camera-projection-unsupported" &&
                                                   row.Outcome == ModelFidelityOutcome.Degraded);
    }

    /// <summary>Projection distances receive units once, while zero-near clipping and scene-global aspect remain explicit.</summary>
    [Fact]
    public async Task NativeRecipesConvertUnitsAndReportFiniteClipDisplacement()
    {
        using var tree = new BlendTestTree();
        var document = BlendTestDocuments.Single(units: new SceneUnits(.01, SceneValueProvenance.Authored), cameras:
        [
            new SceneCamera("perspective", new ScenePerspectiveCamera(Math.PI / 3, .25, 100, 16.0 / 9)),
            new SceneCamera("orthographic", orthographic: new SceneOrthographicCamera(2, 1, 0, 100))
        ]);
        using var package = await BlendTestPackage.WriteAsync(tree, document);
        var cameras = package.Root.GetProperty("cameras");
        Assert.Equal(.0025, cameras[0].GetProperty("native").GetProperty("nearPlane").GetDouble());
        Assert.Equal(1, cameras[0].GetProperty("native").GetProperty("farPlane").GetDouble());
        Assert.Equal(.02, cameras[1].GetProperty("native").GetProperty("orthographicScale").GetDouble());
        Assert.Equal(1e-6, cameras[1].GetProperty("native").GetProperty("nearPlane").GetDouble());
        Assert.Equal(0, cameras[1].GetProperty("orthographic").GetProperty("nearPlane").GetDouble());
        var plan = await BlendTestWriter.PlanAsync(tree, document);
        Assert.Equal(2, plan.Fidelity.Rows.Count(row => row.ReasonCode == "camera-render-aspect"));
        var clip = Assert.Single(plan.Fidelity.Rows, row => row.ReasonCode == "camera-finite-clip-limit");
        Assert.Equal(ModelFidelityOutcome.Degraded, clip.Outcome);
        Assert.Equal(1e-6, clip.Bounds!.ObservedError);
    }

    /// <summary>Unusual positive source angles remain exact metadata instead of becoming a different focal length.</summary>
    [Fact]
    public async Task UnsupportedPositiveAngleIsRetainedWithoutSubstituteLens()
    {
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree, BlendTestDocuments.Single(
            cameras: [new SceneCamera("wide", new ScenePerspectiveCamera(4, .1, 100))]));
        var camera = package.Root.GetProperty("cameras")[0];
        Assert.Equal(4, camera.GetProperty("perspective").GetProperty("verticalFieldOfViewRadians").GetDouble());
        Assert.False(camera.TryGetProperty("native", out _));
    }
}
