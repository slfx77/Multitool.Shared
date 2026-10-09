using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks source render-state retention and the boundary between structural admission and legacy rendering.</summary>
public sealed class SceneRenderStateTests
{
    /// <summary>Absent source fields remain undeclared instead of acquiring backend or engine defaults.</summary>
    [Fact]
    public void UnspecifiedRenderFieldsRemainAbsent()
    {
        var state = new SceneRenderState();
        Assert.Null(state.Blend);
        Assert.Null(state.AlphaTest);
        Assert.Null(state.Depth);
        Assert.Null(state.Stencil);
        Assert.Null(state.Cull);
        Assert.Null(state.FrontFace);
        Assert.Null(state.DrawOrder);
        Assert.Null(state.VertexColorUse);
        Assert.Null(state.ViewAngleOpacity);
        Assert.Null(state.ViewDepthOffset);
    }

    /// <summary>Explicit view-depth terms retain independent units and leave raw raster bias and geometry untouched.</summary>
    [Fact]
    public void ViewDepthOffsetRetainsExactTermsWithoutChangingRawDepthState()
    {
        var offset = new SceneViewDepthOffset(.9984, -.0016, -.00008);
        var depth = new SceneDepthState(false, true, SceneCompareFunction.GreaterEqual, -2.75, .125);
        var state = new SceneRenderState(depth: depth, viewDepthOffset: offset);
        var material = new SceneMaterial("view-depth", Vector4.One) { RenderState = state };
        var document = Document([material]);
        var token = TestContext.Current.CancellationToken;
        SceneValidation.ValidateStructure(document, token);
        Assert.Throws<InvalidDataException>(() => SceneValidation.Validate(document, token));
        Assert.Throws<InvalidDataException>(() => new ScenePoseEvaluator(document, token));
        var evaluator = ScenePoseEvaluator.CreateRetainingSourceMaterials(document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);
        Assert.Same(offset, state.ViewDepthOffset);
        Assert.Same(depth, state.Depth);
        Assert.Equal(.9984, offset.PerspectiveScale);
        Assert.Equal(-.0016, offset.PerspectiveOffset);
        Assert.Equal(-.00008, offset.OrthographicOffset);
        Assert.Equal(-2.75, depth.ConstantBias);
        Assert.Equal(.125, depth.SlopeBias);
        Assert.False(depth.Test);
        Assert.True(depth.Write);
        Assert.Equal(document.Meshes[0].Primitives[0].Vertices.Select(static vertex => vertex.Position),
            pose.GetWorldPositions(0).ToArray());
        Assert.Same(state, evaluator.Document.Materials[0].RenderState);
    }

    /// <summary>Finite positive scales and the closed orthographic interval are retained without backend clamping.</summary>
    /// <param name="orthographicOffset">An exact boundary or neutral normalized offset.</param>
    [Theory]
    [InlineData(-1d)]
    [InlineData(0d)]
    [InlineData(1d)]
    public void ViewDepthOffsetAdmitsClosedOrthographicRange(double orthographicOffset)
    {
        var offset = new SceneViewDepthOffset(double.Epsilon, -double.MaxValue, orthographicOffset);
        Assert.Equal(double.Epsilon, offset.PerspectiveScale);
        Assert.Equal(-double.MaxValue, offset.PerspectiveOffset);
        Assert.Equal(orthographicOffset, offset.OrthographicOffset);
    }

