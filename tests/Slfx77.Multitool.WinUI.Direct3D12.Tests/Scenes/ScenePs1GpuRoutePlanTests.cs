// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;
using static Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes.ScenePs1GpuTestScenes;
using SceneDrawOrder = Slfx77.Multitool.Core.Models.SceneDrawOrder;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes;

/// <summary>What a PS1 GPU route plans, declares and refuses, before any native work.</summary>
public sealed class ScenePs1GpuRoutePlanTests
{
    private static readonly Corner[] Triangle =
    [
        new(new Vector3(0, 0, 0), new Vector2(0, 0), (128, 128, 128), true, false),
        new(new Vector3(1, 0, 0), new Vector2(1, 0), (128, 128, 128), true, false),
        new(new Vector3(0, 1, 0), new Vector2(0, 1), (128, 128, 128), true, false)
    ];

    /// <summary>Two viewers of the same packet can change either effect without changing coverage or each other.</summary>
    [Fact]
    public void LiveViewerFlagsReachBothBlendStepsAndPicking()
    {
        var program = Program(SceneTextureCoordinateInterpolation.ScreenLinear, true, true, ScenePs1GpuBlendRate.Add);
        var material = Material("masked", program, 0, SceneAlphaMode.Mask);
        var viewer = new ScenePs1GpuViewerSettings();
        var other = new ScenePs1GpuViewerSettings();
        const uint both = ScenePs1GpuConstants.PerspectiveTexels | ScenePs1GpuConstants.FullColor;
        var original = ScenePs1GpuConstants.SurfaceFlags(material, program);
        Assert.Equal(both, viewer.Flags);
        Check(false, true, ScenePs1GpuConstants.PerspectiveTexels);
        Check(true, false, ScenePs1GpuConstants.FullColor);
        Check(true, true, 0);
        Check(false, false, both);
        Assert.Equal(both, other.Flags);
        Assert.Equal(original, ScenePs1GpuConstants.SurfaceFlags(material, program));

        void Check(bool warped, bool reduced, uint expected)
        {
            viewer.SetOriginalHardware(warped, reduced);
            Assert.Equal(both, other.Flags);
            Span<ScenePs1GpuDrawStep> steps = stackalloc ScenePs1GpuDrawStep[ScenePs1GpuDrawStep.MaximumSteps];
            Assert.Equal(2, ScenePs1GpuDrawStep.Plan(material, program, false, false, false, steps, viewer.Flags));
            Assert.Equal(original | expected | ScenePs1GpuConstants.SolidTexelsOnly, steps[0].SurfaceFlags);
            Assert.Equal(original | expected | ScenePs1GpuConstants.MarkedTexelsOnly, steps[1].SurfaceFlags);
            Assert.Equal(1, ScenePs1GpuDrawStep.Plan(material, program, true, false, false, steps, viewer.Flags));
            Assert.Equal(original | expected, steps[0].SurfaceFlags);
        }
    }

