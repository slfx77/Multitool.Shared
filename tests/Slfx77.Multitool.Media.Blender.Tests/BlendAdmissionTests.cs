// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Xunit;
using static Slfx77.Multitool.Media.Blender.Tests.BlendTestDocuments;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks the static admission rows on minimal synthetic documents.</summary>
public sealed class BlendAdmissionTests
{
    /// <summary>The plan retains the exact document, environment and options references and has no pending row.</summary>
    [Fact]
    public void PlanRetainsReferencesAndHasNoPendingRows()
    {
        var document = Single();
        var environment = UnlocatedEnvironment();
        var options = Options();
        var plan = Plan(document, environment, options);
        Assert.Same(document, plan.Document);
        Assert.Same(environment, plan.Environment);
        Assert.Same(options, plan.Options);
        Assert.Equal(0, plan.Fidelity.PendingCount);
        Assert.Same(plan.Fidelity, BlendAdmission.Resolve(plan, environment, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() =>
            BlendAdmission.Resolve(plan, UnlocatedEnvironment(), TestContext.Current.CancellationToken));
    }

    /// <summary>A structurally invalid document fails in Plan, not later.</summary>
    [Fact]
    public void InvalidDocumentFailsInPlan()
    {
        var broken = Single(new ScenePrimitive("prim", Triangle(), [0, 1, 7]));
        Assert.Throws<InvalidDataException>(() => Plan(broken));
    }

    /// <summary>The lighting-model row appears exactly once and follows the worst lit material.</summary>
    [Fact]
    public void LightingModelRowAppearsOnce()
    {
        var unlitOnly = Plan(Single(materials: [new SceneMaterial("a", Vector4.One)]));
        var row = Row(unlitOnly, SceneElementKind.Document, "lightingModel");
        Assert.Equal(ModelFidelityOutcome.Exact, row.Outcome);

        var lambert = Plan(Single(materials: [new SceneMaterial("a", Vector4.One, unlit: false)]));
        Assert.Equal(BlendReasonCodes.LightingLambert,
            Row(lambert, SceneElementKind.Document, "lightingModel").ReasonCode);

        var specular = Plan(Single(materials:
        [
            new SceneMaterial("a", Vector4.One, unlit: false),
            new SceneMaterial("b", Vector4.One, unlit: false) { LightingModel = SceneLightingModel.BlinnPhong }
        ]));
        var degraded = Row(specular, SceneElementKind.Document, "lightingModel");
        Assert.Equal(ModelFidelityOutcome.Degraded, degraded.Outcome);
        Assert.Equal(BlendReasonCodes.LightingSpecularModel, degraded.ReasonCode);
        Assert.Single(specular.Fidelity.Rows, r => r.FeatureId == "lightingModel");
    }

    /// <summary>A Z-up basis needs no rotation; a Y-up basis rotates +90 degrees about X; the control omits it.</summary>
    [Fact]
    public void BasisRootFollowsTheSourceUp()
    {
        var zUp = Plan(Single(basis: new SceneSourceBasis(Vector3.UnitZ, Vector3.UnitY, SceneHandedness.RightHanded)));
        Assert.Equal(Matrix4x4.Identity, zUp.Recipe.RootMatrix);
        Assert.Equal(0, zUp.Recipe.RootRotationRadians);

        var yUp = Plan(Single(basis: new SceneSourceBasis(Vector3.UnitY, Vector3.UnitZ, SceneHandedness.RightHanded)));
        Assert.Equal(Vector3.UnitX, yUp.Recipe.RootRotationAxis);
        Assert.Equal(Math.PI / 2, yUp.Recipe.RootRotationRadians, 12);
        var rotated = Vector3.Transform(Vector3.UnitY, yUp.Recipe.RootMatrix);
        Assert.Equal(Vector3.UnitZ, rotated);
        Assert.Equal(new Vector3(0, -1, 0), Vector3.Transform(Vector3.UnitZ, yUp.Recipe.RootMatrix));
        Assert.NotEqual(Vector3.UnitZ, Vector3.Transform(Vector3.UnitY, zUp.Recipe.RootMatrix));
        Assert.Equal(ModelFidelityOutcome.Converted, Row(yUp, SceneElementKind.Document, "basis").Outcome);
    }

    /// <summary>The root scale is meters per unit times the output scale.</summary>
    [Fact]
    public void UnitsRootMultipliesMetersPerUnitAndScale()
    {
        var plan = Plan(Single(units: new SceneUnits(0.5, SceneValueProvenance.Authored)), options: Options(4));
        Assert.Equal(2, plan.Recipe.RootScale);
        Assert.Equal(2f, plan.Recipe.RootMatrix.M11);
        Assert.Equal(ModelFidelityOutcome.Converted, Row(plan, SceneElementKind.Document, "units").Outcome);
    }

    /// <summary>A left-handed basis is Degraded because a rotation cannot mirror.</summary>
    [Fact]
    public void LeftHandedBasisIsDegraded()
    {
        var plan = Plan(Single(basis: new SceneSourceBasis(Vector3.UnitZ, Vector3.UnitY, SceneHandedness.LeftHanded)));
        Assert.Equal(BlendReasonCodes.BasisLeftHanded, Row(plan, SceneElementKind.Document, "basis").ReasonCode);
    }

    /// <summary>A supported rigid animation is converted into native curves without a dropped animation row.</summary>
    [Fact]
    public void RigidAnimationIsConvertedToNativeCurves()
    {
        var plan = Plan(Single(
            nodes: [new SceneNode("node", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0)],
            animations:
            [
                new SceneAnimation("clip", [],
                    transformTracks:
                    [
                        new SceneTransformTrack(0, SceneTransformProperty.Translation, [0f, 1f],
                            [0f, 0f, 0f, 1f, 0f, 0f])
                    ], durationSeconds: 1)
            ]));
        var row = Assert.Single(BlendOrdinaryClipRows.Animation(plan));
        Assert.Equal("clip", row.FeatureId);
        Assert.Equal(ModelFidelityOutcome.Converted, row.Outcome);
        Assert.Equal("animation-native-curves", row.ReasonCode);
        Assert.Equal(3, plan.Fidelity.Rows.Count(static r => r.Target.Kind == SceneElementKind.Animation));
        BlendOrdinaryClipRows.ExpectPlanned(plan);
        Assert.DoesNotContain(plan.Fidelity.Rows, r => r.Outcome == ModelFidelityOutcome.Dropped);
    }

    /// <summary>Weight sums exactly 1/255 off are Approximated (inclusive); one ulp further are Degraded.</summary>
    [Fact]
    public void WeightSumBoundIsInclusive()
    {
        // <summary>Plans a triangle whose vertices each have one influence with the supplied weight and returns its weight-sum fidelity row.</summary>
        // <param name="weight">Weight stored on each of the three vertices.</param>
        static ModelFidelityRow WeightRow(float weight)
        {
            var influences = new SceneSkinInfluences(1, [0, 0, 0], [weight, weight, weight]);
            var primitive = new ScenePrimitive("prim", Triangle(), [0, 1, 2], skinInfluences: influences);
            var skin = new SceneSkin("skin", [0], [Matrix4x4.Identity]);
            var node = new SceneNode("node", Matrix4x4.Identity, meshIndex: 0, skinIndex: 0);
            var plan = Plan(Single(primitive, nodes: [node], skins: [skin]));
            return Row(plan, SceneElementKind.Primitive, "skin/weightSum");
        }

        Assert.Equal(ModelFidelityOutcome.Exact, WeightRow(1f).Outcome);
        var atBound = WeightRow(1f - 1f / 255);
        Assert.Equal(ModelFidelityOutcome.Approximated, atBound.Outcome);
        Assert.True(atBound.Bounds!.IsWithinLimit);
        var above = WeightRow(MathF.BitDecrement(1f - 1f / 255));
        Assert.Equal(ModelFidelityOutcome.Degraded, above.Outcome);
        Assert.Equal(BlendReasonCodes.WeightsUnnormalized, above.ReasonCode);
    }

    /// <summary>A depth bias row observes exactly the half-millimeter offset at the output scale.</summary>
    [Fact]
    public void DepthBiasObservesTheOffsetAtScale()
    {
        var material = new SceneMaterial("decal", Vector4.One)
        {
            RenderState =
                new SceneRenderState(depth: new SceneDepthState(true, false, SceneCompareFunction.LessEqual, -2))
        };
        var plan = Plan(Single(materials: [material]), options: Options(3));
        var row = Row(plan, SceneElementKind.Material, "renderState/depth");
        Assert.Equal(ModelFidelityOutcome.Approximated, row.Outcome);
        Assert.Equal(0.0005 * 3, row.Bounds!.ObservedError);
        Assert.Equal(0.0005 * 3, row.Bounds.MaximumError);
        Assert.True(row.Bounds.IsWithinLimit);
    }

    /// <summary>Depth test off without a bias is Degraded.</summary>
    [Fact]
    public void DepthTestOffIsDegraded()
    {
        var material = new SceneMaterial("m", Vector4.One)
        {
            RenderState = new SceneRenderState(depth: new SceneDepthState(false, true, SceneCompareFunction.LessEqual))
        };
        var row = Row(Plan(Single(materials: [material])), SceneElementKind.Material, "renderState/depth");
        Assert.Equal(BlendReasonCodes.DepthTestDisabled, row.ReasonCode);
    }

    /// <summary>
    ///     Blend rows classify through the display recipe: a Degraded display fit with its pinned bound, the exact
    ///     replace equation, a destination reader and a disabled state.
    /// </summary>
    [Fact]
    public void BlendRowsFollowTheCompiler()
    {
        var over = Blended(Pair(Term(0, 1, SceneBlendInput.SourceAlpha), Term(1, -1, SceneBlendInput.SourceAlpha),
            clamp: true));
        var replace = Blended(Pair(Term(1, 0, SceneBlendInput.Zero), Term(0, 0, SceneBlendInput.Zero), clamp: true));
        var destinationAlpha =
            Blended(Pair(Term(0, 1, SceneBlendInput.DestinationAlpha), Term(0, 0, SceneBlendInput.Zero)));
        var disabled = Blended(new SceneBlendState(new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero),
            new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero), false));
        var plan = Plan(Single(materials: [over, replace, destinationAlpha, disabled]));