    /// <summary>Perspective scale cannot reverse distance, collapse it or carry nonfinite data.</summary>
    /// <param name="scale">The invalid perspective multiplier.</param>
    [Theory]
    [InlineData(0d)]
    [InlineData(-1d)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void ViewDepthOffsetRejectsInvalidScale(double scale)
    {
        Assert.Throws<ArgumentOutOfRangeException>("perspectiveScale", () => new SceneViewDepthOffset(scale, 0, 0));
    }

    /// <summary>Both additive domains reject nonfinite values independently.</summary>
    /// <param name="offset">A nonfinite value in either additive domain.</param>
    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void ViewDepthOffsetRejectsNonfiniteOffsets(double offset)
    {
        Assert.Throws<ArgumentOutOfRangeException>("perspectiveOffset", () => new SceneViewDepthOffset(1, offset, 0));
        Assert.Throws<ArgumentOutOfRangeException>("orthographicOffset", () => new SceneViewDepthOffset(1, 0, offset));
    }

    /// <summary>Orthographic offsets outside the normalized contract are rejected rather than clamped.</summary>
    /// <param name="offset">A finite value just beyond a valid endpoint.</param>
    [Theory]
    [InlineData(-1.0000000000000002)]
    [InlineData(1.0000000000000002)]
    public void ViewDepthOffsetRejectsOutOfRangeOrthographicOffset(double offset)
    {
        Assert.Throws<ArgumentOutOfRangeException>("orthographicOffset", () => new SceneViewDepthOffset(1, 0, offset));
    }

    /// <summary>Disabled states survive composition with their authored parameters and remain distinct from absent fields.</summary>
    [Fact]
    public void ExplicitlyDisabledStatesRemainPresent()
    {
        var blend = new SceneBlendState(new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.One),
            new SceneBlendEquation(SceneBlendTerm.Zero, SceneBlendTerm.One), false);
        var alpha = new SceneAlphaTest(SceneCompareFunction.Never, 128, 128, false);
        var depth = new SceneDepthState(false, true, SceneCompareFunction.GreaterEqual, -1, 2);
        var stencilTest = new SceneStencilTest(SceneCompareFunction.Never, 7, 0xF0, 0x0F,
            passOperation: SceneStencilOperation.Replace, enabled: false);
        var stencil = new SceneStencilState(SceneStencilDrawMode.Both, stencilTest);
        var angle = new SceneViewAngleOpacity(.75, .25, -1, 4, enabled: false);
        var state = new SceneRenderState(blend, alpha, depth, stencil,
            SceneCullMode.None, viewAngleOpacity: angle);
        Assert.Same(blend, state.Blend);
        Assert.False(blend.Enabled);
        Assert.Same(SceneBlendTerm.One, blend.ColorEquation.DestinationFactor);
        Assert.Same(SceneBlendTerm.Zero, blend.AlphaEquation.SourceFactor);
        Assert.Same(alpha, state.AlphaTest);
        Assert.False(alpha.Enabled);
        Assert.Equal(128d, alpha.Reference);
        Assert.Same(depth, state.Depth);
        Assert.False(depth.Test);
        Assert.True(depth.Write);
        Assert.Same(stencil, state.Stencil);
        Assert.Same(stencilTest, stencil.Test);
        Assert.False(stencilTest.Enabled);
        Assert.Equal(SceneStencilOperation.Replace, stencilTest.PassOperation);
        Assert.Equal(SceneCullMode.None, state.Cull);
        Assert.Same(angle, state.ViewAngleOpacity);
        Assert.False(angle.Enabled);
        Assert.Equal(4d, angle.StopOpacity);
    }

    /// <summary>Orientation-specific culling requires an explicit winding instead of assuming the viewer's convention.</summary>
    /// <param name="cull">The orientation-specific culling rule.</param>
    [Theory]
    [InlineData(SceneCullMode.Front)]
    [InlineData(SceneCullMode.Back)]
    public void OrientationSpecificCullingRequiresFrontFace(SceneCullMode cull)
    {
        Assert.Throws<ArgumentException>(() => new SceneRenderState(cull: cull));
        var clockwise = new SceneRenderState(cull: cull, frontFace: SceneFaceWinding.Clockwise);
        Assert.Equal(cull, clockwise.Cull);
        Assert.Equal(SceneFaceWinding.Clockwise, clockwise.FrontFace);
        var counterclockwise = new SceneRenderState(cull: cull, frontFace: SceneFaceWinding.CounterClockwise);
        Assert.Equal(SceneFaceWinding.CounterClockwise, counterclockwise.FrontFace);
        Assert.Null(new SceneRenderState(cull: SceneCullMode.None).FrontFace);
        Assert.Null(new SceneRenderState(cull: SceneCullMode.FrontAndBack).FrontFace);
    }

