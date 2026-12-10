// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>
///     A Display document (NeversoftMultitool's v6 surfaces) reads COLOR_0 within [0, 1] through any sampler, is Opaque
///     or textured Mask with a BaseColor factor of one, and has no ordering, skin or morph; it never mixes with packet
///     programs.
/// </summary>
public sealed class ScenePs1GpuDisplayValidationTests
{
    private static readonly SceneMaterialRule Rule = new("ps1-gpu.fixture", SceneValueProvenance.Assumed, "synthetic fixture");

    /// <summary>
    ///     An untextured Opaque surface and a textured Mask surface sampled linearly, without packet streams, pass the
    ///     program check and the structural validation.
    /// </summary>
    [Fact]
    public void ADisplayDocumentNeedsNoPacketStreamsOrNearestSampler()
    {
        var document = Document(Display(), Display(), SceneAlphaMode.Mask, SceneTextureFilter.Linear);

        Assert.Empty(ScenePs1GpuValidation.Check(document));
        SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken);
    }

    /// <summary>One document holds one kind: a Display program beside a packet program is refused, in either order.</summary>
    [Fact]
    public void DisplayAndPacketProgramsDoNotMix()
    {
        var packet = new ScenePs1GpuProgram(Rule, SceneTextureCoordinateInterpolation.PerspectiveCorrect, false, false);

        Assert.Contains(ScenePs1GpuValidation.Check(Document(Display(), packet)),
            static problem => problem.Contains("mixes PS1 GPU surface kinds", StringComparison.Ordinal));
        Assert.Contains(ScenePs1GpuValidation.Check(Document(packet, Display())),
            static problem => problem.Contains("mixes PS1 GPU surface kinds", StringComparison.Ordinal));
    }

    /// <summary>A Display surface is Opaque or Mask, as NeversoftMultitool's v6 adapter admits it; Blend is refused by name.</summary>
    [Fact]
    public void ABlendedDisplaySurfaceIsRefused()
    {
        var problems = ScenePs1GpuValidation.Check(Document(Display(), Display(), SceneAlphaMode.Blend));

        Assert.Contains(problems, static problem =>
            problem.Contains("Material 1 (textured) has the alpha mode Blend", StringComparison.Ordinal));
        Assert.Single(problems);
    }

    /// <summary>
    ///     A Display surface's Mask cutoff reads its texel, so an untextured Mask surface is refused by name, as
    ///     NeversoftMultitool's v6 adapter refuses it.
    /// </summary>
    [Fact]
    public void AnUntexturedMaskDisplaySurfaceIsRefused()
    {
        var problems = ScenePs1GpuValidation.Check(Document(Display(), Display(),
            flat: Material("flat", Display(), null, SceneAlphaMode.Mask)));

        Assert.Contains(problems, static problem =>
            problem.Contains("Material 0 (flat) is an untextured Mask surface", StringComparison.Ordinal));
        Assert.Single(problems);
    }

    /// <summary>
    ///     The display program does not read the BaseColor factor, so a Display material whose factor is not one is
    ///     refused by name.
    /// </summary>
    [Fact]
    public void ADisplayMaterialWithABaseColorFactorIsRefused()
    {
        var problems = ScenePs1GpuValidation.Check(Document(Display(), Display(),
            flat: Material("flat", Display(), null, SceneAlphaMode.Opaque, new Vector4(1f, 0.5f, 1f, 1f))));

        Assert.Contains(problems, static problem =>
            problem.Contains("Material 0 (flat) has a BaseColor factor other than one", StringComparison.Ordinal));
        Assert.Single(problems);
    }

    /// <summary>
    ///     A Display surface's COLOR_0 is the original's 8-bit colour: a component above one or below zero, or a W other
    ///     than one, is refused by the vertex; zero and one themselves pass (the first test's corners hold both).
    /// </summary>
    [Fact]
    public void ADisplayColor0OutsideTheUnitRangeIsRefused()
    {
        foreach (var color in (Vector4[])[new(1.5f, 0f, 0f, 1f), new(0f, -0.25f, 0f, 1f), new(0.5f, 0.5f, 0.5f, 0.5f)])
        {
            var problems = ScenePs1GpuValidation.Check(Document(Display(), Display(), corner: color));

            Assert.Contains(problems, static problem =>
                problem.Contains("Mesh 0 primitive 0 vertex 1 has a COLOR_0 outside [0, 1]", StringComparison.Ordinal));
            Assert.Single(problems);
        }
    }

    /// <summary>Ordering belongs to packet surfaces; a Display primitive that carries it is refused by name.</summary>
    [Fact]
    public void ADisplayPrimitiveWithOrderingIsRefused()
    {
        var rule = new ScenePs1OrderingRule(Rule, 16, ScenePs1OrderingNegativeDepth.FirstEntry);
        var ordering = new ScenePs1Ordering(rule, new float[ScenePs1Ordering.CornerValues], [0], [0]);
        var problems = ScenePs1GpuValidation.Check(Document(Display(), Display(), ordering: ordering));

        Assert.Contains(problems, static problem =>
            problem.Contains("Mesh 0 primitive 0 carries PS1 ordering on a Display surface", StringComparison.Ordinal));
        // The packet ordering rules (every primitive ordered, one rule) do not run for a Display document.
        Assert.Single(problems);
    }

    /// <summary>A Display surface draws rigid corners: a skinned or morphed primitive is refused by name.</summary>
    [Fact]
    public void ASkinnedOrMorphedDisplayPrimitiveIsRefused()
    {
        var skinned = Document(Display(), Display(), skin: new SceneSkinInfluences(1, [0, 0, 0], [1f, 1f, 1f]));
        var morphed = Document(Display(), Display(),
            morph: new SceneMorphTarget("morph", [Vector3.Zero, Vector3.Zero, Vector3.UnitZ]));

        foreach (var document in new[] { skinned, morphed })
        {
            Assert.Contains(ScenePs1GpuValidation.Check(document), static problem =>
                problem.Contains("Mesh 0 primitive 0 is skinned or morphed on a Display surface", StringComparison.Ordinal));
        }
    }

    /// <summary>The texel address rule holds for both kinds: the v6 surface reads coordinate set 0 untransformed.</summary>
    [Fact]
    public void ADisplaySurfaceReadsCoordinateSetZero()
    {
        var problems = ScenePs1GpuValidation.Check(Document(Display(), Display(),
            texture: new SceneTextureBinding(0, 0) with { TextureCoordinateSet = 1 }));

        Assert.Contains(problems, static problem =>
            problem.Contains("other than coordinate set 0 untransformed", StringComparison.Ordinal));
    }

    private static ScenePs1GpuProgram Display() => ScenePs1GpuProgram.CreateDisplay(Rule);

    /// <summary>
    ///     Two one-triangle primitives without packet streams, one per material: an untextured Opaque surface (or the
    ///     given first material), then a textured one of the given alpha mode. The first primitive carries the given
    ///     ordering, skin or morph target, and the given COLOR_0 at its second corner.
    /// </summary>
    private static ModelDocument Document(ScenePs1GpuProgram first, ScenePs1GpuProgram second,
        SceneAlphaMode alphaMode = SceneAlphaMode.Opaque, SceneTextureFilter filter = SceneTextureFilter.Nearest,
        SceneTextureBinding? texture = null, ScenePs1Ordering? ordering = null, SceneSkinInfluences? skin = null,
        SceneMorphTarget? morph = null, SceneMaterial? flat = null, Vector4? corner = null)
    {
        SceneVertex[] vertices =
        [
            new(Vector3.Zero, Vector3.UnitZ, new Vector4(0.2f, 0.4f, 0.6f, 1f), Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitZ, new Vector4(1f, 0f, 0f, 1f), Vector2.UnitX),
            new(Vector3.UnitY, Vector3.UnitZ, new Vector4(0f, 0.05f, 1f, 1f), Vector2.UnitY)
        ];
        SceneVertex[] flatVertices = [vertices[0], vertices[1] with { Color = corner ?? vertices[1].Color }, vertices[2]];
        var flatPrimitive = new ScenePrimitive("flat", flatVertices, [0, 1, 2], 0, skinInfluences: skin,
            morphTargets: morph is null ? null : new[] { morph }) { Ps1Ordering = ordering };
        var textured = new ScenePrimitive("textured", vertices, [0, 1, 2], 1);
        return new ModelDocument("fixture", "ps1-gpu display", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)],
            [new SceneMesh("mesh", [flatPrimitive, textured])],
            [flat ?? Material("flat", first, null, SceneAlphaMode.Opaque), Material("textured", second,
                texture ?? new SceneTextureBinding(0, 0), alphaMode)],
            [Image()], [new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat, filter, filter)]);
    }

    /// <summary>
    ///     A material derived from a source carrying the program, the BaseColor factor (one unless given) and a render
    ///     state of the alpha mode, as a loader declares it, so the document passes the source-retaining structural
    ///     validation.
    /// </summary>
    private static SceneMaterial Material(string name, ScenePs1GpuProgram program, SceneTextureBinding? texture,
        SceneAlphaMode alphaMode, Vector4? baseColor = null)
    {
        var source = new SceneMaterialSource(baseColor ?? Vector4.One, true, SceneLightingModel.Lambert,
            texture is { } layer ? [ScenePaletteLightMaterials.BaseLayer(layer)] : null)
        {
            Ps1Gpu = program
        };
        var replace = new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero, clamp: false);
        var over = new SceneBlendEquation(new SceneBlendTerm(Vector4.Zero, Vector4.One, SceneBlendInput.SourceAlpha),
            new SceneBlendTerm(Vector4.One, -Vector4.One, SceneBlendInput.SourceAlpha));
        var state = new SceneRenderState(
            alphaMode == SceneAlphaMode.Blend
                ? new SceneBlendState(over, over)
                : new SceneBlendState(replace, replace, false),
            alphaMode == SceneAlphaMode.Mask
                ? new SceneAlphaTest(SceneCompareFunction.GreaterEqual, 0.5)
                : new SceneAlphaTest(SceneCompareFunction.Always, 0, enabled: false));
        var material = SceneMaterial.FromSource(name, source, state);
        Assert.Equal(alphaMode, material.AlphaMode);
        return material;
    }

    private static SceneImage Image() => new("texture", Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVQIHWP4z8DwHwAFgAI/ScLbtAAAAABJRU5ErkJggg=="));
}