        var overRow = Row(plan, SceneElementKind.Material, "renderState/blend", 0);
        Assert.Equal(ModelFidelityOutcome.Degraded, overRow.Outcome);
        Assert.Equal(BlendReasonCodes.BlendDisplayDegraded, overRow.ReasonCode);
        Assert.InRange(overRow.Bounds!.ObservedError!.Value * 255, 14.1854 - 0.01, 14.1854 + 0.01);
        Assert.Equal(plan.Recipe.Materials[0]!.Display!.Bound, overRow.Bounds.ObservedError);
        var replaceRow = Row(plan, SceneElementKind.Material, "renderState/blend", 1);
        Assert.Equal(ModelFidelityOutcome.Exact, replaceRow.Outcome);
        Assert.Equal(BlendReasonCodes.BlendDisplayExact, replaceRow.ReasonCode);
        Assert.Equal(0, replaceRow.Bounds!.ObservedError);
        Assert.Equal(BlendReasonCodes.BlendDestinationAlpha,
            Row(plan, SceneElementKind.Material, "renderState/blend", 2).ReasonCode);
        Assert.Equal(BlendReasonCodes.BlendDisabled,
            Row(plan, SceneElementKind.Material, "renderState/blend", 3).ReasonCode);
        Assert.NotNull(plan.Recipe.Materials[0]);
        Assert.Null(plan.Recipe.Materials[2]!.Display);
        Assert.Null(plan.Recipe.Materials[3]);
    }

    /// <summary>
    ///     The blend row's text (review findings 7 and 8). A clamped target states the reverse-engineered framebuffer model;
    ///     an
    ///     unclamped one (Clamp false) states instead that the source declares an unclamped target the UNORM model does not
    ///     describe and that the bound covers one displayed layer, while the row keeps its code and bound. A pinned bound
    ///     names
    ///     its supremum; a grid-measured one says grid maximum and names the largest grid error, never a supremum. A lit
    ///     surface under an equation with a lit route says first that it draws the lit route, with the lit bound; an unlit
    ///     surface does not.
    /// </summary>
    [Fact]
    public void BlendRowTextStatesTargetBoundKindAndRoute()
    {
        var sourceAlpha = Term(0, 1, SceneBlendInput.SourceAlpha);
        var inverseSourceAlpha = Term(1, -1, SceneBlendInput.SourceAlpha);
        var one = Term(1, 0, SceneBlendInput.Zero);
        var clamped = Blended(Pair(sourceAlpha, inverseSourceAlpha, clamp: true));
        var unclamped = Blended(Pair(sourceAlpha, inverseSourceAlpha, clamp: false));
        var untabulated = Blended(Pair(one, inverseSourceAlpha, clamp: true));
        var lit = new SceneMaterial("lit", Vector4.One, unlit: false)
        {
            RenderState = new SceneRenderState(Pair(sourceAlpha, inverseSourceAlpha, clamp: true))
        };
        var plan = Plan(Single(materials: [clamped, unclamped, untabulated, lit]));
        var clampedRow = Row(plan, SceneElementKind.Material, "renderState/blend", 0);
        var unclampedRow = Row(plan, SceneElementKind.Material, "renderState/blend", 1);
        var gridRow = Row(plan, SceneElementKind.Material, "renderState/blend", 2);
        var litRow = Row(plan, SceneElementKind.Material, "renderState/blend", 3);

        Assert.Contains(BlendDisplayConstants.FramebufferModel, clampedRow.Description, StringComparison.Ordinal);
        Assert.DoesNotContain(BlendDisplayConstants.FramebufferModel, unclampedRow.Description,
            StringComparison.Ordinal);
        Assert.Contains("declares an unclamped blend target", unclampedRow.Description, StringComparison.Ordinal);
        Assert.Contains("covers a single displayed layer", unclampedRow.Description, StringComparison.Ordinal);
        Assert.Equal((clampedRow.ReasonCode, clampedRow.Bounds!.ObservedError),
            (unclampedRow.ReasonCode, unclampedRow.Bounds!.ObservedError));

        Assert.Contains("the supremum was found at", clampedRow.Description, StringComparison.Ordinal);
        Assert.Contains("grid maximum", gridRow.Description, StringComparison.Ordinal);
        Assert.Contains("the largest grid error was found at", gridRow.Description, StringComparison.Ordinal);
        Assert.DoesNotContain("supremum", gridRow.Description, StringComparison.Ordinal);

        Assert.StartsWith("This lit surface draws the lit route", litRow.Description, StringComparison.Ordinal);
        Assert.Contains("36.4189/255", litRow.Description, StringComparison.Ordinal);
        Assert.DoesNotContain("lit route", clampedRow.Description, StringComparison.Ordinal);
        Assert.Equal(clampedRow.Bounds.ObservedError, litRow.Bounds!.ObservedError);
    }

    /// <summary>A portable material without render state gets one alpha-mode row.</summary>
    /// <param name="mode">The portable alpha mode.</param>
    /// <param name="reason">The expected reason code.</param>
    [Theory]
    [InlineData(SceneAlphaMode.Opaque, BlendReasonCodes.AlphaOpaque)]
    [InlineData(SceneAlphaMode.Mask, BlendReasonCodes.AlphaMask)]
    [InlineData(SceneAlphaMode.Blend, BlendReasonCodes.AlphaBlend)]
    [InlineData(SceneAlphaMode.Additive, BlendReasonCodes.AlphaAdditive)]
    public void PortableAlphaModeHasOneExactRow(SceneAlphaMode mode, string reason)
    {
        var plan = Plan(Single(materials: [new SceneMaterial("m", Vector4.One, alphaMode: mode)]));
        var row = Row(plan, SceneElementKind.Material, "alphaMode");
        Assert.Equal(ModelFidelityOutcome.Exact, row.Outcome);
        Assert.Equal(reason, row.ReasonCode);
    }

    /// <summary>A portable Subtractive material without render state gets one Degraded alpha-mode row naming the refusal.</summary>
    [Fact]
    public void PortableSubtractiveHasOneDegradedRow()
    {
        var plan = Plan(Single(materials: [new SceneMaterial("m", Vector4.One, alphaMode: SceneAlphaMode.Subtractive)]));
        var row = Row(plan, SceneElementKind.Material, "alphaMode");
        Assert.Equal(ModelFidelityOutcome.Degraded, row.Outcome);
        Assert.Equal(BlendReasonCodes.AlphaSubtractiveUnsupported, row.ReasonCode);
    }

    /// <summary>Every layer role has a row; parallax and environment roles are Degraded.</summary>
    /// <param name="role">A layer role.</param>
    [Theory]
    [InlineData(SceneTextureLayerRole.BaseColor)]
    [InlineData(SceneTextureLayerRole.Normal)]
    [InlineData(SceneTextureLayerRole.Specular)]
    [InlineData(SceneTextureLayerRole.SpecularColor)]
    [InlineData(SceneTextureLayerRole.Glow)]
    [InlineData(SceneTextureLayerRole.Parallax)]
    [InlineData(SceneTextureLayerRole.Environment)]
    [InlineData(SceneTextureLayerRole.EnvironmentMask)]
    [InlineData(SceneTextureLayerRole.Detail)]
    [InlineData(SceneTextureLayerRole.Dark)]
    [InlineData(SceneTextureLayerRole.Decal)]
    [InlineData(SceneTextureLayerRole.LightMap)]
    [InlineData(SceneTextureLayerRole.Occlusion)]
    [InlineData(SceneTextureLayerRole.MetallicRoughness)]
    public void EveryLayerRoleHasARow(SceneTextureLayerRole role)
    {
        var image = new SceneImage("png", PngSignature());
        var layer = new SceneTextureLayer(role, new SceneTextureBinding(0, 0), SceneTextureSwizzle.Identity,
            new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero),
            new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero),
            Vector4.One, Vector4.One);
        var material = SceneMaterial.FromSource("m",
            new SceneMaterialSource(Vector4.One, true, SceneLightingModel.Lambert, [layer]));
        var plan = Plan(Single(materials: [material], images: [image],
            samplers: [new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat)]));
        var row = Row(plan, SceneElementKind.Material, "layers/0");
        var expected = role is SceneTextureLayerRole.Parallax or SceneTextureLayerRole.Environment
            or SceneTextureLayerRole.EnvironmentMask
            ? ModelFidelityOutcome.Degraded
            : ModelFidelityOutcome.Exact;
        Assert.Equal(expected, row.Outcome);
        Assert.Equal(ModelFidelityOutcome.Metadata, Row(plan, SceneElementKind.Material, "source").Outcome);
    }

    /// <summary>Vertex-color storage follows the declared encoding.</summary>
    /// <param name="encoding">The source encoding.</param>
    /// <param name="outcome">The expected class.</param>
    [Theory]
    [InlineData(SceneColorEncoding.UnsignedByteNormalized, ModelFidelityOutcome.Exact)]
    [InlineData(SceneColorEncoding.FloatingPoint, ModelFidelityOutcome.Exact)]
    [InlineData(SceneColorEncoding.UnsignedShortNormalized, ModelFidelityOutcome.Converted)]
    public void ColorStorageFollowsTheEncoding(SceneColorEncoding encoding, ModelFidelityOutcome outcome)
    {
        var plan = Plan(Single(new ScenePrimitive("prim", Triangle(), [0, 1, 2], colorEncoding: encoding)));
        Assert.Equal(outcome, Row(plan, SceneElementKind.Primitive, "color/storage").Outcome);
    }

    /// <summary>A resolved billboard is Converted; an unresolved raw mode is Degraded.</summary>
    [Fact]
    public void BillboardsConvertOrDegrade()
    {
        var resolved = new SceneNode("b", Matrix4x4.Identity, meshIndex: 0)
        {
            Billboard = new SceneBillboard(SceneBillboardAim.CameraPlane, null, true, Vector3.Zero, Vector3.Zero,
                front: Vector3.UnitZ, up: Vector3.UnitY)
        };
        var unresolved = new SceneNode("u", Matrix4x4.Identity)
            { Billboard = new SceneBillboard(null, null, null, Vector3.Zero, Vector3.Zero, 8) };
        var plan = Plan(Single(nodes: [resolved, unresolved]));
        Assert.Equal(BlendReasonCodes.BillboardConstraint, Row(plan, SceneElementKind.Node, "billboard", 0).ReasonCode);
        Assert.Equal(ModelFidelityOutcome.Converted, Row(plan, SceneElementKind.Node, "billboard", 0).Outcome);
        Assert.Equal(ModelFidelityOutcome.Degraded, Row(plan, SceneElementKind.Node, "billboard", 1).Outcome);
    }

    /// <summary>Node transforms: TRS exact, negative scale Converted, shear through the parent inverse.</summary>
    [Fact]
    public void NodeTransformsClassify()
    {
        var trs = new SceneNode("t", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0);
        var mirrored = new SceneNode("m", new SceneTrs(Vector3.Zero, Quaternion.Identity, new Vector3(-1, 1, 1)));
        var sheared = new SceneNode("s", new Matrix4x4(1, 0.5f, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1));
        var plan = Plan(Single(nodes: [trs, mirrored, sheared]));
        Assert.Equal(BlendReasonCodes.NodeTrs, Row(plan, SceneElementKind.Node, "transform", 0).ReasonCode);
        Assert.Equal(BlendReasonCodes.NodeReflection, Row(plan, SceneElementKind.Node, "transform", 1).ReasonCode);
        Assert.Equal(BlendReasonCodes.NodeShearParentInverse,
            Row(plan, SceneElementKind.Node, "transform", 2).ReasonCode);
    }

    /// <summary>An exactly rigid inverse bind is Exact; scaled helper evaluation retains an explicit validation gap.</summary>
    [Fact]
    public void SkinBindsClassify()
    {
        var influences = new SceneSkinInfluences(1, [0, 0, 0], [1, 1, 1]);
        var primitive = new ScenePrimitive("prim", Triangle(), [0, 1, 2], skinInfluences: influences);
        var node = new SceneNode("node", Matrix4x4.Identity, meshIndex: 0, skinIndex: 0);

        var rigid = Plan(Single(primitive, nodes: [node],
            skins: [new SceneSkin("s", [0], [Matrix4x4.CreateTranslation(0, 0, 1)])]));
        Assert.Equal(BlendReasonCodes.BindRigid, Row(rigid, SceneElementKind.Skin, "bind").ReasonCode);

        var scaled = Plan(Single(primitive, nodes: [node],
            skins: [new SceneSkin("s", [0], [Matrix4x4.CreateScale(2, 1, 1)])]));
        var row = Row(scaled, SceneElementKind.Skin, "bind");
        Assert.Equal(BlendReasonCodes.BindHelperEmpty, row.ReasonCode);
        Assert.Equal(ModelFidelityOutcome.Degraded, row.Outcome);

        var jointLocal = Plan(Single(primitive, nodes: [node],
            skins: [new SceneSkin("s", [0], []) { BindMode = SceneSkinBindMode.JointLocalIdentity }]));
        Assert.Equal(BlendReasonCodes.BindJointLocalIdentity,
            Row(jointLocal, SceneElementKind.Skin, "bind").ReasonCode);
    }

    /// <summary>Relative morphs are Converted for integer sources and Approximated within half an ulp otherwise.</summary>
    [Fact]
    public void MorphRowsClassify()
    {
        var integer = new SceneMorphTarget("i", [Vector3.One, Vector3.One, Vector3.One]);
        var fractional = new SceneMorphTarget("f", [new Vector3(0.1f), Vector3.Zero, Vector3.Zero]);
        var absolute = new SceneMorphTarget("a", [], absolutePositions: [Vector3.Zero, Vector3.UnitX, Vector3.UnitY]);
        var plan = Plan(Single(new ScenePrimitive("prim", Triangle(), [0, 1, 2],
            morphTargets: [integer, fractional, absolute])));
        var rows = plan.Fidelity.Rows
            .Where(r => r.Target.Kind == SceneElementKind.MorphTarget && r.FeatureId == "positions")
            .OrderBy(r => r.Target.MorphTargetIndex).ToArray();
        Assert.Equal(BlendReasonCodes.MorphRelativeInteger, rows[0].ReasonCode);
        Assert.Equal(ModelFidelityOutcome.Approximated, rows[1].Outcome);
        Assert.Equal(0.5, rows[1].Bounds!.ObservedError);
        Assert.Equal(BlendReasonCodes.MorphAbsolute, rows[2].ReasonCode);
    }

    /// <summary>Image packing follows the source form: legacy PNG, readable original, standard payload, missing.</summary>
    [Fact]
    public void ImagePackingFollowsTheSourceForm()
    {
        var descriptor = new SceneTextureDescriptor();
        var legacy = new SceneImage("legacy", PngSignature());
        var dds = new SceneImage("dds",
            new SceneImageSource("dds", descriptor,
                new SceneImagePayload("dds", BlendImageFormatAdmissionTests.Dds(98))));
        var ddx = new SceneImage("ddx", new SceneImageSource("ddx", descriptor, new SceneImagePayload("ddx", [1]),
            standardPayload: new SceneStandardImagePayload(new SceneImagePayload("dds", [2]), descriptor, "note",
                "evidence")));
        var missing = new SceneImage("missing",
            new SceneImageSource("dds", descriptor, null, missingReason: "not in any archive"));
        var plan = Plan(Single(images: [legacy, dds, ddx, missing]));
        Assert.Equal(
            [
                BlenderPackageImagePacking.LegacyPng, BlenderPackageImagePacking.Original,
                BlenderPackageImagePacking.StandardPayload, BlenderPackageImagePacking.Missing
            ],
            plan.Recipe.ImagePacking);
        Assert.Equal(ModelFidelityOutcome.Exact, Row(plan, SceneElementKind.Image, "packing", 1).Outcome);
        Assert.Equal(ModelFidelityOutcome.Converted, Row(plan, SceneElementKind.Image, "packing", 2).Outcome);
        Assert.Equal(BlendReasonCodes.ImageMissing, Row(plan, SceneElementKind.Image, "missing", 3).ReasonCode);
    }

    /// <summary>More rows than the shared report accepts fail Plan naming the count.</summary>
    [Fact]
    public void TooManyRowsFailNamingTheCount()
    {
        var primitives = Enumerable.Range(0, ModelFidelityReport.MaximumRows / 5 + 1)
            .Select(_ => new ScenePrimitive("p", Triangle(), [0, 1, 2]));
        var mesh = new SceneMesh("mesh", primitives);
        var document = new ModelDocument("test", "big", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)], [mesh]);
        var error = Assert.Throws<InvalidDataException>(() => Plan(document));
        Assert.Contains("65536", error.Message, StringComparison.Ordinal);
    }

    /// <summary>Explicit layer ids must exist; the base plan checks them and the layer rows are Exact.</summary>
    [Fact]
    public void LayerSetsAreExactAndExplicitIdsAreChecked()
    {
        var layers = new[] { new SceneLayerSet("a", "A", [0], true, "kind") };
        var document = Single(layerSets: layers);
        var plan = Plan(document,
            options: Options(layers: new ModelLayerSelection(ModelLayerSelectionMode.Explicit, ["a"])));
        Assert.Equal(ModelFidelityOutcome.Exact, Row(plan, SceneElementKind.Document, "layerSets/a").Outcome);
        Assert.Throws<InvalidDataException>(() =>
            Plan(document,
                options: Options(layers: new ModelLayerSelection(ModelLayerSelectionMode.Explicit, ["missing"]))));
    }

    /// <summary>
    ///     Creates a truncated PNG signature and IHDR prefix declaring a one-pixel image; it is not a complete decodable
    ///     PNG.
    /// </summary>
    private static byte[] PngSignature()
    {
        return [137, 80, 78, 71, 13, 10, 26, 10, 0, 0, 0, 13, 73, 72, 68, 82, 0, 0, 0, 1, 0, 0, 0, 1];
    }
}
