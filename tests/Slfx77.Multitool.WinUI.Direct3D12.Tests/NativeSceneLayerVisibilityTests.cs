// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text;
using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>
///     Checks how initial layer states reach preparation: inputs and capture requests copy them, a request's states
///     replace the input's, and a capture's states are part of its thumbnail identity.
/// </summary>
/// <remarks>
///     A full capture with layer states needs the native capture owner, which this portable project does not compile,
///     and no ControlGallery device stage captures with layer states yet.
/// </remarks>
public sealed class NativeSceneLayerVisibilityTests
{
    /// <summary>An input copies its states and creates a new shared state per preparation; a request's states win.</summary>
    [Fact]
    public async Task InputStatesSeedEachPreparationsSharedState()
    {
        var document = Layered();
        var states = new Dictionary<string, bool> { ["near"] = false };
        await using var input = new NativeSceneInput(document, 0) { LayerVisibility = states };
        states["near"] = true;
        Assert.False(input.LayerVisibility!["near"]);

        var layers = Assert.IsType<SceneLayerVisibility>(input.CreateLayerVisibility(null));
        Assert.Same(document, layers.Document);
        Assert.False(layers.States["near"]);
        Assert.True(layers.States["far"]);
        Assert.NotSame(layers, input.CreateLayerVisibility(null));

        var requested = Assert.IsType<SceneLayerVisibility>(
            input.CreateLayerVisibility(new Dictionary<string, bool> { ["far"] = false }));
        Assert.True(requested.States["near"]);
        Assert.False(requested.States["far"]);

        await using var plain = new NativeSceneInput(Plain(), 0) { LayerVisibility = states };
        Assert.Null(plain.CreateLayerVisibility(null));
    }

    /// <summary>A capture request copies its states when assigned and keeps null as "use the input's states".</summary>
    [Fact]
    public void CaptureRequestCopiesItsStates()
    {
        var states = new Dictionary<string, bool> { ["far"] = false };
        var request = new NativeSceneCaptureRequest(8, 8, Appearance()) { LayerVisibility = states };
        states["far"] = true;
        Assert.False(request.LayerVisibility!["far"]);
        Assert.Null(new NativeSceneCaptureRequest(8, 8, Appearance()).LayerVisibility);
    }

    /// <summary>
    ///     Named states change the thumbnail identity, independently of table order; no table keeps the existing
    ///     identity, and an empty table differs from none because it replaces the input's states.
    /// </summary>
    [Fact]
    public void LayerStatesArePartOfTheThumbnailIdentity()
    {
        var key = new ThumbnailCacheKey(Encoding.UTF8.GetBytes("layer states"));
        var none = Create(key, null);
        Assert.Equal(none, Create(key, null));
        var ordered = Create(key, new Dictionary<string, bool> { ["near"] = true, ["far"] = false });
        var reordered = Create(key, new Dictionary<string, bool> { ["far"] = false, ["near"] = true });
        Assert.Equal(ordered, reordered);
        Assert.NotEqual(none, ordered);
        Assert.NotEqual(ordered, Create(key, new Dictionary<string, bool> { ["near"] = true, ["far"] = true }));
        Assert.NotEqual(none, Create(key, new Dictionary<string, bool>()));
    }

    /// <summary>Hashes one capture request that differs only in its layer states.</summary>
    /// <param name="key">The source identity.</param>
    /// <param name="states">The request's states, or null.</param>
    /// <returns>The completed identity.</returns>
    private static ThumbnailCacheKey Create(ThumbnailCacheKey key, IReadOnlyDictionary<string, bool>? states)
    {
        var request = new NativeSceneCaptureRequest(96, 128, Appearance()) { LayerVisibility = states };
        return Assert.IsType<ThumbnailCacheKey>(
            NativeSceneThumbnailIdentity.Create(key, request, TestContext.Current.CancellationToken));
    }

    /// <summary>A finite camera and lighting profile.</summary>
    /// <returns>The immutable appearance.</returns>
    private static NativeSceneAppearance Appearance()
    {
        return new NativeSceneAppearance(new CameraPose(new Vector3(1, 2, 3), -Vector3.UnitZ, Vector3.UnitY),
            CameraLens.Perspective(1.1f, 0.25f, 100), new Vector3(0.1f, 0.2f, 0.3f), Vector3.UnitZ, 0.75f,
            new Vector3(0.1f, 0.2f, 0.3f), false);
    }

    /// <summary>Two roots, listed by the default-on sets "near" and "far".</summary>
    /// <returns>A mesh-free source document.</returns>
    private static ModelDocument Layered()
    {
        return new ModelDocument("test", "layers", [new SceneDefinition("scene", [0, 1])],
            [new SceneNode("near", Matrix4x4.Identity), new SceneNode("far", Matrix4x4.Identity)], [],
            layerSets:
            [
                new SceneLayerSet("near", "near", [0], true, "test.kind"),
                new SceneLayerSet("far", "far", [1], true, "test.kind")
            ]);
    }

    /// <summary>One root and no layer set.</summary>
    /// <returns>A mesh-free source document.</returns>
    private static ModelDocument Plain()
    {
        return new ModelDocument("test", "plain", [new SceneDefinition("scene", [0])],
            [new SceneNode("root", Matrix4x4.Identity)], []);
    }
}
