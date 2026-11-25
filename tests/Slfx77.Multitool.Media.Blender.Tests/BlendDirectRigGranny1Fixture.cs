// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>A small synthetic Granny 1 split rig shaped like AWE's prepared Jimmy and Cindy documents.</summary>
/// <remarks>
///     <para>
///         Nodes: 0 bone node 0 (identity) and 1 bone node 1 (identity), the split nodes; 2 joint 0 and 3 joint 1,
///         whose locals are the Granny 1 bind SRT matrices; 4 the skinned mesh carrier at the root; 5 the basis node
///         above bone node 0. Bone node 1 sits between joint 0 and joint 1, so the direct route folds it. Every rig node
///         uses Granny1Pc53 composition; the inverse binds invert the rig's own rest worlds without the basis, as the
///         reader builds them.
///     </para>
///     <para>
///         Clip 0 "idle" lasts one second. Joint 0's track has a quadratic translation with knots [0, 0.01, 0.02, 1]
///         and x controls [0, 1, 2, 3], which accelerates at 1e4 units/s^2 on its first span; a linear rotation about Z
///         from the identity to 0.2 rad; and held scale/shear rows whose first row varies by 2.4e-7 (1 + 2e-7 stored as
///         Float32). Joint 1's track holds its bind position.
///     </para>
/// </remarks>
internal static class BlendDirectRigGranny1Fixture
{
    /// <summary>The translation knots of joint 0's track.</summary>
    internal static readonly float[] Knots = [0, .01f, .02f, 1];

    /// <summary>Builds the rig, optionally varied to exercise one refusal or construction path.</summary>
    /// <param name="basis">The basis node's rotation; null rotates -90 degrees about X.</param>
    /// <param name="heldVariation">The first scale row's variation from its first control.</param>
    /// <param name="translationDegree">The degree of joint 0's translation curve.</param>
    /// <param name="knots">Joint 0's translation knots; <see cref="Knots" /> by default.</param>
    /// <param name="clock">Whether joint 0's track has a track clock.</param>
    /// <param name="splitLocal">Bone node 1's local matrix; identity by default.</param>
    /// <param name="meshBelowJoint">Whether the mesh carrier is a child of joint 1 instead of a root.</param>
    /// <param name="trackChild">Whether joint 1 has a track; without one it keeps its static local.</param>
    /// <returns>A structurally valid document.</returns>
    internal static ModelDocument Source(Quaternion? basis = null, float heldVariation = 2e-7f,
        int translationDegree = 2, float[]? knots = null, bool clock = false, Matrix4x4? splitLocal = null,
        bool meshBelowJoint = false, bool trackChild = true)
    {
        var token = TestContext.Current.CancellationToken;
        var bind0 = SceneGrannySrt.Identity;
        var bind1 = new SceneGrannySrt(new Vector3(0, 2, 0), Quaternion.Identity, Matrix4x4.Identity);
        var local0 = SceneGrannySrtMath.ToLocalMatrix(bind0);
        var local1 = SceneGrannySrtMath.ToLocalMatrix(bind1);
        var world0 = local0;
        var world1 = SceneGrannySrtMath.ComposeWorld(local1, world0);
        Assert.True(SceneAffineTransform.TryInvert(world0, out var inverse0));
        Assert.True(SceneAffineTransform.TryInvert(world1, out var inverse1));
        var times = knots ?? Knots;
        var translation = new SceneGrannyCurve(translationDegree, 3, times,
            [0, 0, 0, 1, 0, 0, 2, 0, 0, 3, 0, 0], translationDegree == 2 ? 1 : 0);
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, .2f);
        var rotation = new SceneGrannyCurve(1, 4, [0, 1], [0, 0, 0, 1, turn.X, turn.Y, turn.Z, turn.W]);
        SceneGrannyCurve[] scale =
        [
            new(1, 3, [0, 1], [1, 0, 0, 1 + heldVariation, 0, 0]),
            new(1, 3, [0, 1], [0, 1, 0, 0, 1, 0]),
            new(1, 3, [0, 1], [0, 0, 1, 0, 0, 1])
        ];
        var track0 = new SceneGranny1SrtCurve(bind0, translation, rotation, scale, token);
        var track1 = new SceneGranny1SrtCurve(bind1, new SceneGrannyCurve(0, 3, [0], [0, 2, 0]), null,
            cancellationToken: token);
        List<SceneMatrixTrack> tracks =
        [
            new(2, track0, clock ? new SceneAnimationClock(1, 0, 0, 1, SceneAnimationCycle.Clamp) : null)
        ];
        if (trackChild)
        {
            tracks.Add(new SceneMatrixTrack(3, track1));
        }

        SceneNode[] nodes =
        [
            new("bone0", Matrix4x4.Identity, [2]) { WorldComposition = SceneWorldComposition.Granny1Pc53 },
            new("bone1", splitLocal ?? Matrix4x4.Identity, [3])
                { WorldComposition = SceneWorldComposition.Granny1Pc53 },
            new("bone0_scaleShear", local0, [1]) { WorldComposition = SceneWorldComposition.Granny1Pc53 },
            new("bone1_scaleShear", local1, meshBelowJoint ? new[] { 4 } : null)
                { WorldComposition = SceneWorldComposition.Granny1Pc53 },
            new("mesh", Matrix4x4.Identity, meshIndex: 0, skinIndex: 0),
            new("yup", new SceneTrs(Vector3.Zero,
                basis ?? Quaternion.CreateFromAxisAngle(Vector3.UnitX, -MathF.PI / 2), Vector3.One), [0])
        ];
        // Three float slots per vertex, as the Granny 1 reader prepares them: two vertices on each joint.
        var influences = new SceneSkinInfluences(3, [0, 0, 0, 0, 0, 0, 1, 0, 0, 1, 0, 0],
            [1, 0, 0, 1, 0, 0, 1, 0, 0, 1, 0, 0]);
        var clip = new SceneAnimation("idle", [], matrixTracks: tracks, durationSeconds: 1);
        int[] roots = meshBelowJoint ? [5] : [5, 4];
        return new ModelDocument("granny1", "split rig", [new SceneDefinition("scene", roots)], nodes,
            [new SceneMesh("mesh", [BlendTestScenes.Quad(faces: false, skinInfluences: influences, name: "mesh")])],
            animations: [clip], skins: [new SceneSkin("rig", [2, 3], [inverse0, inverse1])],
            units: new SceneUnits(1, SceneValueProvenance.Authored), sourceBasis: BlendTestScenes.YUp);
    }

    /// <summary>The source rest worlds of the two joints without the basis, the rests Blender is asked to build.</summary>
    /// <param name="source">A fixture document.</param>
    /// <returns>The inverse of each inverse bind, in palette order.</returns>
    internal static Matrix4x4[] BindWorlds(ModelDocument source)
    {
        return source.Skins[0].InverseBindMatrices.Select(static inverse =>
        {
            Assert.True(SceneAffineTransform.TryInvert(inverse, out var world));
            return world;
        }).ToArray();
    }

    /// <summary>A measured rest whose stored bones equal the requested bind worlds and whose root is the identity.</summary>
    /// <param name="source">A fixture document.</param>
    /// <returns>The rest Blender would report for the fixture's palette.</returns>
    internal static BlendDirectRigRest Rest(ModelDocument source)
    {
        var worlds = BindWorlds(source);
        return new BlendDirectRigRest([null, 0], [1, 1], worlds, worlds, Matrix4x4.Identity);
    }
}
