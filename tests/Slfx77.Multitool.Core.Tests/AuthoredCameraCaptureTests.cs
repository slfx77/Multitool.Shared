// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks exact authored lens replay and version boundaries without changing legacy capture conventions.</summary>
public sealed class AuthoredCameraCaptureTests
{
    /// <summary>Existing default JSON diagnostic sinks can observe an infinite authored camera without throwing.</summary>
    [Fact]
    public void InfiniteFarRemainsSerializableInExistingDiagnosticSinks()
    {
        var frame = new CameraFrame(new CameraPose(Vector3.Zero, -Vector3.UnitZ, Vector3.UnitY),
            CameraLens.AuthoredPerspective(1, .1), 1);
        using var document = JsonDocument.Parse(JsonSerializer.Serialize(frame));
        Assert.Equal("Infinity", document.RootElement.GetProperty("Lens").GetProperty("Far").GetString());
        using var ray = JsonDocument.Parse(JsonSerializer.Serialize(frame.CreateRay(new Vector2(.5f, .5f))));
        Assert.Equal("Infinity", ray.RootElement.GetProperty("MaximumDistance").GetString());
    }

    /// <summary>Infinite far, authored aspect and signed orthographic extents survive exact numeric replay.</summary>
    /// <param name="perspective">Whether the camera uses infinite perspective or mirrored orthographic projection.</param>
    /// <param name="layered">Whether concurrent animation layers must remain explicit.</param>
    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void AuthoredLensesRoundTripWithoutFloat32SourceLoss(bool perspective, bool layered)
    {
        var lens = perspective
            ? CameraLens.AuthoredPerspective(0.712345678912345, 0.123456789123, null, 1.77777777777)
            : CameraLens.AuthoredOrthographic(-3.123456789123, 2.234567891234, 0, 123.123456789123);
        var state = Create(lens, layered);
        var json = SceneCaptureStateJson.ToJson(state);
        var restored = SceneCaptureStateJson.FromJson(json);
        Assert.Equal(3, JsonNode.Parse(json)!["version"]!.GetValue<int>());
        Assert.Equal(json, SceneCaptureStateJson.ToJson(restored));
        Assert.Equal(lens.SourceNear, restored.Lens.SourceNear);
        Assert.Equal(lens.SourceFar, restored.Lens.SourceFar);
        Assert.Equal(lens.AuthoredAspectRatio, restored.Lens.AuthoredAspectRatio);
        Assert.Equal(lens.AuthoredHorizontalHalfExtent, restored.Lens.AuthoredHorizontalHalfExtent);
        Assert.Equal(new CameraFrame(state.Camera, lens, 2).Projection,
            new CameraFrame(restored.Camera, restored.Lens, 2).Projection);
        Assert.Equal(layered, restored.AnimationLayers is not null);
    }

    /// <summary>Old finite lenses retain their existing version and field schema for downstream commands.</summary>
    /// <param name="layered">Whether legacy explicit-layer version two is required.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FreeLensesRetainLegacySchema(bool layered)
    {
        var state = Create(CameraLens.Perspective(1, .1f, 100), layered);
        var json = SceneCaptureStateJson.ToJson(state);
        var node = JsonNode.Parse(json)!;
        Assert.Equal(layered ? 2 : 1, node["version"]!.GetValue<int>());
        Assert.Equal(4, node["lens"]!.AsObject().Count);
        Assert.NotNull(node["lens"]!["verticalExtent"]);
        Assert.Equal(json, SceneCaptureStateJson.ToJson(SceneCaptureStateJson.FromJson(json)));
    }

    /// <summary>Authored capture cannot masquerade as a legacy lens or silently ignore missing projection data.</summary>
    [Fact]
    public void AuthoredSchemaRejectsMissingAndUnknownProjectionFields()
    {
        var json = SceneCaptureStateJson.ToJson(Create(CameraLens.AuthoredPerspective(1, .1), false));
        var missing = JsonNode.Parse(json)!;
        missing["lens"]!.AsObject().Remove("aspectRatio");
        Assert.Throws<FormatException>(() => SceneCaptureStateJson.FromJson(missing.ToJsonString()));
        var unknown = JsonNode.Parse(json)!;
        unknown["lens"]!["cropPolicy"] = "stretch";
        Assert.Throws<FormatException>(() => SceneCaptureStateJson.FromJson(unknown.ToJsonString()));
        var legacy = JsonNode.Parse(json)!;
        legacy["version"] = 2;
        Assert.Throws<FormatException>(() => SceneCaptureStateJson.FromJson(legacy.ToJsonString()));
    }

    /// <summary>Creates a bounded reproducible rest or layered state with no source or graphics dependencies.</summary>
    /// <param name="lens">Exact projection to preserve.</param>
    /// <param name="layered">Whether an explicit simultaneous clip selection is present.</param>
    /// <returns>A validated capture state at a wide viewport aspect.</returns>
    private static SceneCaptureState Create(CameraLens lens, bool layered)
    {
        return new SceneCaptureState(0, 640, 320, new CameraPose(new Vector3(0, 0, 8), -Vector3.UnitZ, Vector3.UnitY),
            lens, Vector3.Zero, Vector3.UnitY, Vector3.One, 1, false, null, 0, .5,
            layered ? [new SceneAnimationLayer(0, .25f, 1)] : null);
    }
}