    /// <summary>A document without programs gets an empty plan: nothing declared, the default colour domain.</summary>
    [Fact]
    public void DocumentWithoutProgramsGetsAnEmptyRoute()
    {
        var primitive = new ScenePrimitive("plain", [.. Triangle.Select(static corner =>
            new SceneVertex(corner.Position, Vector3.UnitZ, Vector4.One, corner.TexCoord))], [0, 1, 2], 0);
        var document = Document([new SceneMaterial("plain", Vector4.One)], [], [new SceneMesh("plain", [primitive])],
            [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)]);
        var plan = ScenePs1GpuRoutePlan.Create(document);
        Assert.True(plan.IsEmpty);
        Assert.Empty(plan.Primitives);
        Assert.Null(plan.Ordering);
        Assert.Same(document, plan.Document);
        Assert.Equal(NativeSceneColorDomain.LinearLightSrgb, plan.ColorDomain);
        Assert.Equal(NativeSceneColorDomain.LinearLightSrgb, ScenePs1GpuRoutePlan.ColorDomainOf(document));
    }

    /// <summary>
    ///     Every primitive is declared with its streams found by semantic (attribute index = the stream's position) at
    ///     slots 1 and 2 and Shared's stock submission; a display-encoded program asks for the display domain.
    /// </summary>
    [Fact]
    public void PrimitivesBindTheirStreamsBySemantic()
    {
        var document = Single(Program(SceneTextureCoordinateInterpolation.ScreenLinear, true, true), 255);
        var plan = ScenePs1GpuRoutePlan.Create(document);
        var route = Assert.Single(plan.Primitives);
        Assert.Equal(NativeSceneBlendSubmission.StockSplit, route.BlendSubmission);
        var primitive = document.Meshes[0].Primitives[0];
        Assert.Collection(route.Attributes,
            binding =>
            {
                Assert.Equal(ScenePs1GpuProgram.PacketColorSemantic,
                    primitive.Attributes[binding.AttributeIndex].Semantic);
                Assert.Equal(1, binding.InputSlot);
            },
            binding =>
            {
                Assert.Equal(ScenePs1GpuProgram.PrimitiveFlagsSemantic,
                    primitive.Attributes[binding.AttributeIndex].Semantic);
                Assert.Equal(2, binding.InputSlot);
            });
        Assert.Equal(NativeSceneColorDomain.DisplaySrgbOpaque, plan.ColorDomain);
        Assert.Equal(NativeSceneColorDomain.DisplaySrgbOpaque, ScenePs1GpuRoutePlan.ColorDomainOf(document));
        Assert.False(plan.HasSky);
    }

    /// <summary>A blended material whose image holds an alpha that is no texel class is refused by name.</summary>
    /// <param name="alpha">The offending alpha; 255 reads as solid only on a surface without a rate.</param>
    [Theory]
    [InlineData(255)]
    [InlineData(128)]
    public void BlendedImageWithANonClassAlphaIsRefused(int alpha)
    {
        var document = Single(Program(SceneTextureCoordinateInterpolation.ScreenLinear, true, true,
            ScenePs1GpuBlendRate.Add), (byte)alpha);
        var refusal = Assert.Throws<NotSupportedException>(() => ScenePs1GpuRoutePlan.Create(document));
        Assert.Contains("material 0 (surface)", refusal.Message, StringComparison.Ordinal);
        Assert.Contains($"alpha {alpha}", refusal.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     A solid wall (material 0) and a blended window (material 1), placed by the nodes "window" then "wall" (or the
    ///     reverse), both world or both sky; under a rule, each one's triangle carries its bias and rank.
    /// </summary>
    private static ModelDocument WindowAndWall(SceneMaterial window, bool sky, bool wallFirst = false,
        ScenePs1OrderingRule? rule = null, (int Bias, int Rank) windowOrder = default,
        (int Bias, int Rank) wallOrder = default)
    {
        var wall = Material("wall", Program(SceneTextureCoordinateInterpolation.ScreenLinear, false, true), null);
        var presentation = sky ? new SceneNodePresentation(true) : null;
        SceneNode[] nodes =
        [
            new SceneNode("window", Matrix4x4.Identity, meshIndex: 1, presentation: presentation),
            new SceneNode("wall", Matrix4x4.Identity, meshIndex: 0, presentation: presentation)
        ];
        return Document([wall, window], [],
            [new SceneMesh("wall", [Primitive(0, Triangle, [0, 1, 2], Order(wallOrder))]),
                new SceneMesh("window", [Primitive(1, Triangle, [0, 1, 2], Order(windowOrder))])],
            wallFirst ? [nodes[1], nodes[0]] : nodes);

        ScenePs1Ordering? Order((int Bias, int Rank) order)
        {
            return rule is null
                ? null
                : new ScenePs1Ordering(rule, new float[ScenePs1Ordering.CornerValues], [order.Bias], [order.Rank]);
        }
    }

    /// <summary>The runtime decode's classes 0, 253 and 254 plan on a blended surface.</summary>
    [Fact]
    public void BlendedImageWithTheThreeClassesPlans()
    {
        var program = Program(SceneTextureCoordinateInterpolation.ScreenLinear, true, true,
            ScenePs1GpuBlendRate.Average);
        var image = Png(3, 1, static (x, _) => new ScenePaletteEntry(10, 20, 30, (byte)(x == 0 ? 0 : 252 + x)));
        var document = Document([Material("surface", program, 0, SceneAlphaMode.Mask)], [image],
            [new SceneMesh("mesh", [Primitive(0, Triangle, [0, 1, 2])])],
            [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)]);
        var plan = ScenePs1GpuRoutePlan.Create(document);
        Assert.Equal(ScenePs1GpuBlendRate.Average, Assert.Single(plan.BlendRates));
    }

    /// <summary>An ordering that leaves a primitive out is refused with the validation's own message.</summary>
    [Fact]
    public void IncompleteOrderingIsRefusedWithTheValidationMessage()
    {
        var rule = new ScenePs1OrderingRule(Rule, 16, ScenePs1OrderingNegativeDepth.FirstEntry);
        var program = Program(SceneTextureCoordinateInterpolation.ScreenLinear, false, true);
        var ordered = Primitive(0, Triangle, [0, 1, 2], new ScenePs1Ordering(rule, new float[12], [0], [3]));
        var unordered = Primitive(0, Triangle, [0, 1, 2]);
        var document = Document([Material("surface", program, null)], [],
            [new SceneMesh("mesh", [ordered, unordered])], [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)]);
        var problems = ScenePs1GpuValidation.Check(document);
        Assert.NotEmpty(problems);
        var refusal = Assert.Throws<NotSupportedException>(() => ScenePs1GpuRoutePlan.Create(document));
        Assert.Equal(string.Join(" ", problems), refusal.Message);
        Assert.Contains("has no PS1 ordering in a document ordered by one", refusal.Message, StringComparison.Ordinal);
    }

    /// <summary>An ordered document builds one record per triangle, each primitive's records in a row.</summary>
    [Fact]
    public void OrderedDocumentBuildsItsRecords()
    {
        var rule = new ScenePs1OrderingRule(Rule, 16, ScenePs1OrderingNegativeDepth.LastEntry);
        var program = Program(SceneTextureCoordinateInterpolation.ScreenLinear, false, true);
        var corners = Enumerable.Range(0, 12).Select(static value => (float)value).ToArray();
        var first = Primitive(0, Triangle, [0, 1, 2], new ScenePs1Ordering(rule, corners, [-7], [11]));
        var second = Primitive(0, [.. Triangle, .. Triangle], [0, 1, 2, 3, 4, 5],
            new ScenePs1Ordering(rule, [.. corners, .. corners], [1, 2], [12, 13]));
        var document = Document([Material("surface", program, null)], [], [new SceneMesh("mesh", [first, second])],
            [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)]);
        var records = ScenePs1GpuRoutePlan.Create(document).Ordering!;
        Assert.Equal(rule, records.Rule);
        Assert.Equal(0u, records.FirstRecord(0, 0));
        Assert.Equal(1u, records.FirstRecord(0, 1));
        Assert.Equal(3 * ScenePs1GpuOrderingRecords.WordsPerFace, records.Words.Length);
        Assert.Equal(unchecked((uint)-7), records.Words[3]);
        Assert.Equal(11u, records.Words[7]);
        Assert.Equal(BitConverter.SingleToUInt32Bits(11), records.Words[14]);
        Assert.Equal(13u, records.Words[2 * ScenePs1GpuOrderingRecords.WordsPerFace + 7]);
    }

    /// <summary>A material in another alpha mode than Opaque or Mask is refused by name.</summary>
    [Fact]
    public void BlendAlphaModeIsRefused()
    {
        var program = Program(SceneTextureCoordinateInterpolation.ScreenLinear, false, true);
        var document = Document([Material("soft", program, null, SceneAlphaMode.Blend)], [],
            [new SceneMesh("mesh", [Primitive(0, Triangle, [0, 1, 2])])],
            [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)]);
        var refusal = Assert.Throws<NotSupportedException>(() => ScenePs1GpuRoutePlan.Create(document));
        Assert.Contains("material 0 (soft)", refusal.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     A rate material a world node places at the solid materials' priority is refused by name: Shared would draw it
    ///     in instance order, so a solid surface behind it drawn later would cover its blend.
    /// </summary>
    [Fact]
    public void BlendMaterialAtTheSolidPriorityIsRefused()
    {
        var window = Material("window", Program(SceneTextureCoordinateInterpolation.ScreenLinear, false, true,
            ScenePs1GpuBlendRate.Average), null);
        var refusal = Assert.Throws<NotSupportedException>(() => ScenePs1GpuRoutePlan.Create(WindowAndWall(window,
            false)));
        Assert.Contains("material 1 (window)", refusal.Message, StringComparison.Ordinal);
        Assert.Contains("DrawOrder priority above", refusal.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     NeversoftMultitool's packet blend material (draw order priority 1, back to front, no blend state) plans: it
    ///     draws after the solid materials at priority 0, though its node comes first.
    /// </summary>
    [Fact]
    public void PacketBlendShapeDrawsAfterTheSolidMaterials()
    {
        var source = new SceneMaterialSource(Vector4.One, true, SceneLightingModel.Lambert)
        {
            Ps1Gpu = Program(SceneTextureCoordinateInterpolation.ScreenLinear, false, true,
                ScenePs1GpuBlendRate.Average)
        };
        var window = SceneMaterial.FromSource("window", source,
            new SceneRenderState(drawOrder: new SceneDrawOrder(1, SceneDrawSort.BackToFront)));
        Assert.Null(window.RenderState!.Blend);
        var plan = ScenePs1GpuRoutePlan.Create(WindowAndWall(window, false));
        Assert.Equal(2, plan.Primitives.Count);
        Assert.All(plan.Primitives,
            static route => Assert.Equal(NativeSceneBlendSubmission.StockSplit, route.BlendSubmission));
    }

    /// <summary>The sky's haze: rate Add, untextured.</summary>
    private static SceneMaterial Haze()
    {
        return Material("haze", Program(SceneTextureCoordinateInterpolation.ScreenLinear, false, true,
            ScenePs1GpuBlendRate.Add), null);
    }

    /// <summary>
    ///     An unordered sky draws without depth, a painter in instance order, which is the writer's layer order: a sky
    ///     node placing a rate material before a sky node placing a solid one plans, as does the reverse.
    /// </summary>
    [Fact]
    public void UnorderedSkyPaintsInInstanceOrder()
    {
        foreach (var wallFirst in (bool[])[false, true])
        {
            var plan = ScenePs1GpuRoutePlan.Create(WindowAndWall(Haze(), true, wallFirst));
            Assert.True(plan.HasSky);
            Assert.Null(plan.Ordering);
        }
    }

    /// <summary>
    ///     In an ordered sky, a later layer's solid triangle with a smaller rank than the earlier haze (the console paints
    ///     it after the haze, as NeversoftMultitool ranks later layers) plans: its smaller key wins the depth test.
    /// </summary>
    [Fact]
    public void OrderedSkyLaterLayerWithASmallerKeyPlans()
    {
        var rule = new ScenePs1OrderingRule(Rule, 16, ScenePs1OrderingNegativeDepth.LastEntry);
        var plan = ScenePs1GpuRoutePlan.Create(WindowAndWall(Haze(), true, false, rule, (0, 7), (0, 3)));
        Assert.True(plan.HasSky);
        Assert.NotNull(plan.Ordering);
    }

    /// <summary>
    ///     In an ordered sky, a solid triangle drawn after the haze with a larger key lies behind the haze's STP texels,
    ///     which write no depth, and would cover them: it is refused by name.
    /// </summary>
    [Fact]
    public void OrderedSkySolidBehindAnEarlierBlendIsRefused()
    {
        var rule = new ScenePs1OrderingRule(Rule, 16, ScenePs1OrderingNegativeDepth.LastEntry);
        var refusal = Assert.Throws<NotSupportedException>(() =>
            ScenePs1GpuRoutePlan.Create(WindowAndWall(Haze(), true, false, rule, (0, 3), (0, 7))));
        Assert.Contains("material 0 (wall) in sky node 1 (wall) primitive 0", refusal.Message,
            StringComparison.Ordinal);
        Assert.Contains("material 1 (haze) in sky node 0 (window) primitive 0", refusal.Message,
            StringComparison.Ordinal);
    }

    /// <summary>
    ///     A rate sky triangle must sit in the console's last entry, behind every world face, since the sky draws first:
    ///     bias 0 puts the background depth there and plans; bias -20000 moves it to entry 3191, inside the table, and is
    ///     refused by name.
    /// </summary>
    /// <param name="bias">The haze's bias.</param>
    /// <param name="entry">Its entry; 4095 is the last.</param>
    [Theory]
    [InlineData(0, 4095)]
    [InlineData(-20000, 3191)]
    public void SkyBlendMustSitInTheLastEntry(int bias, int entry)
    {
        var rule = new ScenePs1OrderingRule(Rule, 16, ScenePs1OrderingNegativeDepth.FirstEntry);
        Assert.Equal(entry, rule.Entry(rule.BackgroundDepth, bias));
        var document = WindowAndWall(Haze(), true, true, rule, (bias, 1), (0, 2));
        if (entry == rule.LastEntry)
        {
            Assert.NotNull(ScenePs1GpuRoutePlan.Create(document).Ordering);
            return;
        }

        var refusal = Assert.Throws<NotSupportedException>(() => ScenePs1GpuRoutePlan.Create(document));
        Assert.Contains("material 1 (haze) in sky node 1 (window) primitive 0", refusal.Message,
            StringComparison.Ordinal);
        Assert.Contains($"ordering entry {entry}", refusal.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     A blended textured surface draws its solid texels, then its STP texels through the rate's pipeline; an
    ///     untextured one blends once; inspection and wireframe draw once, unblended.
    /// </summary>
    [Fact]
    public void BlendedSurfacesDrawInTheRoutesSteps()
    {
        var quarter = Program(SceneTextureCoordinateInterpolation.PerspectiveCorrect, true, true,
            ScenePs1GpuBlendRate.AddQuarter);
        var textured = Material("textured", quarter, 0, SceneAlphaMode.Mask);
        Span<ScenePs1GpuDrawStep> steps = stackalloc ScenePs1GpuDrawStep[ScenePs1GpuDrawStep.MaximumSteps];
        var surface = ScenePs1GpuConstants.Textured | ScenePs1GpuConstants.Mask |
                      ScenePs1GpuConstants.PerspectiveTexels | ScenePs1GpuConstants.Dither |
                      ScenePs1GpuConstants.DisplayTarget;
        Assert.Equal(2, ScenePs1GpuDrawStep.Plan(textured, quarter, false, true, false, steps));
        Assert.Equal(new ScenePs1GpuDrawStep(ScenePs1GpuPipelines.Variant(false, true, true, false),
            surface | ScenePs1GpuConstants.SolidTexelsOnly), steps[0]);
        Assert.Equal(new ScenePs1GpuDrawStep(
                ScenePs1GpuPipelines.BlendVariant(ScenePs1GpuBlendRate.AddQuarter, true, true),
                surface | ScenePs1GpuConstants.MarkedTexelsOnly | ScenePs1GpuConstants.QuarterFront), steps[1]);
        Assert.Equal(ScenePs1GpuBlendRate.AddQuarter, ScenePs1GpuPipelines.RateOf(steps[1].Variant));

        var average = Program(SceneTextureCoordinateInterpolation.ScreenLinear, false, true,
            ScenePs1GpuBlendRate.Average);
        var untextured = Material("untextured", average, null);
        Assert.Equal(1, ScenePs1GpuDrawStep.Plan(untextured, average, false, false, false, steps));
        Assert.Equal(new ScenePs1GpuDrawStep(
            ScenePs1GpuPipelines.BlendVariant(ScenePs1GpuBlendRate.Average, false, true),
            ScenePs1GpuConstants.DisplayTarget | ScenePs1GpuConstants.HalfAlpha), steps[0]);

        Assert.Equal(1, ScenePs1GpuDrawStep.Plan(textured, quarter, true, false, false, steps));
        Assert.True(ScenePs1GpuPipelines.IsInspection(steps[0].Variant));
        Assert.Equal(surface, steps[0].SurfaceFlags);
        Assert.Equal(1, ScenePs1GpuDrawStep.Plan(textured, quarter, false, false, true, steps));
        Assert.Null(ScenePs1GpuPipelines.RateOf(steps[0].Variant));
    }

    /// <summary>A document of one textured triangle whose 2x1 image has the given alpha beside 253.</summary>
    private static ModelDocument Single(ScenePs1GpuProgram program, byte alpha)
    {
        var image = Png(2, 1, (x, _) => new ScenePaletteEntry(10, 20, 30, x == 0 ? (byte)253 : alpha));
        return Document([Material("surface", program, 0, SceneAlphaMode.Mask)], [image],
            [new SceneMesh("mesh", [Primitive(0, Triangle, [0, 1, 2])])],
            [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)]);
    }
}
