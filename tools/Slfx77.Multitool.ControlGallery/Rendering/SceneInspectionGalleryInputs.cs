using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Creates the predeclared dyadic inspection source without calculating expected query results.</summary>
internal static class SceneInspectionGalleryInputs
{
    /// <summary>Creates two overlapping original-node placements of one mesh and an actual overflow clip.</summary>
    /// <returns>The immutable document shared by two separately owned source inputs.</returns>
    internal static SceneDocument CreateDocument() => new("native-inspection-gallery", "same",
        [new SceneDefinition("same", [1, 3])],
        [new SceneNode("same", Matrix4x4.Identity),
         new SceneNode("same", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0),
         new SceneNode("same", Matrix4x4.Identity),
         new SceneNode("same", Matrix4x4.CreateTranslation(0, 0, -.5f), meshIndex: 0)],
        [new SceneMesh("same", [new ScenePrimitive("same",
            [Vertex(new Vector3(-.375f, -.375f, 0)), Vertex(new Vector3(.125f, -.375f, 0)),
             Vertex(new Vector3(-.375f, .125f, 0)), Vertex(new Vector3(2, 0, 0))],
            [0, 1, 2], materialIndex: 0)])],
        materials: [new SceneMaterial("same", Vector4.One, doubleSided: false, unlit: false)],
        animations: [new SceneAnimation("same", [], transformTracks:
            [new SceneTransformTrack(1, SceneTransformProperty.Translation, [0, 1], [0, 0, 0, .25f, 0, 0])], durationSeconds: 9),
            new SceneAnimation("same", [], transformTracks:
            [new SceneTransformTrack(1, SceneTransformProperty.Scale, [0, 1], [1, 1, 1, float.MaxValue, 1, 1])])]);

    /// <summary>Creates one actual immutable orthographic appearance reused by both first native requests.</summary>
    /// <returns>The fixed axis camera and explicit existing viewer-lighting profile.</returns>
    internal static NativeSceneAppearance CreateAppearance() => new(
        new CameraPose(new Vector3(0, 0, 2), -Vector3.UnitZ, Vector3.UnitY),
        CameraLens.Orthographic(2, .25f, 8), Vector3.Zero, Vector3.UnitX, .5f, new Vector3(.25f));

    /// <summary>Adds authored full-float normal/color/UV attributes to an exact source position.</summary>
    /// <param name="position">Original document position, including the unreferenced overflow witness.</param>
    /// <returns>One complete authored vertex.</returns>
    private static SceneVertex Vertex(Vector3 position) => new(position, Vector3.UnitX, Vector4.One, Vector2.Zero);
}
