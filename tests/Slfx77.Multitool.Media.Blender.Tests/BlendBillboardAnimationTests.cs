// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json;
using System.Text.RegularExpressions;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>
///     Native animation on and under camera-facing nodes: the controller/presentation split admits it, one typed case
///     (a basis-changing matrix on the camera-facing node itself) refuses the whole export, and the fidelity rows state
///     what the
///     split does and does not reproduce.
/// </summary>
/// <remarks>
///     Every admitted case here was refused or dropped before the split: rule A returned "Camera-dependent node
///     presentation requires separate Blender animation qualification." for any curve on a camera-facing node, and
///     <c>RequireNativeAncestry</c> threw for any animated transform under one.
/// </remarks>
public sealed class BlendBillboardAnimationTests
{
    private const float HalfPi = MathF.PI / 2;

    /// <summary>
    ///     The dlc05consoledamage01 shape: translation, scale and a constant Hermite XYZ Euler track on a billboard with
    ///     an unresolved rotation policy (no constraint), plus node visibility. The clip is Converted and packaged; the
    ///     billboard
    ///     row stays Degraded with the 180-degree hypothesis-free bound; no order row and no camera-facing clip row are
    ///     emitted
    ///     because no constraint exists.
    /// </summary>
    [Fact]
    public async Task SelfAnimatedUnconstrainedBillboardIsAdmittedAndPackaged()
    {
        var document = Document([Billboarded("console", Unconstrained())], [ConsoleClip(0)]);
        var plan = Plan(document);
        BlendFidelityRows.Expect(BlendFidelityRows.Single(plan, BlendFidelityRows.Animation(), "clip"),
            ModelFidelityOutcome.Converted, BlendReasonCodes.AnimationNativeCurves);
        var billboard = BlendFidelityRows.Single(plan, BlendFidelityRows.Node(), "billboard");
        BlendFidelityRows.Expect(billboard, ModelFidelityOutcome.Degraded, BlendReasonCodes.BillboardUnresolved);
        Assert.NotNull(billboard.Bounds);
        Assert.Equal("card orientation versus a camera-facing card", billboard.Bounds!.Domain);
        Assert.Equal("degrees", billboard.Bounds.Unit);
        Assert.Equal(180, billboard.Bounds.MaximumError);
        Assert.Equal(180, billboard.Bounds.ObservedError);
        Assert.Contains("not visually lossless", billboard.Description, StringComparison.Ordinal);
        Assert.Empty(OrderRows(plan));
        Assert.Empty(EffectRows(plan));

        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree, document);
        Assert.Equal(BlenderPackageManifest.AnimationSourceMetadataPackageVersion,
            package.Root.GetProperty("packageVersion").GetInt32());
        Assert.Equal(BlenderPackageManifest.AnimationPackageVersion,
            package.Root.GetProperty("evaluationVersion").GetInt32());
        var clip = Assert.Single(package.Root.GetProperty("animations").EnumerateArray());
        Assert.Equal(6, clip.GetProperty("channels").GetArrayLength());
    }

    /// <summary>
    ///     The order row is Metadata and appears only where a constraint exists and native animation is emitted. Its
    ///     provenance follows the source declaration; an absent schedule remains unestablished without inferring an engine
    ///     rule.
    ///     Controls: the same constrained node in a
    ///     static document, and an unconstrained node in an animated one, get no order row; translation reports no
    ///     camera-facing clip row.
    /// </summary>
    /// <param name="legacy">Uses a legacy CameraPlane presentation billboard instead of a typed one.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ConstrainedBillboardUnderAnimationGetsOneMetadataOrderRow(bool legacy)
    {
        var facing = legacy
            ? new SceneNode("facing", Rest(), meshIndex: 0,
                presentation: new SceneNodePresentation(billboard: SceneBillboardMode.CameraPlane))
            : Billboarded("facing", Facing());
        var animated = Plan(Document([facing, Billboarded("free", Unconstrained())],
            [new SceneAnimation("move", [], transformTracks: [Translation(0), Translation(1)], durationSeconds: 1)]));
        var row = Assert.Single(OrderRows(animated));
        Assert.Equal(new SceneElementRef(SceneElementKind.Node, 0), row.Target);
        BlendFidelityRows.Expect(row, ModelFidelityOutcome.Metadata, BlendReasonCodes.BillboardAnimationOrder);
        Assert.Contains("not established", row.Description, StringComparison.Ordinal);
        if (legacy)
        {
            Assert.DoesNotContain("NiBillboardNode", row.Description, StringComparison.Ordinal);
            Assert.DoesNotContain("[inferred]", row.Description, StringComparison.Ordinal);
        }
        else
        {
            Assert.Contains("Source schedule provenance: Unknown", row.Description, StringComparison.Ordinal);
            Assert.DoesNotContain("RE-25", row.Description, StringComparison.Ordinal);
        }

        Assert.Null(row.Bounds);
        Assert.Empty(EffectRows(animated));

        var still = Plan(Document([facing, Billboarded("free", Unconstrained())], []));
        Assert.Empty(OrderRows(still));
    }

    /// <summary>
    ///     The dlc05spacedomecore01 shape: a Hermite Z spin and a scale on the children of a billboard, and a clamped
    ///     translation on the billboard itself, are admitted; the children's clip rows are Converted.
    /// </summary>
    [Fact]
    public void AnimatedChildrenUnderABillboardAreAdmitted()
    {
        var spin = new SceneEulerRotationTrack(1, SceneEulerOrder.Xyz, Held(0), Held(0),
            new SceneCurve(1, [0, 1, 2], [0, 0, MathF.PI, MathF.PI, MathF.PI, MathF.PI, MathF.PI, 2 * MathF.PI, 0],
                SceneInterpolation.Hermite));
        var clip = new SceneAnimation("glare", [], transformTracks: [Translation(0), UniformScale(1)],
            eulerRotationTracks: [spin],
            durationSeconds: 2);
        var plan = Plan(Document(
            [Billboarded("sunBase", Unconstrained(), [1]), new SceneNode("glare", Rest(), meshIndex: 0)],
            [clip]));
        BlendFidelityRows.Expect(BlendFidelityRows.Single(plan, BlendFidelityRows.Animation(), "clip"),
            ModelFidelityOutcome.Converted, BlendReasonCodes.AnimationNativeCurves);
        Assert.Empty(EffectRows(plan));
    }

    /// <summary>
    ///     A complete-matrix track on the child of a billboard with a nonzero pivot is admitted: the pivot lives on the
    ///     constant pivot empty, never on the child's parent inverse (rule P3 is closed, not refused).
    /// </summary>
    /// <param name="pivotX">The parent billboard's pivot x; zero and nonzero are both admitted.</param>
    [Theory]
    [InlineData(0f)]
    [InlineData(.5f)]
    public void MatrixTrackUnderAPivotedBillboardIsAdmitted(float pivotX)
    {
        var parent = Billboarded("pivoted", Facing(pivot: new Vector3(pivotX, 0, 0)), [1]);
        var track = new SceneMatrixTrack(1, [0, 1],
            [BlendMatrixAnimationTests.Asymmetric(0), BlendMatrixAnimationTests.Asymmetric(1)],
            SceneMatrixInterpolation.LinearClamped);
        var plan = Plan(Document([parent, new SceneNode("child", Matrix4x4.Identity, meshIndex: 0)],
            [new SceneAnimation("matrix", [], matrixTracks: [track], durationSeconds: 1)]));
        BlendFidelityRows.Expect(BlendFidelityRows.Single(plan, BlendFidelityRows.Animation(), "clip"),
            ModelFidelityOutcome.Converted, BlendReasonCodes.AnimationNativeCurves);
    }

    /// <summary>
    ///     A nonzero anchor is a document-space offset constraint, so every basis change on the anchored billboard or its
    ///     parent is admitted (rule P4 is closed, not refused), with one Converted anchor row. The billboard is a camera-plane
    ///     COPY_ROTATION, so rotation also gets the camera-facing clip row, while uniform scale and translation do not.
    ///     Controls: the same billboard without an anchor has no anchor row.
    /// </summary>
    /// <param name="property">"rotation", "scale" or "translation".</param>
    /// <param name="onParent">Animates the billboard's parent instead of the billboard.</param>
    [Theory]
    [InlineData("rotation", false)]
    [InlineData("rotation", true)]
    [InlineData("scale", false)]
    [InlineData("scale", true)]
    [InlineData("translation", false)]
    [InlineData("translation", true)]
    public void AnchoredBillboardAdmitsEveryBasisChange(string property, bool onParent)
    {
        var node = onParent ? 0 : 1;
        var track = property switch
        {
            "rotation" => Rotation(node),
            "scale" => UniformScale(node),
            _ => Translation(node)
        };
        var plan = Plan(Document([
                new SceneNode("parent", Rest(), [1]),
                Billboarded("anchored", Facing(new Vector3(0, 0, 2)))
            ],
            [new SceneAnimation("clip", [], transformTracks: [track], durationSeconds: 1)]));
        BlendFidelityRows.Expect(BlendFidelityRows.Single(plan, BlendFidelityRows.Animation(), "clip"),
            ModelFidelityOutcome.Converted);
        var anchor = Assert.Single(BlendFidelityRows.Of(plan, BlendFidelityRows.Node(1)),
            row => row.FeatureId == "billboard/anchor");
        BlendFidelityRows.Expect(anchor, ModelFidelityOutcome.Converted, BlendReasonCodes.BillboardAnchorConstraint);
        Assert.Contains("COPY_LOCATION", anchor.Description, StringComparison.Ordinal);
        Assert.Equal(property == "rotation" ? 1 : 0, EffectRows(plan).Count);

        var plain = Plan(Document([new SceneNode("parent", Rest(), [1]), Billboarded("plain", Facing())],
            [new SceneAnimation("clip", [], transformTracks: [track], durationSeconds: 1)]));
        Assert.DoesNotContain(plain.Fidelity.Rows, row => row.FeatureId == "billboard/anchor");
    }

    /// <summary>
    ///     Over a locked-track billboard, rotation on the node or an ancestor and a non-uniform scale on an ancestor are
    ///     published with a Degraded camera-facing clip row (the lock axis is mapped at rest and turns with the node), never
    ///     refused. Value-based: a non-uniform scale on the billboard itself cannot move the node image of the lock axis, and
    ///     an
    ///     Euler track held at the rest rotation changes nothing, so neither gets a row; uniform scale and translation get
    ///     none.
    ///     Controls: an Euler track held at a turned rotation gets the row, and the same locked axis on the front axis (no
    ///     constraint in the importer) gets none.
    /// </summary>
    /// <param name="property">The animated property.</param>
    /// <param name="onParent">Animates the billboard's parent instead of the billboard.</param>
    /// <param name="lockOnFront">Declares the locked axis on the front axis (no locked track).</param>
    /// <param name="expectRow">Whether the clip gets the Degraded camera-facing row.</param>
    [Theory]
    [InlineData("rotation", false, false, true)]
    [InlineData("rotation", true, false, true)]
    [InlineData("nonuniform", false, false, false)]
    [InlineData("nonuniform", true, false, true)]
    [InlineData("uniform", false, false, false)]
    [InlineData("uniform", true, false, false)]
    [InlineData("translation", false, false, false)]
    [InlineData("restEuler", true, false, false)]
    [InlineData("turnedEuler", true, false, true)]
    [InlineData("rotation", false, true, false)]
    public void LockedTrackUnderAnimationIsReportedNotRefused(string property, bool onParent, bool lockOnFront,
        bool expectRow)
    {
        var node = onParent ? 0 : 1;
        var transforms = property switch
        {
            "rotation" => [Rotation(node)],
            "nonuniform" => [new SceneTransformTrack(node, SceneTransformProperty.Scale, [0, 1], [1, 1, 1, 2, 1, 1])],
            "uniform" => [UniformScale(node)],
            "translation" => [Translation(node)],
            _ => Array.Empty<SceneTransformTrack>()
        };
        var eulers = property switch
        {
            "restEuler" =>
                [new SceneEulerRotationTrack(node, SceneEulerOrder.Xyz, Constant(0), Constant(0), Constant(0))],
            "turnedEuler" =>
                [new SceneEulerRotationTrack(node, SceneEulerOrder.Xyz, Constant(.5f), Constant(0), Constant(0))],
            _ => Array.Empty<SceneEulerRotationTrack>()
        };
        var locked = Locked(lockOnFront ? Vector3.UnitZ : Vector3.UnitY);
        Assert.Equal(lockOnFront ? BlendBillboardConstraintKind.None : BlendBillboardConstraintKind.LockedTrack,
            BlendBillboardConstraints.Typed(locked, Matrix4x4.CreateTranslation(0, 0, 2)));
        var plan = Plan(Document([new SceneNode("parent", Rest(), [1]), Billboarded("locked", locked)],
        [
            new SceneAnimation("clip", [], transformTracks: transforms, eulerRotationTracks: eulers, durationSeconds: 1)
        ]));
        BlendFidelityRows.Expect(BlendFidelityRows.Single(plan, BlendFidelityRows.Animation(), "clip"),
            ModelFidelityOutcome.Converted);
        var rows = EffectRows(plan);
        Assert.Equal(expectRow ? 1 : 0, rows.Count);
        if (!expectRow)
        {
            return;
        }

        var row = rows[0];
        Assert.Equal("animation/camera-facing/1", row.FeatureId);
        BlendFidelityRows.Expect(row, ModelFidelityOutcome.Degraded, BlendReasonCodes.BillboardAnimatedBasis);
        Assert.Equal(180, row.Bounds!.MaximumError);
        Assert.Contains("lock axis", row.Description, StringComparison.Ordinal);
        Assert.Contains(property == "nonuniform" ? "scales its ancestor node 0 non-uniformly"
            : onParent ? "rotates its ancestor node 0" : "rotates the node itself", row.Description,
            StringComparison.Ordinal);
    }

    /// <summary>
    ///     A replacing facing constraint (a typed camera-plane COPY_ROTATION, or a legacy camera plane) overrides an
    ///     animated rotation on its node: published, with a Degraded camera-facing clip row that says so and carries the
    ///     180-degree bound. Controls: a quaternion track held at the rest rotation (or its negation), translation, and the
    ///     same
    ///     rotation on an unconstrained billboard get no row.
    /// </summary>
    /// <param name="legacy">Uses a legacy CameraPlane presentation billboard instead of a typed one.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RotationUnderAReplacingConstraintIsReportedDegraded(bool legacy)
    {
        var facing = legacy
            ? new SceneNode("facing", Rest(), meshIndex: 0,
                presentation: new SceneNodePresentation(billboard: SceneBillboardMode.CameraPlane))
            : Billboarded("facing", Facing());
        var row = Assert.Single(EffectRows(Plan(Document([facing], [Clip(Rotation(0))]))));
        BlendFidelityRows.Expect(row, ModelFidelityOutcome.Degraded, BlendReasonCodes.BillboardAnimatedBasis);
        Assert.Equal(new SceneElementRef(SceneElementKind.Animation, 0), row.Target);
        Assert.Contains(legacy ? "overridden by the facing" : "version-six PlaneCamera", row.Description,
            StringComparison.Ordinal);
        Assert.Contains("not established", row.Description, StringComparison.Ordinal);
        Assert.DoesNotContain("RE-25", row.Description, StringComparison.Ordinal);
        Assert.Equal(180, row.Bounds!.MaximumError);
        Assert.Equal(180, row.Bounds.ObservedError);

        var held = new SceneTransformTrack(0, SceneTransformProperty.Rotation, [0, 1], [0, 0, 0, 1, 0, 0, 0, 1]);
        var negated = new SceneTransformTrack(0, SceneTransformProperty.Rotation, [0, 1], [0, 0, 0, -1, 0, 0, 0, -1]);
        Assert.Empty(EffectRows(Plan(Document([facing], [Clip(held)]))));
        Assert.Empty(EffectRows(Plan(Document([facing], [Clip(negated)]))));
        Assert.Empty(EffectRows(Plan(Document([facing], [Clip(Translation(0))]))));
        Assert.Empty(EffectRows(Plan(Document([Billboarded("free", Unconstrained())], [Clip(Rotation(0))]))));

        // <summary>Wraps the supplied transform track in a one-second clip with no other tracks.</summary>
        // <param name="track">Transform track retained by the clip.</param>
        static SceneAnimation Clip(SceneTransformTrack track)
        {
            return new SceneAnimation("clip", [], transformTracks: [track], durationSeconds: 1);
        }
    }

    /// <summary>
    ///     A complete-matrix track on a camera-facing node without authored TRS is admitted when every key keeps the rest
    ///     basis, and refuses the whole export when a key changes it. The node keeps its decomposed controller under native
    ///     animation (its transform row is the decomposition, not the native parent-inverse matrix), and the matrix track keys
    ///     the controller's location. With shear, the residual stays on the pivot empty below the constraint (the v2/v3 static
    ///     structure), so a clip anywhere in the document never moves a sheared camera-facing basis under the constraint.
    ///     Legacy and typed camera-facing nodes are treated alike.
    /// </summary>
    /// <param name="legacy">Uses a legacy CameraPlane presentation billboard instead of a typed one.</param>
    /// <param name="sheared">Gives the rest matrix a shear.</param>
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void CompleteMatrixOnACameraFacingNodeIsAdmittedOnlyWhenItKeepsTheRestBasis(bool legacy, bool sheared)
    {
        var rest = Matrix4x4.CreateScale(2) * Matrix4x4.CreateRotationY(.25f) * Matrix4x4.CreateTranslation(1, 2, 3);
        if (sheared)
        {
            rest.M21 += .5f;
        }

        var matrixNode = legacy
            ? new SceneNode("facing", rest, meshIndex: 0,
                presentation: new SceneNodePresentation(billboard: SceneBillboardMode.CameraPlane))
            : new SceneNode("facing", rest, meshIndex: 0) { Billboard = Facing() };
        var moved = rest;
        moved.M41 += 5;
        var keeps = new SceneMatrixTrack(0, [0, 1], [rest, moved], SceneMatrixInterpolation.LinearClamped);
        var turned = rest * Matrix4x4.CreateRotationZ(.5f);
        var changes = new SceneMatrixTrack(0, [0, 1], [rest, turned], SceneMatrixInterpolation.LinearClamped);

        var plan = Plan(Document([matrixNode],
            [new SceneAnimation("keeps", [], matrixTracks: [keeps], durationSeconds: 1)]));
        BlendFidelityRows.Expect(BlendFidelityRows.Single(plan, BlendFidelityRows.Animation(), "clip"),
            ModelFidelityOutcome.Converted);
        BlendFidelityRows.Expect(
            BlendFidelityRows.Single(plan, BlendFidelityRows.Animation(), "matrix-tracks/0/components"),
            ModelFidelityOutcome.Converted, BlendReasonCodes.AnimationMatrixLocation);
        var transform = BlendFidelityRows.Single(plan, BlendFidelityRows.Node(), "transform");
        BlendFidelityRows.Expect(transform, ModelFidelityOutcome.Exact,
            sheared ? BlendReasonCodes.NodeShearParentInverse : BlendReasonCodes.NodeMatrix);
        Assert.Contains(sheared ? ".mt_pivot" : "decomposed", transform.Description, StringComparison.Ordinal);
        Assert.Empty(EffectRows(plan));
        var error = Assert.Throws<NotSupportedException>(() =>
            Plan(Document([matrixNode],
                [new SceneAnimation("changes", [], matrixTracks: [changes], durationSeconds: 1)])));
        Assert.EndsWith(BlendAnimationPresentationAdmission.MatrixBasisReason, error.Message, StringComparison.Ordinal);

        // Control: the same matrix on a node that is not camera-facing is a native parent-inverse matrix under animation.
        var free = Plan(Document([new SceneNode("free", rest, meshIndex: 0)],
            [new SceneAnimation("changes", [], matrixTracks: [changes], durationSeconds: 1)]));
        BlendFidelityRows.Expect(BlendFidelityRows.Single(free, BlendFidelityRows.Node(), "transform"),
            ModelFidelityOutcome.Converted, BlendReasonCodes.NodeMatrix);
        BlendFidelityRows.Expect(
            BlendFidelityRows.Single(free, BlendFidelityRows.Animation(), "matrix-tracks/0/components"),
            ModelFidelityOutcome.Converted, BlendReasonCodes.AnimationMatrixComponents);
    }

    /// <summary>
    ///     A post-transform on a camera-facing node is admitted when it only translates and refuses the whole export
    ///     when it changes the basis, even for a clip with no other tracks, which the ordinary path would report as a Dropped
    ///     clip: the typed refusal never becomes a clip drop.
    /// </summary>
    [Fact]
    public void PresentationRefusalIsNeverADroppedClip()
    {
        var shear = Matrix4x4.Identity;
        shear.M21 = .25f;
        var document = Document([Billboarded("facing", Facing())],
        [
            new SceneAnimation("shift", [],
                transformBases: [new SceneTransformBasis(0, Matrix4x4.CreateTranslation(0, 1, 0))], durationSeconds: 1),
            new SceneAnimation("shear", [], transformBases: [new SceneTransformBasis(0, shear)], durationSeconds: 1)
        ]);
        var error = Assert.Throws<NotSupportedException>(() => Plan(document));
        Assert.StartsWith("Animation 1 animates camera-facing presentation", error.Message, StringComparison.Ordinal);
        Assert.EndsWith(BlendAnimationPresentationAdmission.MatrixBasisReason, error.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     The presentation refusal applies only to a clip that is otherwise admissible: a clip the ordinary admission
    ///     drops for another reason (here a clock window beyond Float32 time) stays Dropped with that reason instead of
    ///     refusing
    ///     the export. Control: the same basis-changing post-transform in a clip without that reason refuses the export.
    /// </summary>
    [Fact]
    public void ClipDroppedForAnotherReasonKeepsThatReason()
    {
        var shear = Matrix4x4.Identity;
        shear.M21 = .25f;
        var dropped = new SceneAnimation("slow shear", [], transformBases: [new SceneTransformBasis(0, shear)],
            clock: BlendClockAnimationTests.UnrepresentableClock());
        var plan = Plan(Document([Billboarded("facing", Facing())], [dropped]));
        var clip = BlendFidelityRows.Single(plan, BlendFidelityRows.Animation(), "clip");
        BlendFidelityRows.Expect(clip, ModelFidelityOutcome.Dropped, BlendReasonCodes.LaterCut1b);
        Assert.DoesNotContain(BlendAnimationPresentationAdmission.MatrixBasisReason, clip.Description,
            StringComparison.Ordinal);
        Assert.Empty(EffectRows(plan));

        var admissible = new SceneAnimation("shear", [], transformBases: [new SceneTransformBasis(0, shear)],
            durationSeconds: 1);
        Assert.Throws<NotSupportedException>(() => Plan(Document([Billboarded("facing", Facing())], [admissible])));
    }

    /// <summary>
    ///     Sky and flipbook presentation are metadata only in Blender, so animating their node loses nothing: rotation
    ///     and translation on a sky node are admitted, its presentation row stays Metadata (rule P1 is closed), and no
    ///     camera-facing row is emitted.
    /// </summary>
    [Fact]
    public void SkyNodesAnimateLikeAnyNode()
    {
        var sky = new SceneNode("sky", Rest(), meshIndex: 0, presentation: new SceneNodePresentation(true));
        var plan = Plan(Document([sky],
            [new SceneAnimation("drift", [], transformTracks: [Translation(0), Rotation(0)], durationSeconds: 1)]));
        BlendFidelityRows.Expect(BlendFidelityRows.Single(plan, BlendFidelityRows.Animation(), "clip"),
            ModelFidelityOutcome.Converted, BlendReasonCodes.AnimationNativeCurves);
        BlendFidelityRows.Expect(BlendFidelityRows.Single(plan, BlendFidelityRows.Node(), "presentation"),
            ModelFidelityOutcome.Metadata, BlendReasonCodes.PresentationProperties);
        Assert.Empty(OrderRows(plan));
        Assert.Empty(EffectRows(plan));
    }

    /// <summary>
    ///     The C# restatement of the importer's constraint builders agrees with the shared vector file that
    ///     <c>test_numeric_animation.py</c> runs through <c>_typed_billboard_constraints</c> and
    ///     <c>_legacy_billboard_constraints</c>, so neither side can drift alone: the typed kind, whether a constraint may be
    ///     emitted (a locked axis on a singular world is <see cref="BlendBillboardConstraintKind.Undetermined" /> and counts),
    ///     whether it replaces the inherited rotation, and whether it may lock a track.
    /// </summary>
    [Fact]
    public void ConstraintMirrorMatchesTheSharedVectors()
    {
        var path = BlendTestPaths.SharedRoot() is { } root
            ? Path.Combine(root, "tests", "Slfx77.Multitool.Media.Blender.Tests", "Python",
                "billboard_constraint_vectors.json")
            : null;
        Assert.SkipWhen(path is null || !File.Exists(path),
            "The shared billboard constraint vectors are not in the sources.");
        using var vectors = JsonDocument.Parse(File.ReadAllText(path!));
        var count = 0;
        foreach (var vector in vectors.RootElement.GetProperty("vectors").EnumerateArray())
        {
            var name = vector.GetProperty("name").GetString();
            var lanes = vector.GetProperty("world").EnumerateArray().Select(static value => value.GetSingle())
                .ToArray();
            var world = new Matrix4x4(lanes[0], lanes[1], lanes[2], lanes[3], lanes[4], lanes[5], lanes[6], lanes[7],
                lanes[8], lanes[9], lanes[10], lanes[11], lanes[12], lanes[13], lanes[14], lanes[15]);
            SceneNode node;
            if (vector.TryGetProperty("legacy", out var legacy))
            {
                node = new SceneNode(name!, Rest(),
                    presentation: new SceneNodePresentation(
                        billboard: Enum.Parse<SceneBillboardMode>(legacy.GetString()!)));
            }
            else
            {
                var billboard = Billboard(vector.GetProperty("billboard"));
                Assert.True(
                    Enum.Parse<BlendBillboardConstraintKind>(vector.GetProperty("kind").GetString()!) ==
                    BlendBillboardConstraints.Typed(billboard, world),
                    $"{name}: kind {BlendBillboardConstraints.Typed(billboard, world)}");
                Assert.True(
                    vector.GetProperty("locks").GetBoolean() ==
                    BlendBillboardConstraints.MayLockTrack(billboard, world), $"{name}: locks");
                node = new SceneNode(name!, Rest()) { Billboard = billboard };
            }

            Assert.True(
                vector.GetProperty("emits").GetBoolean() == BlendBillboardConstraints.EmitsConstraint(node, world),
                $"{name}: emits");
            // The historical typed classifier stays pinned to these vectors. New packages also implement negative
            // fixed-up as a frame replacement instead of the legacy damped-track approximation.
            var replaces = vector.GetProperty("replaces").GetBoolean() || name == "camera position, negative up";
            Assert.True(replaces == BlendBillboardConstraints.ReplacesRotation(node, world), $"{name}: replaces");
            count++;
        }

        Assert.True(count >= 16, "the shared vector table lost rows");
    }

    /// <summary>
    ///     Ordinary presentation uses the shared matrix-basis refusal, while bounded native hierarchy conversion
    ///     separately rejects camera-facing transforms. Both explicit boundaries remain visible and the obsolete
    ///     blanket refusals remain absent.
    /// </summary>
    [Fact]
    public void PresentationRefusalsMatchOrdinaryAndNativeHierarchyBoundaries()
    {
        var scripts = BlendTestPaths.ImporterSources();
        Assert.SkipWhen(scripts.Count == 0,
            "import_model.py is neither in the build output nor in the sources.");
        var literals = scripts.SelectMany(script => Regex
            .Matches(File.ReadAllText(script), "PackageError\\(\"([^\"]*)\"\\)")
            .Select(static match => match.Groups[1].Value)).ToList();
        Assert.NotEmpty(literals);
        Assert.Equal(new[]
            {
                BlendAnimationPresentationAdmission.MatrixBasisReason,
                "A bounded native hierarchy cannot substitute camera-facing transforms."
            }.Order(StringComparer.Ordinal),
            literals.Where(static text => text.Contains("camera-facing", StringComparison.Ordinal))
                .Order(StringComparer.Ordinal));
        Assert.DoesNotContain("Numeric animation does not admit camera-dependent node presentation.", literals);
        Assert.DoesNotContain("Animated transform ancestry cannot contain camera-dependent transforms.", literals);
    }

    /// <summary>
    ///     The rest basis lanes of an admitted complete-matrix track on a camera-facing node are written exactly: a
    ///     lowered lane rounded off the rest (as Matrix4x4.Lerp's (1 - t) a + t b form can round an equal pair at an inserted
    ///     sample time) is replaced by the rest bits, the translation lanes are kept, and the package carries those exact
    ///     lanes,
    ///     which the importer re-checks with exact equality. Controls: the same perturbed buffer is returned untouched for a
    ///     node
    ///     that is not camera-facing and for a basis-changing track.
    /// </summary>
    [Fact]
    public async Task PinWritesTheRestBasisLanesExactly()
    {
        var token = TestContext.Current.CancellationToken;
        var rest = Matrix4x4.CreateScale(2) * Matrix4x4.CreateRotationY(.25f) * Matrix4x4.CreateTranslation(1, 2, 3);
        var moved = rest;
        moved.M41 += 5;
        // A window ending inside the key interval makes the lowering sample the interior time 0.3 s.
        var clip = new SceneAnimation("keeps", [], matrixTracks:
        [
            new SceneMatrixTrack(0, [0, 1], [rest, moved],
                SceneMatrixInterpolation.LinearClamped)
        ], durationSeconds: .3f);
        var facing = Document([new SceneNode("facing", rest, meshIndex: 0) { Billboard = Facing() }], [clip]);
        var curve = BlendAnimationCurves.Enumerate(clip).Single(static value => value.MatrixTrack is not null);
        var lowered = BlendAnimationCurves.Lower(curve, token);
        var perturbed = lowered.Values.ToArray();
        perturbed[0] = MathF.BitIncrement(perturbed[0]);
        perturbed[16 + 5] = MathF.BitDecrement(perturbed[16 + 5]);
        float[] lanes =
        [
            rest.M11, rest.M12, rest.M13, rest.M14, rest.M21, rest.M22, rest.M23, rest.M24,
            rest.M31, rest.M32, rest.M33, rest.M34, rest.M41, rest.M42, rest.M43, rest.M44
        ];

        var pinned = BlendAnimationPresentationAdmission.Create(facing, token)
            .Pin(curve, perturbed, lowered.Interpolation, token);
        Assert.Equal(SceneInterpolation.Linear, lowered.Interpolation);
        Assert.Equal(0, pinned.Count % 16);
        for (var key = 0; key < pinned.Count / 16; key++)
        for (var component = 0; component < 16; component++)
        {
            Assert.Equal(
                BitConverter.SingleToInt32Bits(component is 12 or 13 or 14
                    ? perturbed[key * 16 + component]
                    : lanes[component]),
                BitConverter.SingleToInt32Bits(pinned[key * 16 + component]));
        }

        var free = Document([new SceneNode("free", rest, meshIndex: 0)], [clip]);
        Assert.Same(perturbed,
            BlendAnimationPresentationAdmission.Create(free, token)
                .Pin(curve, perturbed, lowered.Interpolation, token));
        var turned = new SceneAnimation("turns", [], matrixTracks:
        [
            new SceneMatrixTrack(0, [0, 1], [rest, rest * Matrix4x4.CreateRotationZ(.5f)],
                SceneMatrixInterpolation.LinearClamped)
        ], durationSeconds: .3f);
        var turning = BlendAnimationCurves.Enumerate(turned).Single(static value => value.MatrixTrack is not null);
        Assert.Same(perturbed,
            BlendAnimationPresentationAdmission.Create(facing, token)
                .Pin(turning, perturbed, lowered.Interpolation, token));

        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree, facing);
        var channel = Assert.Single(Assert.Single(package.Root.GetProperty("animations").EnumerateArray())
            .GetProperty("channels").EnumerateArray());
        var written = package.Floats(channel.GetProperty("values").GetProperty("path").GetString()!);
        Assert.True(written.Length >= 32, "the window adds an interior sample");
        for (var key = 0; key < written.Length / 16; key++)
        for (var component = 0; component < 16; component++)
        {
            if (component is not (12 or 13 or 14))
            {
                Assert.Equal(BitConverter.SingleToInt32Bits(lanes[component]),
                    BitConverter.SingleToInt32Bits(written[key * 16 + component]));
            }
        }
    }

    /// <summary>Plans a structurally validated document without a located Blender.</summary>
    private static BlendWritePlan Plan(ModelDocument document)
    {
        var token = TestContext.Current.CancellationToken;
        SceneValidation.ValidateStructure(document, token);
        return BlendAdmission.Plan(document, BlendTestDocuments.UnlocatedEnvironment(), BlendTestDocuments.Options(),
            token);
    }

    /// <summary>The camera-facing animation-order rows of a plan.</summary>
    private static List<ModelFidelityRow> OrderRows(BlendWritePlan plan)
    {
        return plan.Fidelity.Rows.Where(row => row.FeatureId == "presentation/animation-order").ToList();
    }

    /// <summary>The per-clip camera-facing rows of a plan.</summary>
    private static List<ModelFidelityRow> EffectRows(BlendWritePlan plan)
    {
        return plan.Fidelity.Rows
            .Where(row => row.FeatureId.StartsWith("animation/camera-facing/", StringComparison.Ordinal)).ToList();
    }

    /// <summary>One triangle mesh under the given nodes, Y-up, one unit per meter.</summary>
    private static ModelDocument Document(SceneNode[] nodes, SceneAnimation[] clips)
    {
        return BlendTestDocuments.Single(nodes: nodes, animations: clips,
            units: new SceneUnits(1, SceneValueProvenance.Authored),
            basis: BlendTestScenes.YUp);
    }

    /// <summary>An authored TRS rest one unit up, so every animated node has a native TRS basis.</summary>
    private static SceneTrs Rest()
    {
        return new SceneTrs(new Vector3(0, 0, 1), Quaternion.Identity, Vector3.One);
    }

    /// <summary>A TRS node drawing the triangle with the given billboard.</summary>
    private static SceneNode Billboarded(string name, SceneBillboard billboard, int[]? children = null)
    {
        return new SceneNode(name, Rest(), children, 0) { Billboard = billboard };
    }

    /// <summary>A NIF mode-1 style billboard: camera-position aim with an unresolved rotation policy (no constraint).</summary>
    private static SceneBillboard Unconstrained()
    {
        return new SceneBillboard(SceneBillboardAim.CameraPosition, null, null, Vector3.Zero, Vector3.Zero, 1);
    }

    /// <summary>A rigid camera-plane billboard with the default +Z front and +Y up (a world-space COPY_ROTATION).</summary>
    private static SceneBillboard Facing(Vector3? anchor = null, Vector3? pivot = null)
    {
        return new SceneBillboard(SceneBillboardAim.CameraPlane, null, true, pivot ?? Vector3.Zero,
            anchor ?? Vector3.Zero, 2,
            Vector3.UnitZ, Vector3.UnitY, SceneBillboardRoll.Camera);
    }

    /// <summary>A rigid camera-position billboard with a declared locked axis, +Z front and +Y up.</summary>
    private static SceneBillboard Locked(Vector3 axis)
    {
        return new SceneBillboard(SceneBillboardAim.CameraPosition, axis, true, Vector3.Zero, Vector3.Zero, 5,
            Vector3.UnitZ, Vector3.UnitY, SceneBillboardRoll.FixedUp);
    }

    /// <summary>Reads one shared-vector billboard in the package manifest's member names.</summary>
    private static SceneBillboard Billboard(JsonElement value)
    {
        // <summary>Reads three Single components from a present JSON member, or returns null when the member is absent.</summary>
        // <param name="owner">Manifest object containing the optional vector.</param>
        // <param name="member">Member whose present value must be a three-component numeric array.</param>
        static Vector3? Vector(JsonElement owner, string member)
        {
            return owner.TryGetProperty(member, out var array)
                ? new Vector3(array[0].GetSingle(), array[1].GetSingle(), array[2].GetSingle())
                : null;
        }

        return new SceneBillboard(
            value.TryGetProperty("aim", out var aim) ? Enum.Parse<SceneBillboardAim>(aim.GetString()!) : null,
            Vector(value, "lockedAxis"),
            value.TryGetProperty("rigid", out var rigid) ? rigid.GetBoolean() : null,
            Vector3.Zero, Vector3.Zero,
            value.TryGetProperty("rawMode", out var raw) ? raw.GetUInt64() : null,
            Vector(value, "front"), Vector(value, "up"),
            value.TryGetProperty("roll", out var roll) ? Enum.Parse<SceneBillboardRoll>(roll.GetString()!) : null);
    }

    /// <summary>
    ///     The consoledamage clip: three linear translation keys, a linear scale, a constant Hermite XYZ Euler rest pose
    ///     (pi/2, pi/2, 0) and a node-visibility step.
    /// </summary>
    private static SceneAnimation ConsoleClip(int node)
    {
        return new SceneAnimation("damage", [],
            transformTracks:
            [
                new SceneTransformTrack(node, SceneTransformProperty.Translation, [0, .5f, 1],
                    [0, 0, 1, 0, .25f, 1, 0, .5f, 1]),
                new SceneTransformTrack(node, SceneTransformProperty.Scale, [0, 1], [1, 1, 1, 1.5f, 1.5f, 1.5f])
            ],
            eulerRotationTracks:
            [new SceneEulerRotationTrack(node, SceneEulerOrder.Xyz, Constant(HalfPi), Constant(HalfPi), Constant(0))],
            propertyTracks:
            [
                new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.NodeVisibility, node),
                    new SceneCurve(1, [0, .5f], [1, 0], SceneInterpolation.Step))
            ],
            durationSeconds: 1);
    }

    /// <summary>A two-key Hermite scalar that stays at one value (in, value, out per key).</summary>
    private static SceneCurve Constant(float value)
    {
        return new SceneCurve(1, [0, 1], [0, value, 0, 0, value, 0], SceneInterpolation.Hermite);
    }

    /// <summary>A two-key linear scalar held at one value.</summary>
    private static SceneCurve Held(float value)
    {
        return new SceneCurve(1, [0, 2], [value, value]);
    }

    /// <summary>A linear translation of one unit along X.</summary>
    private static SceneTransformTrack Translation(int node)
    {
        return new SceneTransformTrack(node, SceneTransformProperty.Translation, [0, 1], [0, 0, 1, 1, 0, 1]);
    }

    /// <summary>A linear quarter-radian turn about Z (XYZW quaternions).</summary>
    private static SceneTransformTrack Rotation(int node)
    {
        return new SceneTransformTrack(node, SceneTransformProperty.Rotation, [0, 1],
            [0, 0, 0, 1, 0, 0, MathF.Sin(.125f), MathF.Cos(.125f)]);
    }

    /// <summary>A linear uniform scale from one to two.</summary>
    private static SceneTransformTrack UniformScale(int node)
    {
        return new SceneTransformTrack(node, SceneTransformProperty.Scale, [0, 1], [1, 1, 1, 2, 2, 2]);
    }
}
