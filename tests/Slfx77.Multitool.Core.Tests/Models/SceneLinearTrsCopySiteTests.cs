// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Composition;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>
///     Checks that the two Core sites that rebuild nodes keep linear-slot components: placement composition and the
///     skin-lane measurement's pose proxy. A copy that dropped the form would rebuild the node matrix-only with the same
///     rest matrix, and the node's own channels would then fail validation with the standard message.
/// </summary>
public sealed class SceneLinearTrsCopySiteTests
{
    private const string MatrixOnlyChannels =
        "Transform channels require explicit authored base components; matrix decomposition is not implicit.";

    private const string PelvisExtras = "{\"slot\":\"stored\"}";
    private static readonly float NegativeZero = BitConverter.Int32BitsToSingle(int.MinValue);

    /// <summary>
    ///     Each placement's copy of the linear-slot node keeps the stored translation, slot and scale bit for bit
    ///     (negative zeros included), its exact rest matrix and every instance field, while its children, mesh and
    ///     channels move to the placement's indices; composition validates the result, so the node's rotation and
    ///     translation channels still find their component base. Controls: a copy that dropped the form fails that
    ///     validation (see <see cref="DroppingTheFormFailsWithTheStandardMessage" />), and one rebuilt from the rest
    ///     matrix with unit scale would differ in the slot and scale bits, because the stored scale is 2.
    /// </summary>
    [Fact]
    public void CompositionKeepsLinearSlotComponentsAndInstanceFields()
    {
        var token = TestContext.Current.CancellationToken;
        var source = ComposerSource();
        var original = source.Nodes[1];
        Assert.NotNull(original.LocalLinearTrs);
        var stored = original.LocalLinearTrs.Value;
        Assert.Equal(int.MinValue, BitConverter.SingleToInt32Bits(stored.Translation.X));
        Assert.Equal(int.MinValue, BitConverter.SingleToInt32Bits(stored.RotationSlot.M12));

        var composed = ModelSceneComposer.Compose("placements",
        [
            new ModelScenePlacement("left", source, Matrix4x4.Identity),
            new ModelScenePlacement("right", source, Matrix4x4.CreateTranslation(20, 0, 0))
        ], SceneUnits.Unknown, cancellationToken: token);

        Assert.Equal(2, composed.Placements.Count);
        foreach (var map in composed.Placements)
        {
            var copied = composed.Document.Nodes[map.NodeOffset + 1];
            Assert.NotNull(copied.LocalLinearTrs);
            Assert.Equal(Bits(stored), Bits(copied.LocalLinearTrs.Value));
            Assert.Equal(Bits(original.LocalTransform), Bits(copied.LocalTransform));
            Assert.Null(copied.LocalTrs);
            Assert.Null(copied.Granny2Transform);
            Assert.Equal(new[] { map.NodeOffset + 2 }, copied.Children);
            Assert.Equal(map.MeshOffset, copied.MeshIndex);
            Assert.False(copied.Visible);
            Assert.Equal(SceneNodeRole.Joint, copied.Role);
            Assert.Same(original.Billboard, copied.Billboard);
            Assert.Same(original.RestPoseProvenance, copied.RestPoseProvenance);
            Assert.Equal(PelvisExtras, copied.ExtrasJson);
            Assert.Equal(SceneWorldComposition.Standard, copied.WorldComposition);
            Assert.Null(copied.RigidSkinBinding);
            var clip = composed.Document.Animations[map.AnimationOffset];
            Assert.Equal(2, clip.TransformTracks.Count);
            Assert.All(clip.TransformTracks, track => Assert.Equal(map.NodeOffset + 1, track.NodeIndex));
        }
    }

