// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Xunit;
using static Slfx77.Multitool.Core.Tests.SceneTriangleInspectionTestScenes;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Exercises admitted billboard translation through real animation sampling and camera presentation.</summary>
public sealed class SceneBillboardAnimationTests
{
    /// <summary>Direct and ancestor translation move the facing pivot without accumulating corrections on seek or replay.</summary>
    /// <param name="ancestor">Whether the translating track targets the card's parent.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TranslationMovesFacingPivotAndChildrenWithoutChangingPose(bool ancestor)
    {
        var card = new SceneNode("card", new SceneTrs(new Vector3(1, 2, 3),
                Quaternion.CreateFromAxisAngle(Vector3.UnitY, .6f),
                new Vector3(2, 3, 4)), [ancestor ? 2 : 1], 0,
            presentation: new SceneNodePresentation(billboard: SceneBillboardMode.CameraPlane));
        SceneNode[] nodes = ancestor
            ?
            [
                new SceneNode("parent", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), [1]), card,
                new SceneNode("child", Matrix4x4.CreateTranslation(1, 0, 0))
            ]
            : [card, new SceneNode("child", Matrix4x4.CreateTranslation(1, 0, 0))];
        var translation = new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1],
            ancestor ? [0, 0, 0, 4, 0, 0] : [1, 2, 3, 5, 2, 3]);
        var document = Document(nodes, new SceneAnimation("move", [], transformTracks: [translation]));
        var (evaluator, pose) = Rest(document);
        var presentation = new ScenePresentationWorkspace(document, 0, TestContext.Current.CancellationToken);
        var frame = Frame(new Vector3(0, 0, 20), Vector3.UnitX);
        var cardIndex = ancestor ? 1 : 0;
        var provider = Provider(pose);
        Vector3? firstSample = null;

        foreach (var time in new[] { 0f, .5f, 1f, .5f, 0f })
        {
            evaluator.EvaluateClip(pose, 0, time, TestContext.Current.CancellationToken);
            var uncorrected = pose.GetWorldPositions(0).ToArray();
            var world = pose.WorldMatrices.ToArray();
            var version = pose.Version;
            presentation.Update(pose, frame, TestContext.Current.CancellationToken);
            var pivot = new Vector3(1 + 4 * time, 2, 3);
            Near(pivot, presentation.GetWorldTransform(cardIndex).Translation);
            Near(pivot + new Vector3(0, -2, 0), presentation.GetWorldTransform(cardIndex + 1).Translation);
            var vertex = Vector3.Transform(pose.GetWorldPositions(0).Span[0],
                presentation.GetWorldCorrection(cardIndex));
            Near(pivot + new Vector3(-3, 2, 0), vertex);
            if (time == 1)
            {
                var ray = Frame(pivot + new Vector3(0, 0, 10), Vector3.UnitY).CreateRay(new Vector2(.5f));
                var hit = Assert.Single(provider.Query(new SceneTriangleInspectionRequest(provider.Domain, pose,
                    pose.Version, ray,
                    InspectionTriangleFaces.Both, presentation), TestContext.Current.CancellationToken));
                Assert.Equal(cardIndex, provider.GetNodeIndex(hit.Target));
                Assert.Equal(InspectionHitKind.PosedTriangle, hit.Kind);
                Assert.Equal(0, hit.PrimitiveIndex);
                Assert.Equal(0, hit.TriangleIndex);
                Near(pivot, hit.Position!.Value);
                var oldRay = Frame(new Vector3(1, 2, 13), Vector3.UnitY).CreateRay(new Vector2(.5f));
                Assert.Empty(provider.Query(new SceneTriangleInspectionRequest(provider.Domain, pose, pose.Version,
                    oldRay,
                    InspectionTriangleFaces.Both, presentation), TestContext.Current.CancellationToken));
            }

            if (time == 0)
            {
                if (firstSample is { } prior)
                {
                    Assert.Equal(prior, vertex);
                }
                else
                {
                    firstSample = vertex;
                }
            }

            Assert.Equal(uncorrected, pose.GetWorldPositions(0).ToArray());
            Assert.Equal(world, pose.WorldMatrices.ToArray());
            Assert.Equal(version, pose.Version);
        }

        Assert.Equal(new Vector3(1, 2, 3), card.LocalTransform.Translation);
    }

    /// <summary>Supported matrix samplers preserve their distinct key policies while facing follows the sampled origin.</summary>
    /// <param name="interpolation">The exact original key policy.</param>
    /// <param name="firstZ">Expected sampled origin at half a second.</param>
    /// <param name="secondZ">Expected sampled origin at one and a half seconds.</param>
    [Theory]
    [InlineData(SceneMatrixInterpolation.PreviousKey, 0f, 4f)]
    [InlineData(SceneMatrixInterpolation.NextKey, 4f, 8f)]
    [InlineData(SceneMatrixInterpolation.LinearClamped, 2f, 6f)]
    public void TranslationMatrixPoliciesRetainScaleAndMovingAxialFacing(SceneMatrixInterpolation interpolation,
        float firstZ, float secondZ)
    {
        var authored = Matrix4x4.CreateScale(2, 3, 4) * Matrix4x4.CreateRotationY(.4f);
        var second = authored;
        second.Translation = new Vector3(0, 0, 4);
        var third = authored;
        third.Translation = new Vector3(0, 0, 8);
        var track = new SceneMatrixTrack(0, [0, 1, 2], [authored, second, third], interpolation);
        var document = Document([
            new SceneNode("card", authored, meshIndex: 0,
                presentation: new SceneNodePresentation(billboard: SceneBillboardMode.AxialY))
        ], new SceneAnimation("matrix", [], matrixTracks: [track]));
        var (evaluator, pose) = Rest(document);
        var presentation = new ScenePresentationWorkspace(document, 0, TestContext.Current.CancellationToken);
        var frame = Frame(new Vector3(10, 0, 0), Vector3.UnitY);
        Vector3? original = null;
        foreach (var (time, z) in new[] { (.5f, firstZ), (1.5f, secondZ), (.5f, firstZ) })
        {
            evaluator.EvaluateClip(pose, 0, time, TestContext.Current.CancellationToken);
            presentation.Update(pose, frame, TestContext.Current.CancellationToken);
            var pivot = new Vector3(0, 0, z);
            var normal = Vector3.Normalize(new Vector3(10, 0, -z));
            var right = Vector3.Cross(Vector3.UnitY, normal);
            var actual = presentation.GetWorldTransform(0);
            Near(pivot, actual.Translation);
            Near(4 * normal, Vector3.TransformNormal(Vector3.UnitZ, actual));
            var vertex = Vector3.Transform(pose.GetWorldPositions(0).Span[0], presentation.GetWorldCorrection(0));
            Near(pivot - 2 * right - 3 * Vector3.UnitY, vertex);
            if (time == .5f)
            {
                if (original is { } prior)
                {
                    Assert.Equal(prior, vertex);
                }
                else
                {
                    original = vertex;
                }
            }
        }

        Assert.Equal(authored, document.Nodes[0].LocalTransform);
        Assert.Equal(second, track.Matrices[1]);
    }

    /// <summary>A translation-only post-basis offsets the sampled pivot without changing authored scale or source components.</summary>
    [Fact]
    public void TranslationBasisAppliesOnceAfterComponentSampling()
    {
        var trs = new SceneTrs(Vector3.Zero, Quaternion.CreateFromAxisAngle(Vector3.UnitZ, .5f), new Vector3(2, 3, 4));
        var document = Document(
            [
                new SceneNode("card", trs, meshIndex: 0,
                    presentation: new SceneNodePresentation(billboard: SceneBillboardMode.CameraPlane))
            ],
            new SceneAnimation("offset", [], transformTracks: [Translation()],
                transformBases: [new SceneTransformBasis(0, Matrix4x4.CreateTranslation(5, 6, 7))]));
        var (evaluator, pose) = Rest(document);
        var presentation = new ScenePresentationWorkspace(document, 0, TestContext.Current.CancellationToken);
        var frame = Frame(new Vector3(0, 0, 20), Vector3.UnitY);
        foreach (var time in new[] { 0f, 1f, .25f, 0f })
        {
            evaluator.EvaluateClip(pose, 0, time, TestContext.Current.CancellationToken);
            presentation.Update(pose, frame, TestContext.Current.CancellationToken);
            var pivot = new Vector3(5 + 4 * time, 6, 7);
            Near(pivot, presentation.GetWorldTransform(0).Translation);
            Near(pivot + new Vector3(-2, -3, 0),
                Vector3.Transform(pose.GetWorldPositions(0).Span[0], presentation.GetWorldCorrection(0)));
        }

        Assert.Equal(trs.ToMatrix(), document.Nodes[0].LocalTransform);
    }

    /// <summary>Nontranslation component animation in an effect's ancestry remains an explicit unsupported path.</summary>
    /// <param name="rotation">Whether the rejected channel changes rotation instead of scale.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RotationAndScaleAncestryRemainRejected(bool rotation)
    {
        var track = rotation
            ? new SceneTransformTrack(0, SceneTransformProperty.Rotation, [0, 1], [0, 0, 0, 1, 0, 0, 1, 0])
            : new SceneTransformTrack(0, SceneTransformProperty.Scale, [0, 1], [1, 1, 1, 2, 1, 1]);
        var document = Document([
                new SceneNode("parent", IdentityTrs(), [1]),
                new SceneNode("card", Matrix4x4.Identity, meshIndex: 0,
                    presentation: new SceneNodePresentation(billboard: SceneBillboardMode.CameraPlane))
            ],
            new SceneAnimation("unsupported", [], transformTracks: [track]));
        Assert.Throws<NotSupportedException>(() =>
            new ScenePresentationWorkspace(document, 0, TestContext.Current.CancellationToken));
    }

    /// <summary>Every matrix key must preserve the exact authored nontranslation lanes, including tiny scale differences.</summary>
    /// <param name="rotation">Whether to introduce rotation or a one-ULP scale change in the final key.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MatrixLaneChangesAreRejectedEvenWhenOnlyLastKeyDiffers(bool rotation)
    {
        var changed = rotation ? Matrix4x4.CreateRotationY(.1f) : Matrix4x4.Identity;
        if (!rotation)
        {
            changed.M11 = float.BitIncrement(1);
        }

        changed.Translation = new Vector3(0, 0, 4);
        var document = Document([Card()], new SceneAnimation("unsupported", [], matrixTracks:
            [new SceneMatrixTrack(0, [0, 1], [Matrix4x4.Identity, changed], SceneMatrixInterpolation.LinearClamped)]));
        Assert.Throws<NotSupportedException>(() =>
            new ScenePresentationWorkspace(document, 0, TestContext.Current.CancellationToken));
    }

    /// <summary>A post-basis containing a rotation or scale cannot be admitted as a mere translation offset.</summary>
    /// <param name="rotation">Whether the basis changes orientation or scale.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void NontranslationBasisRemainsRejected(bool rotation)
    {
        var basis = rotation ? Matrix4x4.CreateRotationY(.1f) : Matrix4x4.CreateScale(2, 1, 1);
        basis.Translation = new Vector3(3, 4, 5);
        var document = Document([Card()],
            new SceneAnimation("unsupported", [], transformTracks: [Translation()],
                transformBases: [new SceneTransformBasis(0, basis)]));
        Assert.Throws<NotSupportedException>(() =>
            new ScenePresentationWorkspace(document, 0, TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     An undefined matrix policy fails structural validation instead of being treated as translation-safe
    ///     interpolation.
    /// </summary>
    [Fact]
    public void UnknownMatrixInterpolationDoesNotAcquireLinearBehavior()
    {
        var document = Document([Card()], new SceneAnimation("unknown", [], matrixTracks:
        [
            new SceneMatrixTrack(0, [0, 1], [Matrix4x4.Identity, Matrix4x4.CreateTranslation(1, 0, 0)],
                (SceneMatrixInterpolation)999)
        ]));
        Assert.Throws<InvalidDataException>(() =>
            new ScenePresentationWorkspace(document, 0, TestContext.Current.CancellationToken));
    }

    /// <summary>Unproven extrapolated samplers retain fallback even when their supplied keys happen to be identical.</summary>
    /// <param name="interpolation">The source policy whose full interval has not been admitted.</param>
    [Theory]
    [InlineData(SceneMatrixInterpolation.LinearExtrapolatedEnd)]
    [InlineData(SceneMatrixInterpolation.QuadraticGranny2)]
    public void UnadmittedMatrixPoliciesRemainRejectedForConstantKeys(SceneMatrixInterpolation interpolation)
    {
        var document = Document([Card()], new SceneAnimation("unsupported", [], matrixTracks:
        [
            new SceneMatrixTrack(0, [0, 1, 2], [Matrix4x4.Identity, Matrix4x4.Identity, Matrix4x4.Identity],
                interpolation)
        ]));
        Assert.Throws<NotSupportedException>(() =>
            new ScenePresentationWorkspace(document, 0, TestContext.Current.CancellationToken));
    }

    /// <summary>Unsupported animation on an unselected billboard does not block an independent selected scene.</summary>
    [Fact]
    public void AdmissionUsesSelectedSceneRatherThanUnrelatedBillboard()
    {
        var document = new ModelDocument("fixture", "scenes",
            [new SceneDefinition("ordinary", [0]), new SceneDefinition("effect", [1])],
            [new SceneNode("ordinary", Matrix4x4.Identity, meshIndex: 0), Card()],
            [new SceneMesh("mesh", [Triangle(0)])], animations:
            [
                new SceneAnimation("scale", [],
                    transformTracks:
                    [new SceneTransformTrack(1, SceneTransformProperty.Scale, [0, 1], [1, 1, 1, 2, 1, 1])])
            ]);
        var (_, pose) = Rest(document);
        var presentation = new ScenePresentationWorkspace(document, 0, TestContext.Current.CancellationToken);
        presentation.Update(pose, Frame(new Vector3(0, 0, 20), Vector3.UnitY), TestContext.Current.CancellationToken);
        Assert.False(presentation.IsBillboard(1));
        Assert.True(presentation.HasFrameableGeometry);
        Assert.Throws<NotSupportedException>(() =>
            new ScenePresentationWorkspace(document, 1, TestContext.Current.CancellationToken));
    }

    /// <summary>Cancellation while preparing an animated camera update preserves the last complete presentation.</summary>
    [Fact]
    public void CanceledAnimatedUpdatePreservesPublishedCameraAndGeometry()
    {
        var document = Document([Card()], new SceneAnimation("move", [], transformTracks: [Translation()]));
        var (evaluator, pose) = Rest(document);
        evaluator.EvaluateClip(pose, 0, .5f, TestContext.Current.CancellationToken);
        var presentation = new ScenePresentationWorkspace(document, 0, TestContext.Current.CancellationToken);
        var frame = Frame(new Vector3(0, 0, 20), Vector3.UnitY);
        presentation.Update(pose, frame, TestContext.Current.CancellationToken);
        var original = presentation.GetWorldTransform(0);
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            presentation.Update(pose, Frame(new Vector3(10, 0, 0), Vector3.UnitX), canceled.Token));
        Assert.Equal(1, presentation.Version);
        Assert.Same(frame, presentation.Camera);
        Assert.Equal(original, presentation.GetWorldTransform(0));
        Assert.Throws<OperationCanceledException>(() => new ScenePresentationWorkspace(document, 0, canceled.Token));
    }

    /// <summary>Creates an explicit identity component basis required by transform-channel validation.</summary>
    private static SceneTrs IdentityTrs()
    {
        return new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
    }

    /// <summary>Creates an indexed camera-plane card with explicit authored local components.</summary>
    private static SceneNode Card()
    {
        return new SceneNode("card", IdentityTrs(), meshIndex: 0,
            presentation: new SceneNodePresentation(billboard: SceneBillboardMode.CameraPlane));
    }

    /// <summary>Creates a linear source translation from zero to four units along X.</summary>
    private static SceneTransformTrack Translation()
    {
        return new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1], [0, 0, 0, 4, 0, 0]);
    }

    /// <summary>Creates one indexed triangle, the supplied hierarchy, and one unchanged authored clip.</summary>
    /// <param name="nodes">The complete source node domain rooted at zero.</param>
    /// <param name="animation">The exact clip to exercise through the evaluator.</param>
    private static ModelDocument Document(IEnumerable<SceneNode> nodes, SceneAnimation animation)
    {
        return new ModelDocument("fixture", "billboard animation",
            [new SceneDefinition("scene", [0])], nodes, [new SceneMesh("mesh", [Triangle(0)])],
            animations: [animation]);
    }

    /// <summary>Creates a complete camera with explicit roll and a fixed negative-Z viewing axis.</summary>
    /// <param name="eye">The actual camera eye used by axial facing.</param>
    /// <param name="up">The camera roll reference used by camera-plane facing.</param>
    private static CameraFrame Frame(Vector3 eye, Vector3 up)
    {
        return new CameraFrame(new CameraPose(eye, -Vector3.UnitZ, up), CameraLens.Perspective(1, .1f, 100), 1);
    }

    /// <summary>Compares independent geometric expectations within a Float32 arithmetic tolerance.</summary>
    /// <param name="expected">The expected point or direction.</param>
    /// <param name="actual">The evaluated or camera-presented value.</param>
    private static void Near(Vector3 expected, Vector3 actual)
    {
        Assert.InRange(Vector3.Distance(expected, actual), 0, .0001f);
    }
}