    /// <summary>Invalid source-state enum values are rejected without casting them into renderer-specific identifiers.</summary>
    [Fact]
    public void RenderCompositionRejectsUnknownEnums()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneRenderState(cull: (SceneCullMode)255));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneRenderState(frontFace: (SceneFaceWinding)255));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneDrawOrder(0, (SceneDrawSort)255));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneVertexColorUse((SceneVertexColorSource)255,
            SceneVertexLightingMode.Emissive, Vector4.One));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneVertexColorUse(SceneVertexColorSource.Ignore,
            (SceneVertexLightingMode)255, Vector4.One));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneViewAngleOpacity(0, 1, 0, 1,
            provenance: (SceneValueProvenance)255));
    }

    /// <summary>
    ///     Blending and testing coexist without changing portable alpha defaults; strict consumers reject the unlowered
    ///     source state.
    /// </summary>
    [Fact]
    public void SourceRenderStateIsRetainedWithoutInventingPortableSummary()
    {
        var blend = new SceneBlendState(new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.One),
            new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero));
        var alpha = new SceneAlphaTest(SceneCompareFunction.Greater, 128.0 / 255, 128);
        var order = new SceneDrawOrder(-17, SceneDrawSort.BackToFront);
        var state = new SceneRenderState(blend, alpha, drawOrder: order,
            cull: SceneCullMode.Back, frontFace: SceneFaceWinding.Clockwise);
        var material = new SceneMaterial("source", Vector4.One) { RenderState = state };
        var materialInput = new List<SceneMaterial> { material };
        var document = Document(materialInput);
        materialInput.Clear();

        SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken);
        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.Validate(document, TestContext.Current.CancellationToken));
        Assert.Throws<InvalidDataException>(() =>
            new ScenePoseEvaluator(document, TestContext.Current.CancellationToken));
        Assert.Same(material, Assert.Single(document.Materials));
        Assert.Same(state, material.RenderState);
        Assert.Same(blend, state.Blend);
        Assert.Same(alpha, state.AlphaTest);
        Assert.Same(order, state.DrawOrder);
        Assert.Equal(-17, order.Priority);
        Assert.Equal(SceneDrawSort.BackToFront, order.Sort);
        Assert.Equal(SceneAlphaMode.Opaque, material.AlphaMode);
        Assert.Equal(.5f, material.AlphaCutoff);
        Assert.False(material.DoubleSided);
        Assert.Equal(SceneFaceWinding.Clockwise, state.FrontFace);
        Assert.Equal(128UL, alpha.RawReference);
    }

    /// <summary>Even an empty explicit source-state object requires admission before a legacy consumer may ignore it.</summary>
    [Fact]
    public void ExplicitSourceStateIsNotTreatedAsAbsentByLegacyConsumers()
    {
        var material = new SceneMaterial("declared", Vector4.One) { RenderState = new SceneRenderState() };
        var document = Document([material]);
        SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken);
        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.Validate(document, TestContext.Current.CancellationToken));
        Assert.Throws<InvalidDataException>(() =>
            new ScenePoseEvaluator(document, TestContext.Current.CancellationToken));
        Assert.NotNull(material.RenderState);
    }

    /// <summary>
    ///     Existing portable material defaults remain accepted without requiring source state or changing lighting
    ///     factors.
    /// </summary>
    [Fact]
    public void PortableMaterialDefaultsRemainLegacyValid()
    {
        var material = new SceneMaterial("portable", Vector4.One);
        var document = Document([material]);
        SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken);
        SceneValidation.Validate(document, TestContext.Current.CancellationToken);
        var evaluator = new ScenePoseEvaluator(document, TestContext.Current.CancellationToken);
        Assert.Same(document, evaluator.Document);
        Assert.Null(material.RenderState);
        Assert.Null(material.NormalTexture);
        Assert.Equal(1f, material.NormalScale);
        Assert.Equal(SceneAlphaMode.Opaque, material.AlphaMode);
        Assert.True(material.Unlit);
        Assert.Equal(SceneLightingModel.Lambert, material.LightingModel);
        Assert.Equal(Vector3.Zero, material.EmissiveFactor);
        Assert.Equal(1f, material.EmissiveStrength);
        Assert.Equal(0f, material.MetallicFactor);
        Assert.Equal(1f, material.RoughnessFactor);
        Assert.Equal(Vector3.One, material.SpecularColorFactor);
        Assert.Equal(1.5f, material.IndexOfRefraction);
    }

    /// <summary>Finite signed and HDR source factors remain exact while legacy unit-range admission stays strict.</summary>
    [Fact]
    public void StructuralValidationPreservesSignedHdrMaterialFactors()
    {
        var color = new Vector4(-.25f, 8f, 1.5f, 2f);
        var emission = new Vector3(4f, -.75f, 2f);
        var material = new SceneMaterial("hdr source", color)
        {
            EmissiveFactor = emission,
            EmissiveStrength = 3.5f,
            SpecularColorFactor = new Vector3(2, 3, 4),
            IndexOfRefraction = 2
        };
        var document = Document([material]);
        SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken);
        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.Validate(document, TestContext.Current.CancellationToken));
        Assert.Equal(color, material.BaseColor);
        Assert.Equal(emission, material.EmissiveFactor);
        Assert.Equal(3.5f, material.EmissiveStrength);
        Assert.True(material.Unlit);
        Assert.Null(material.RenderState);
    }

    /// <summary>Unlit source emission and lighting-map declarations are retained without claiming legacy export support.</summary>
    [Fact]
    public void UnlitSourceLightingMapsAndEmissionRemainStructurallyValid()
    {
        var material = new SceneMaterial("source lighting", Vector4.One)
        {
            EmissiveFactor = new Vector3(.25f),
            NormalTexture = new SceneTextureBinding(0, 0)
        };
        var basis = Document([material]);
        var png = Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+aFioAAAAASUVORK5CYII=");
        var document = new ModelDocument("fixture", "lighting", basis.Scenes, basis.Nodes, basis.Meshes,
            basis.Materials, [new SceneImage("normal", png)],
            [new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat)]);
        SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken);
        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.Validate(document, TestContext.Current.CancellationToken));
        Assert.True(material.HasLightingMaps);
        Assert.True(material.Unlit);
        Assert.Equal(new SceneTextureBinding(0, 0), material.NormalTexture);
        Assert.Equal(new Vector3(.25f), material.EmissiveFactor);
    }

    /// <summary>Structural range preservation does not admit a nonfinite base or emitted color.</summary>
    /// <param name="emission">Whether the invalid component is in emission instead of base color.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StructuralValidationRejectsNonfiniteMaterialColors(bool emission)
    {
        var material = new SceneMaterial("invalid", emission ? Vector4.One : new Vector4(1, float.NaN, 1, 1))
        {
            EmissiveFactor = emission ? new Vector3(0, float.NaN, 0) : Vector3.Zero
        };
        Assert.Throws<InvalidDataException>(() => SceneValidation.ValidateStructure(Document([material]),
            TestContext.Current.CancellationToken));
    }

    /// <summary>Vertex RGB routing and opacity usage stay independent, with signed and HDR scale components retained by value.</summary>
    [Fact]
    public void VertexColorRoutingRetainsIndependentAlphaAndScale()
    {
        var scale = new Vector4(-1, 2, .5f, 4);
        var rgbIgnored = new SceneVertexColorUse(SceneVertexColorSource.Ignore,
            SceneVertexLightingMode.EmissiveAmbientDiffuse, scale, true);
        var emissive = new SceneVertexColorUse(SceneVertexColorSource.Emissive,
            SceneVertexLightingMode.Emissive, scale, false);
        scale.X = 100;
        Assert.Equal(SceneVertexColorSource.Ignore, rgbIgnored.Source);
        Assert.True(rgbIgnored.UseAlphaForOpacity);
        Assert.Equal(SceneVertexLightingMode.EmissiveAmbientDiffuse, rgbIgnored.Lighting);
        Assert.Equal(SceneVertexColorSource.Emissive, emissive.Source);
        Assert.False(emissive.UseAlphaForOpacity);
        Assert.Equal(new Vector4(-1, 2, .5f, 4), emissive.NeutralScale);
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneVertexColorUse(SceneVertexColorSource.AmbientDiffuse,
            SceneVertexLightingMode.EmissiveAmbientDiffuse, new Vector4(1, 1, 1, float.NaN)));
    }

    /// <summary>
    ///     View-angle ramps preserve reversed spans, signed multipliers and reader-specific degeneracy policy without
    ///     angle conversion.
    /// </summary>
    [Fact]
    public void ViewAngleOpacityRetainsExactRampAndEvidence()
    {
        var ramp = new SceneViewAngleOpacity(.875, -.125, 2.5, -.25,
            false, degenerateSpanTolerance: 1e-6, degenerateWeight: .75,
            provenance: SceneValueProvenance.ReverseEngineered, evidence: " verified source ramp ");
        var state = new SceneRenderState(viewAngleOpacity: ramp);
        Assert.Same(ramp, state.ViewAngleOpacity);
        Assert.Equal(.875, ramp.StartCosine);
        Assert.Equal(-.125, ramp.StopCosine);
        Assert.Equal(2.5, ramp.StartOpacity);
        Assert.Equal(-.25, ramp.StopOpacity);
        Assert.False(ramp.AbsoluteDot);
        Assert.True(ramp.Enabled);
        Assert.Equal(1e-6, ramp.DegenerateSpanTolerance);
        Assert.Equal(.75, ramp.DegenerateWeight);
        Assert.Equal(SceneValueProvenance.ReverseEngineered, ramp.Provenance);
        Assert.Equal(" verified source ramp ", ramp.Evidence);
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneViewAngleOpacity(double.NaN, 1, 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneViewAngleOpacity(0, 1, 0, double.PositiveInfinity));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SceneViewAngleOpacity(0, 1, 0, 1, degenerateSpanTolerance: -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneViewAngleOpacity(0, 1, 0, 1, degenerateWeight: 1.25));
    }

    /// <summary>Creates one complete triangle with an explicitly referenced material and copied root collections.</summary>
    /// <param name="materials">The material source collection that the document must snapshot.</param>
    /// <returns>A complete model with valid geometry and material index zero.</returns>
    private static ModelDocument Document(IEnumerable<SceneMaterial> materials)
    {
        return new ModelDocument("fixture", "render state",
            [new SceneDefinition("scene", [0])],
            [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)],
            [new SceneMesh("mesh", [new ScenePrimitive("triangle", ScenePoseTestScenes.Vertices(), [0, 1, 2], 0)])],
            materials);
    }
}