    /// <summary>
    ///     The pose proxy keeps the linear-slot joint j, so the measurement evaluates its exact rest and its channels.
    ///     Vertex 0 at (1, 0, 0) follows j, whose stored slot rows are (1, 0.5, 0), (0, 1, 0), (0, 0, 1); the
    ///     replacement moves it to the identity joint k, so with identity inverse binds the distance is
    ///     |v0 * W_j - (1, 0, 0)|. At rest W_j is the stored slot: (1, 0.5, 0), distance 0.5. A constant half turn about
    ///     +Z replaces the slot: (-1, 0, 0), distance 2. A translation to (0, 0, 3) keeps the slot: (1, 0.5, 3), distance
    ///     sqrt(9.25). Every product is exact in Float32 and binary64. Controls: a proxy that dropped the form measures
    ///     nothing (see <see cref="DroppingTheFormFailsWithTheStandardMessage" />); keeping the slot under the turn gives
    ///     0.5, composing the slot with the turn gives sqrt(4.25), and a placeholder identity rotation in the translation
    ///     clip gives 3.
    /// </summary>
    /// <param name="clip">The measured clip, or null for the rest pose.</param>
    /// <param name="seconds">The clip input time.</param>
    /// <param name="expectedSquared">The square of the expected distance.</param>
    [Theory]
    [InlineData(null, 0f, .25)]
    [InlineData(0, 0f, 4.0)]
    [InlineData(1, 1f, 9.25)]
    public void SkinLaneMeasurementEvaluatesTheLinearSlotJoint(int? clip, float seconds, double expectedSquared)
    {
        var evidence = Assert.Single(SceneSkinLaneDisplacement.Measure(Rig(), [Replacement()],
            [new SceneSkinPoseSample(clip, seconds)], long.MaxValue, TestContext.Current.CancellationToken));

        Assert.True(evidence.IsMeasured, evidence.Failure);
        Assert.Equal(Math.Sqrt(expectedSquared), evidence.MaximumDistance);
    }

    /// <summary>
    ///     Control: rebuilt matrix-only with its bit-identical rest matrix, as a copy that dropped the form would, the
    ///     node's own channels fail pose validation with the standard message; the skin-lane measurement then measures
    ///     nothing and states that message, and composition refuses the source. The linear-slot rig passes the same
    ///     validation, so the declaration, not the matrix value, admits the channels.
    /// </summary>
    [Fact]
    public void DroppingTheFormFailsWithTheStandardMessage()
    {
        var token = TestContext.Current.CancellationToken;
        var linear = Rig();
        var demoted = Rig(true);
        Assert.Equal(Bits(linear.Nodes[1].LocalTransform), Bits(demoted.Nodes[1].LocalTransform));
        Assert.Null(demoted.Nodes[1].LocalLinearTrs);

        SceneValidation.ValidatePose(linear, token);
        Assert.Equal(MatrixOnlyChannels,
            Assert.Throws<InvalidDataException>(() => SceneValidation.ValidatePose(demoted, token)).Message);
        var failed = Assert.Single(SceneSkinLaneDisplacement.Measure(demoted, [Replacement()],
            [new SceneSkinPoseSample(null, 0)], long.MaxValue, token));
        Assert.False(failed.IsMeasured);
        Assert.Equal("The pose evaluator rejects the document's pose data: " + MatrixOnlyChannels, failed.Failure);
        Assert.Equal(MatrixOnlyChannels, Assert.Throws<InvalidDataException>(() => ModelSceneComposer.Compose(
            "demoted", [new ModelScenePlacement("only", ComposerSource(true), Matrix4x4.Identity)],
            SceneUnits.Unknown, cancellationToken: token)).Message);
    }

    /// <summary>
    ///     Builds the composition source: an identity root, the linear-slot node 1 with a mesh, a child and every instance
    ///     field a copy must keep, and one clip that drives its rotation and translation.
    /// </summary>
    /// <param name="demoted">Rebuilds node 1 matrix-only with the same rest matrix and fields.</param>
    /// <returns>An immutable source document.</returns>
    private static ModelDocument ComposerSource(bool demoted = false)
    {
        var identity = new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
        var slot = new Matrix4x4(1, NegativeZero, .25f, 0, 0, 1.5f, 0, 0, -.5f, 0, 1, 0, 0, 0, 0, 1);
        var components = new SceneLinearTrs(new Vector3(NegativeZero, 2.5f, -3), slot, new Vector3(2));
        var billboard = new SceneBillboard(SceneBillboardAim.CameraPlane, null, true, Vector3.Zero, Vector3.Zero,
            front: Vector3.UnitZ, up: Vector3.UnitY, roll: SceneBillboardRoll.Camera);
        var provenance = new SceneRestPoseProvenance(SceneValueProvenance.Authored, evidence: "stored slot");
        var pelvis = demoted
            ? new SceneNode("pelvis", components.ToMatrix(), [2], 0, PelvisExtras)
            {
                Visible = false, Role = SceneNodeRole.Joint, Billboard = billboard, RestPoseProvenance = provenance
            }
            : new SceneNode("pelvis", components, [2], 0, PelvisExtras)
            {
                Visible = false, Role = SceneNodeRole.Joint, Billboard = billboard, RestPoseProvenance = provenance
            };
        var clip = new SceneAnimation("swim", [], transformTracks:
        [
            new SceneTransformTrack(1, SceneTransformProperty.Rotation, [0, 1], [0, 0, 0, 1, 0, 0, 1, 0]),
            new SceneTransformTrack(1, SceneTransformProperty.Translation, [0, 1], [0, 2.5f, -3, 0, 2.5f, -1])
        ]);
        return new ModelDocument("fixture", "linear-slot composition", [new SceneDefinition("scene", [0])],
            [new SceneNode("root", identity, [1]), pelvis, new SceneNode("child", identity)],
            [new SceneMesh("mesh", [SceneTriangleInspectionTestScenes.Triangle(0)])], animations: [clip]);
    }

