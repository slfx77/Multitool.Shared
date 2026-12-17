using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Creates authored analytic sources independently of the external frozen expected attributes and pixels.</summary>
internal static class SceneAtomicProbeInputs
{
    /// <summary>Identifies the frozen eleven-case independent pixel specification.</summary>
    internal const string CasesSha256 = "547aae905a08a8084df946a389a22f6ebc65f86fda72a888e315342b7dfd58f4";
    /// <summary>Identifies pixel masks and numeric allowances frozen before any native execution.</summary>
    internal const string ExpectationsSha256 = "42933e2bb8bb602452c8313491cf577cf6a5f60a849472dbb160a0ba071acd19";
    /// <summary>Identifies complete scalar attribute files frozen before GPU readback.</summary>
    internal const string AttributesSha256 = "6fe17d65c928b2a9f987288f8ef3fbb046d0f5c8dc302e2e89e7618ca69f2b6b";

    /// <summary>The large input's authored vertex count: every vertex referenced, only the first triangle inside the camera.</summary>
    internal const int LargeVertexCount = 262143;

    /// <summary>Builds duplicate-named exact placements and clips, with either four or 262143 authored vertices.</summary>
    /// <param name="large">Whether all vertices are referenced, with only the first triangle inside the camera.</param>
    /// <returns>A privately retained immutable lit source without texture or skin conversion.</returns>
    internal static ModelDocument Create(bool large)
    {
        var count = large ? LargeVertexCount : 4;
        var vertices = Enumerable.Range(0, count).Select(index => new SceneVertex(Position(index, large),
            Vector3.UnitX, Vector4.One, Vector2.Zero));
        int[] roots = large ? [0] : [0, 1];
        var nodes = new List<SceneNode>
        {
            new("same", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0)
        };
        if (!large) nodes.Add(new SceneNode("same", Matrix4x4.CreateTranslation(0, .625f, 0), meshIndex: 0));
        return new ModelDocument("atomic-native-probe", large ? "large" : "small", [new SceneDefinition("same", roots)],
            nodes, [new SceneMesh("same", [new ScenePrimitive("same", vertices,
                Enumerable.Range(0, large ? count : 3), materialIndex: 0)])],
            materials: [new SceneMaterial("same", Vector4.One, doubleSided: false, unlit: false)],
            animations: [new SceneAnimation("same", [], transformTracks:
                [new SceneTransformTrack(0, SceneTransformProperty.Scale, [0, 1], [1, 1, 1, -1, 1, 1]),
                 new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1], [0, 0, 0, .25f, 0, 0])], durationSeconds: 9),
                new SceneAnimation("same", [], transformTracks:
                [new SceneTransformTrack(0, SceneTransformProperty.Scale, [0, 1], [1, 1, 1, float.MaxValue, 1, 1])])]);
    }

    /// <summary>Creates a shared camera frame at the actual dyadic surface aspect and explicit constant-axis lighting.</summary>
    /// <param name="width">Actual physical target width, 256 or 512.</param>
    /// <param name="eyeX">Authored horizontal eye offset, zero or one quarter.</param>
    /// <returns>Parameters calculated by the real camera implementation, never used to calculate oracle output.</returns>
    internal static SceneRenderParameters Parameters(uint width, float eyeX) => new(
        new CameraFrame(new CameraPose(new Vector3(eyeX, 0, 2), -Vector3.UnitZ, Vector3.UnitY),
            CameraLens.Orthographic(2, 1, 3), width / 128f), Vector3.Zero, Vector3.UnitX, .5f, new Vector3(.25f));

    /// <summary>Produces exact dyadic source vertices; extra large triangles are clipped away without visible overdraw.</summary>
    /// <param name="index">Original vertex index.</param>
    /// <param name="large">Whether the referenced outside-view tail is required.</param>
    /// <returns>One authored document position.</returns>
    private static Vector3 Position(int index, bool large) => index switch
    {
        0 => new Vector3(-.375f, -.375f, 0),
        1 => new Vector3(.125f, -.375f, 0),
        2 => new Vector3(-.375f, .125f, 0),
        _ => large ? new Vector3(4 + index % 3 * .25f, 4 + index / 3 * .25f, 0) : new Vector3(2, 0, 0)
    };
}
