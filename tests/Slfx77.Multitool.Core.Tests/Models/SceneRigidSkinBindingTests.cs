// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks rigid palette attachments through validation, native composition and published pose lifetimes.</summary>
public sealed class SceneRigidSkinBindingTests
{
    private const float Large = 16777216;

    /// <summary>Rigid worlds use current native flags, publish before descendants, and reset across both pose banks.</summary>
    /// <param name="precision">The explicitly retained Granny arithmetic precision.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public async Task NativeAttachmentsFollowPaletteClipsLayersResetAndCancellation(SceneGranny2Precision precision)
    {
        var token = TestContext.Current.CancellationToken;
        var document = NativeDocument(precision, token);
        SceneValidation.ValidateStructure(document, token);
        SceneValidation.ValidatePose(document, token);
        var evaluator = new ScenePoseEvaluator(document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        using var canceled = new CancellationTokenSource();
        await canceled.CancelAsync();
        Assert.Throws<OperationCanceledException>(() => evaluator.EvaluateRest(pose, canceled.Token));
        Assert.False(pose.HasPose);
        Assert.Equal(0, pose.Version);
        for (var repeat = 0; repeat < 2; repeat++)
        {
            evaluator.EvaluateRest(pose, token);
            AssertNativeAttachment(pose, 0);
            evaluator.EvaluateClip(pose, 0, 0, token);
            AssertNativeAttachment(pose, 2);
            var world = pose.WorldMatrices.ToArray();
            var positions = pose.GetWorldPositions(0).ToArray();
            var palette = pose.GetSkinMatrices(0).ToArray();
            var version = pose.Version;
            Assert.Throws<OperationCanceledException>(() => evaluator.EvaluateRest(pose, canceled.Token));
            Assert.Throws<OperationCanceledException>(() => evaluator.EvaluateClip(pose, 1, 0, canceled.Token));
            Assert.Equal(version, pose.Version);
            Assert.Equal(world, pose.WorldMatrices.ToArray());
            Assert.Equal(positions, pose.GetWorldPositions(0).ToArray());
            Assert.Equal(palette, pose.GetSkinMatrices(0).ToArray());
            Assert.Equal(0, pose.ClipIndex);
            evaluator.EvaluateClip(pose, 1, 0, token);
            AssertNativeAttachment(pose, 0);
            evaluator.EvaluateClip(pose, 0, 0, token);
            evaluator.EvaluateClip(pose, 2, 0, token);
            AssertNativeAttachment(pose, 0);
            evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, 0)], 0, token);
            AssertNativeAttachment(pose, 2);
            Assert.True(pose.IsLayeredPose);
            evaluator.EvaluateLayers(pose, [], 0, token);
            AssertNativeAttachment(pose, 0);
            evaluator.EvaluateClip(pose, 0, 0, token);
            evaluator.EvaluateRest(pose, token);
            AssertNativeAttachment(pose, 0);
            Assert.Null(pose.ClipIndex);
        }

        Assert.Equal(new SceneRigidSkinBinding(0, 0), document.Nodes[2].RigidSkinBinding);
        Assert.Null(document.Nodes[2].SkinIndex);
        Assert.Null(document.Meshes[0].Primitives[0].SkinInfluences);
    }

    /// <summary>Ordinary palettes retain authored inverse binds or explicitly select joint-local identity semantics.</summary>
    /// <param name="jointLocal">Whether the source explicitly omits inverse binds in joint-local mode.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OrdinaryBindingsRetainTheirBindModeAndRequireLegacyLowering(bool jointLocal)
    {
        var token = TestContext.Current.CancellationToken;
        var skin = jointLocal
            ? new SceneSkin("skin", [0], [], 0) { BindMode = SceneSkinBindMode.JointLocalIdentity }
            : new SceneSkin("skin", [0], [Matrix4x4.CreateTranslation(-1, -2, -3)], 0);
        var document = OrdinaryDocument(skin: skin);
        SceneValidation.ValidateStructure(document, token);
        Assert.Throws<InvalidDataException>(() => SceneValidation.Validate(document, token));
        if (jointLocal)
        {
            Assert.Throws<InvalidDataException>(() => SceneValidation.ValidatePose(document, token));
            Assert.Throws<InvalidDataException>(() => new ScenePoseEvaluator(document, token));
        }
        else
        {
            SceneValidation.ValidatePose(document, token);
        }

        var evaluator = jointLocal
            ? ScenePoseEvaluator.CreateSourceSpace(document, token)
            : new ScenePoseEvaluator(document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);
        var expected = Matrix4x4.CreateScale(2, 3, 4);
        expected.Translation = jointLocal ? new Vector3(10, 20, 30) : new Vector3(8, 14, 18);
        Assert.Equal(expected, pose.WorldMatrices.Span[1]);
        Assert.Equal(expected, pose.GetSkinMatrices(0).Span[0]);
        Assert.Equal(expected.Translation, pose.GetWorldPositions(0).Span[0]);
        Assert.Equal(expected.Translation + new Vector3(0, 3, 0), pose.WorldMatrices.Span[2].Translation);
        Assert.Equal(jointLocal ? 0 : 1, document.Skins[0].InverseBindMatrices.Count);
    }

    /// <summary>Invalid identities, geometry and competing rest-transform declarations are rejected before evaluation.</summary>
    /// <param name="fault">The single malformed attachment declaration.</param>
    [Theory]
    [InlineData("negative-skin")]
    [InlineData("missing-skin")]
    [InlineData("negative-joint")]
    [InlineData("missing-joint")]
    [InlineData("different-parent")]
    [InlineData("missing-mesh")]
    [InlineData("nonidentity-local")]
    [InlineData("authored-trs")]
    [InlineData("native-rest")]
    [InlineData("world-policy")]
    [InlineData("node-skin")]
    [InlineData("missing-parent")]
    public void MalformedAttachmentsAreRejected(string fault)
    {
        var binding = fault switch
        {
            "negative-skin" => new SceneRigidSkinBinding(-1, 0),
            "missing-skin" => new SceneRigidSkinBinding(1, 0),
            "negative-joint" => new SceneRigidSkinBinding(0, -1),
            "missing-joint" => new SceneRigidSkinBinding(0, 1),
            _ => new SceneRigidSkinBinding(0, 0)
        };
        var bound = fault switch
        {
            "missing-mesh" => new SceneNode("rigid", Matrix4x4.Identity, [2]) { RigidSkinBinding = binding },
            "nonidentity-local" => new SceneNode("rigid", Matrix4x4.CreateTranslation(1, 0, 0), [2], 0)
                { RigidSkinBinding = binding },
            "authored-trs" => new SceneNode("rigid", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), [2],
                0) { RigidSkinBinding = binding },
            "native-rest" => new SceneNode("rigid", new SceneGranny2Frame(SceneGrannySrt.Identity,
                    SceneGranny2TransformComponents.None, SceneGranny2Precision.Pc24), [2], 0)
                { RigidSkinBinding = binding },
            "world-policy" => new SceneNode("rigid", Matrix4x4.Identity, [2], 0)
                { RigidSkinBinding = binding, WorldComposition = SceneWorldComposition.Granny1Pc53 },
            "node-skin" => new SceneNode("rigid", Matrix4x4.Identity, [2], 0, skinIndex: 0)
                { RigidSkinBinding = binding },
            _ => new SceneNode("rigid", Matrix4x4.Identity, [2], 0) { RigidSkinBinding = binding }
        };
        var skin = fault == "different-parent" ? new SceneSkin("skin", [2], [Matrix4x4.Identity], 0) : null;
        var document = OrdinaryDocument(bound, skin, detachedAttachment: fault == "missing-parent");
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<InvalidDataException>(() => SceneValidation.ValidateStructure(document, token));
        Assert.Throws<InvalidDataException>(() => SceneValidation.ValidatePose(document, token));
    }

    /// <summary>Channels cannot overwrite a rigid attachment's palette-owned transform.</summary>
    /// <param name="channel">The attempted competing transform channel family.</param>
    [Theory]
    [InlineData("transform")]
    [InlineData("matrix")]
    [InlineData("euler")]
    [InlineData("basis")]
    public void TransformChannelsCannotTargetAttachments(string channel)
    {
        var zero = new SceneCurve(1, [0], [0]);
        var animation = channel switch
        {
            "transform" => new SceneAnimation("conflict", [], transformTracks:
                [new SceneTransformTrack(1, SceneTransformProperty.Translation, [0], [0, 0, 0])]),
            "matrix" => new SceneAnimation("conflict", [], matrixTracks:
                [new SceneMatrixTrack(1, [0], [Matrix4x4.Identity], SceneMatrixInterpolation.PreviousKey)]),
            "euler" => new SceneAnimation("conflict", [], eulerRotationTracks:
                [new SceneEulerRotationTrack(1, SceneEulerOrder.Xyz, zero, zero, zero)]),
            _ => new SceneAnimation("conflict", [], transformBases: [new SceneTransformBasis(1, Matrix4x4.Identity)])
        };
        var document = OrdinaryDocument(animations: [animation]);
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<InvalidDataException>(() => SceneValidation.ValidateStructure(document, token));
        Assert.Throws<InvalidDataException>(() => SceneValidation.ValidatePose(document, token));
    }

    /// <summary>Morph and visibility tracks remain usable without taking ownership of the palette-driven world.</summary>
    [Fact]
    public void MorphAndVisibilityTracksRemainApplicable()
    {
        var token = TestContext.Current.CancellationToken;
        var animation = new SceneAnimation("appearance", [new SceneMorphTrack(1, 1, [0, 1], [0, 1])],
            propertyTracks:
            [
                new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.NodeVisibility, 1),
                    new SceneCurve(1, [0, 1], [1, 0], SceneInterpolation.Step))
            ]);
        var document = OrdinaryDocument(animations: [animation], morph: true);
        SceneValidation.ValidateStructure(document, token);
        SceneValidation.ValidatePose(document, token);
        var evaluator = new ScenePoseEvaluator(document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);
        var world = pose.WorldMatrices.Span[1];
        evaluator.EvaluateClip(pose, 0, 1, token);
        Assert.Equal(world, pose.WorldMatrices.Span[1]);
        Assert.Equal(new Vector3(8, 17, 18), pose.GetWorldPositions(0).Span[0]);
        Assert.False(pose.IsNodeVisible(1));
        evaluator.EvaluateRest(pose, token);
        Assert.Equal(new Vector3(8, 14, 18), pose.GetWorldPositions(0).Span[0]);
        Assert.True(pose.IsNodeVisible(1));
    }

    /// <summary>Creates native current-frame dispatch with a rigid mesh, descendant and separately skinned comparator.</summary>
    /// <param name="precision">The native precision used by rest and all original curves.</param>
    /// <param name="token">Cancellation for immutable source-curve preparation.</param>
    /// <returns>A document whose palette translation distinguishes native reduction orders.</returns>
    private static ModelDocument NativeDocument(SceneGranny2Precision precision, CancellationToken token)
    {
        var parent = new Matrix4x4(Large, 0, 0, 0, 1, 1, 0, 0, -Large, 0, 1, 0, 1, 0, 0, 1);
        var rest = new SceneGranny2Frame(SceneGrannySrt.Identity, SceneGranny2TransformComponents.None, precision);
        var scale = new SceneGranny2SrtCurve(SceneGrannySrt.Identity, null, null,
        [
            new SceneGrannyCurve(0, 3, [0], [1, 0, 0]), new SceneGrannyCurve(0, 3, [0], [0, 1, 0]),
            new SceneGrannyCurve(0, 3, [0], [0, 0, 1])
        ], precision, precision, token);
        var empty = new SceneGranny2SrtCurve(SceneGrannySrt.Identity, null, null, null, precision, precision, token);
        return new ModelDocument("fixture", "rigid-palette", [new SceneDefinition("scene", [0, 4])],
            [
                new SceneNode("parent", parent, [1]), new SceneNode("joint", rest, [2]),
                new SceneNode("rigid", Matrix4x4.Identity, [3], 0)
                    { RigidSkinBinding = new SceneRigidSkinBinding(0, 0) },
                new SceneNode("descendant", Matrix4x4.CreateTranslation(0, 1, 0)),
                new SceneNode("weighted", Matrix4x4.Identity, meshIndex: 1, skinIndex: 0)
            ],
            [new SceneMesh("rigid", [Triangle()]), new SceneMesh("weighted", [Triangle(true)])],
            animations:
            [
                new SceneAnimation("scale", [], matrixTracks: [new SceneMatrixTrack(1, scale)]),
                new SceneAnimation("present empty", [], matrixTracks: [new SceneMatrixTrack(1, empty)]),
                new SceneAnimation("omitted", [], clock: new SceneAnimationClock(1, 0, 0, 1, SceneAnimationCycle.Clamp))
            ],
            skins: [new SceneSkin("skin", [1], [Matrix4x4.CreateTranslation(1, 1, 1)], 1)]);
    }

    /// <summary>Checks independently derived palette arithmetic as visible positions and inherited child placement.</summary>
    /// <param name="pose">The published workspace under test.</param>
    /// <param name="translationX">Zero for the source SSE order or two after the sampled scale-bit dispatch.</param>
    private static void AssertNativeAttachment(ScenePoseWorkspace pose, float translationX)
    {
        // The source SSE reduction gives zero; x87's scale path gives two for this exact-integer fixture.
        var expected = new Matrix4x4(Large, 0, 0, 0, 1, 1, 0, 0, -Large, 0, 1, 0, translationX, 1, 1, 1);
        Assert.Equal(Matrix4x4.Identity, pose.LocalMatrices.Span[2]);
        Assert.Equal(expected, pose.WorldMatrices.Span[2]);
        Assert.Equal(expected, pose.GetSkinMatrices(0).Span[0]);
        var child = expected;
        child.Translation = new Vector3(translationX + 1, 2, 1);
        Assert.Equal(child, pose.WorldMatrices.Span[3]);
        Assert.Equal(2, pose.Instances.Count);
        Assert.Equal(2, pose.Instances[0].NodeIndex);
        Assert.Equal(4, pose.Instances[1].NodeIndex);
        Vector3[] positions = [new(translationX, 1, 1), new(translationX + 1, 2, 1), new(translationX - Large, 1, 2)];
        Assert.Equal(positions, pose.GetWorldPositions(0).ToArray());
        Assert.Equal(positions, pose.GetWorldPositions(1).ToArray());
    }

    /// <summary>Creates a small ordinary palette document while retaining the requested malformed or animated input.</summary>
    /// <param name="bound">An optional replacement attachment node.</param>
    /// <param name="skin">An optional replacement palette.</param>
    /// <param name="animations">Optional source channels.</param>
    /// <param name="detachedAttachment">Whether the bound mesh incorrectly lacks an immediate parent.</param>
    /// <param name="morph">Whether the mesh supplies an independently driven appearance target.</param>
    /// <returns>A three-node document with a palette-owned mesh and an ordinary descendant.</returns>
    private static ModelDocument OrdinaryDocument(SceneNode? bound = null, SceneSkin? skin = null,
        IReadOnlyList<SceneAnimation>? animations = null, bool detachedAttachment = false, bool morph = false)
    {
        var joint = Matrix4x4.CreateScale(2, 3, 4);
        joint.Translation = new Vector3(10, 20, 30);
        return new ModelDocument("fixture", "ordinary-rigid-palette",
            [new SceneDefinition("scene", detachedAttachment ? [0, 1] : [0])],
            [
                new SceneNode("joint", joint, detachedAttachment ? [] : [1]), bound ??
                                                                              new SceneNode("rigid", Matrix4x4.Identity,
                                                                                  [2], 0)
                                                                              {
                                                                                  RigidSkinBinding =
                                                                                      new SceneRigidSkinBinding(0,
                                                                                          0)
                                                                              },
                new SceneNode("descendant", Matrix4x4.CreateTranslation(0, 1, 0))
            ],
            [new SceneMesh("mesh", [Triangle(morph: morph)])], animations: animations,
            skins: [skin ?? new SceneSkin("skin", [0], [Matrix4x4.CreateTranslation(-1, -2, -3)], 0)]);
    }

    /// <summary>Creates a triangle with optional explicit skin lanes and one simple independent morph.</summary>
    /// <param name="weighted">Whether every vertex addresses palette entry zero with full weight.</param>
    /// <param name="morph">Whether a unit-Y morph affects every vertex.</param>
    /// <returns>Complete owned geometry for one draw.</returns>
    private static ScenePrimitive Triangle(bool weighted = false, bool morph = false)
    {
        return new ScenePrimitive("triangle",
            [
                new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                new SceneVertex(Vector3.UnitZ, Vector3.UnitZ, Vector4.One, Vector2.Zero)
            ], [0, 1, 2],
            morphTargets: morph ? [new SceneMorphTarget("raise", [Vector3.UnitY, Vector3.UnitY, Vector3.UnitY])] : null,
            skinInfluences: weighted ? new SceneSkinInfluences(1, [0, 0, 0], [1, 1, 1]) : null);
    }
}