    /// <summary>
    ///     Builds the skin rig: root 0 over the linear-slot joint j (node 1), the identity joint k (node 2) and the mesh
    ///     node 3, identity inverse binds, and two clips on j: a constant half turn about +Z, and a translation from the
    ///     origin to (0, 0, 3) over one second.
    /// </summary>
    /// <param name="demoted">Rebuilds joint j matrix-only with the same rest matrix, as a form-dropping copy would.</param>
    /// <returns>An immutable document that passes pose validation unless demoted.</returns>
    private static ModelDocument Rig(bool demoted = false)
    {
        var identity = new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
        var joint = new SceneLinearTrs(Vector3.Zero,
            new Matrix4x4(1, .5f, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1), Vector3.One);
        SceneVertex[] vertices =
        [
            new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitZ, Vector3.UnitZ, Vector4.One, Vector2.Zero)
        ];
        var primitive = new ScenePrimitive("triangle", vertices, [0, 1, 2],
            skinInfluences: new SceneSkinInfluences(1, [0, 1, 1], [1, 1, 1]));
        var turn = new SceneAnimation("turn", [], transformTracks:
        [
            new SceneTransformTrack(1, SceneTransformProperty.Rotation, [], [],
                state: SceneAnimationChannelState.Constant, staticValue: [0, 0, 1, 0])
        ]);
        var slide = new SceneAnimation("slide", [], transformTracks:
            [new SceneTransformTrack(1, SceneTransformProperty.Translation, [0, 1], [0, 0, 0, 0, 0, 3])]);
        return new ModelDocument("fixture", "linear-slot lanes", [new SceneDefinition("scene", [0])],
            [
                new SceneNode("root", identity, [1, 2, 3]),
                demoted ? new SceneNode("j", joint.ToMatrix()) : new SceneNode("j", joint),
                new SceneNode("k", identity),
                new SceneNode("mesh", identity, meshIndex: 0, skinIndex: 0)
            ],
            [new SceneMesh("mesh", [primitive])], animations: [turn, slide],
            skins: [new SceneSkin("skin", [1, 2], [Matrix4x4.Identity, Matrix4x4.Identity], 0)]);
    }

    /// <summary>Moves vertex 0 from palette joint 0 (j) to joint 1 (k), applied as stored; other lanes are unchanged.</summary>
    /// <returns>A replacement covering the primitive's whole vertex domain.</returns>
    private static SceneSkinLaneReplacement Replacement()
    {
        return new SceneSkinLaneReplacement(0, 0, new SceneSkinInfluences(1, [1, 1, 1], [1, 1, 1]), [0], false);
    }

    /// <summary>The raw bits of the stored translation, the sixteen slot elements and the stored scale.</summary>
    /// <param name="value">The components to read.</param>
    /// <returns>Twenty-two raw Float32 bit patterns, so signed zeros compare unequal.</returns>
    private static int[] Bits(SceneLinearTrs value)
    {
        return [.. Bits(value.Translation), .. Bits(value.RotationSlot), .. Bits(value.Scale)];
    }

    /// <summary>The raw bits of a vector's three components.</summary>
    /// <param name="value">The vector to read.</param>
    /// <returns>Three raw Float32 bit patterns.</returns>
    private static int[] Bits(Vector3 value)
    {
        return
        [
            BitConverter.SingleToInt32Bits(value.X), BitConverter.SingleToInt32Bits(value.Y),
            BitConverter.SingleToInt32Bits(value.Z)
        ];
    }

    /// <summary>The raw bits of a matrix's sixteen elements in row-major order.</summary>
    /// <param name="value">The matrix to read.</param>
    /// <returns>Sixteen raw Float32 bit patterns.</returns>
    private static int[] Bits(Matrix4x4 value)
    {
        var bits = new int[16];
        for (var index = 0; index < bits.Length; index++)
        {
            bits[index] = BitConverter.SingleToInt32Bits(value[index / 4, index % 4]);
        }

        return bits;
    }
}
