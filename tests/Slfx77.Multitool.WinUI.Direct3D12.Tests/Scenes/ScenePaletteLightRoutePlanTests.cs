// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;
using static Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes.ScenePaletteLightTestScenes;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes;

/// <summary>The route's portable plan: declarations, bindings, refusals, arena sharing and budget.</summary>
public sealed class ScenePaletteLightRoutePlanTests
{
    /// <summary>
    ///     Only the programmed primitive is declared; its Int32 Vertex stream binds at slot 1 and its Face stream is never
    ///     bound (Shared refuses Face bindings); the plain primitive stays on the stock path.
    /// </summary>
    [Fact]
    public void OnlyProgrammedPrimitivesAreDeclared()
    {
        var (png, image, digest) = Png(4, 4, static (x, _) => x);
        var light = new ScenePaletteLightInput("light", ScenePaletteLightInputDomain.Vertex,
            SceneAttributeComponentType.Int32);
        var k = new ScenePaletteLightInput("k", ScenePaletteLightInputDomain.Face, SceneAttributeComponentType.Int32);
        var program = new ScenePaletteLightProgram(Rule, EnvironmentId, digest,
            new ScenePaletteLightRow(ScenePaletteLightEvaluation.Vertex,
                [new ScenePaletteLightBaseTerm(ScenePaletteLightValue.FromInput(light))], shift: 8,
                offset: ScenePaletteLightValue.FromInput(k), minimum: 0, maximum: 0x3FF),
            new ScenePaletteLightOutput(ScenePaletteLightOutputKind.PaletteEntries, "gray"), "shift");
        var document = Document(
            [
                ScenePaletteLightMaterials.Create("lit", new SceneTextureBinding(0, 0), program),
                new SceneMaterial("plain", System.Numerics.Vector4.One)
            ], [png],
            [
                Quad(0,
                    [
                        Ints("k", SceneAttributeDomain.Face, 1, 0, 1),
                        Ints("light", SceneAttributeDomain.Vertex, 1, 0, 1, 2, 3)
                    ],
                    true),
                Quad(1)
            ]);
        var environment = FixtureEnvironment([ShiftTable("shift", 8)], [image]);
        var plan = ScenePaletteLightRoutePlan.Create(document, _ => environment);
        var route = Assert.Single(plan.Primitives);
        Assert.Equal((0, 0), (route.MeshIndex, route.PrimitiveIndex));
        var binding = Assert.Single(route.Attributes);
        Assert.Equal((1, 1), (binding.AttributeIndex, binding.InputSlot));
        Assert.Equal(1, ScenePaletteLightGpuData.Build(document, environment, plan.Materials,
            [(0, 0)], plan.Placements, TestContext.Current.CancellationToken).FaceTables.Count);
    }

    /// <summary>A document without programs plans nothing and needs no environment.</summary>
    [Fact]
    public void DocumentsWithoutProgramsPlanNothing()
    {
        var document = Document([new SceneMaterial("plain", System.Numerics.Vector4.One)], [], [Quad(0)]);
        var plan = ScenePaletteLightRoutePlan.Create(document, static _ => throw new InvalidOperationException());
        Assert.True(plan.IsEmpty);
        Assert.Null(plan.Environment);
    }

    /// <summary>An unresolved environment is refused naming the material and the id (near miss: present, accepted).</summary>
    [Fact]
    public void UnresolvedEnvironmentsAreRefused()
    {
        var (png, image, digest) = Png(2, 2, static (_, _) => 0);
        var document = Document(
            [
                ScenePaletteLightMaterials.Create("lit", new SceneTextureBinding(0, 0),
                    Constant(digest, ScenePaletteLightValue.Zero))
            ],
            [png], [Quad(0)]);
        var error = Assert.Throws<NotSupportedException>(() => ScenePaletteLightRoutePlan.Create(document, _ => null));
        Assert.Contains("material 0 (lit)", error.Message, StringComparison.Ordinal);
        Assert.Contains(EnvironmentId, error.Message, StringComparison.Ordinal);
        Assert.False(ScenePaletteLightRoutePlan.Create(document,
            _ => FixtureEnvironment([ShiftTable("shift", 1)], [image])).IsEmpty);
    }

    /// <summary>A Pixel row on a billboard node is refused; a Constant row there is accepted; a sky node refuses both.</summary>
    [Fact]
    public void BillboardsTakeConstantOrInstanceRows()
    {
        var (png, image, digest) = Png(2, 2, static (_, _) => 0);
        var environment = FixtureEnvironment([ShiftTable("shift", 64)], [image], [new ScenePaletteLightSet("none", [])],
            [new ScenePaletteLightPlacement(0, 0)]);
        var billboard = new SceneNodePresentation(billboard: SceneBillboardMode.CameraPlane);
        var term = ScenePaletteLightTerm.OctagonalRampRow("none", ScenePaletteLightValue.FromLiteral(13),
            ScenePaletteLightValue.FromLiteral(14), ScenePaletteLightValue.FromLiteral(13));
        var pixel = new ScenePaletteLightProgram(Rule, EnvironmentId, digest,
            new ScenePaletteLightRow(ScenePaletteLightEvaluation.Pixel,
                [new ScenePaletteLightBaseTerm(ScenePaletteLightValue.Zero)], [term]),
            new ScenePaletteLightOutput(ScenePaletteLightOutputKind.PaletteEntries, "gray"), "shift");
        var constant = Constant(digest, ScenePaletteLightValue.FromLiteral(2));

        // <summary>Builds the captured one-image quad with the requested palette program and billboard or sky presentation.</summary>
        // <param name="program">The exact row-evaluation program whose admission is tested.</param>
        // <param name="presentation">The node presentation constraints supplied to the route planner.</param>
        // <returns>The minimal document for comparing accepted and refused presentation/program combinations.</returns>
        ModelDocument On(ScenePaletteLightProgram program, SceneNodePresentation presentation)
        {
            return Document([ScenePaletteLightMaterials.Create("lit", new SceneTextureBinding(0, 0), program)], [png],
                [Quad(0)], presentation);
        }

        Assert.Throws<NotSupportedException>(() =>
            ScenePaletteLightRoutePlan.Create(On(pixel, billboard), _ => environment));
        Assert.Single(ScenePaletteLightRoutePlan.Create(On(constant, billboard), _ => environment).Primitives);
        Assert.Throws<NotSupportedException>(() =>
            ScenePaletteLightRoutePlan.Create(On(constant, new SceneNodePresentation(isSky: true)), _ => environment));
    }

    /// <summary>The arena limit is 64 MiB exactly: one byte more is refused before any allocation.</summary>
    [Fact]
    public void ArenaBudgetIsExact()
    {
        ScenePaletteLightGpuData.CheckBudget(ScenePaletteLightGpuData.MaximumBytes);
        Assert.Throws<NotSupportedException>(() =>
            ScenePaletteLightGpuData.CheckBudget(ScenePaletteLightGpuData.MaximumBytes + 1));
    }

    /// <summary>Two materials over equal PNG bytes share one arena image (near miss: distinct bytes store two).</summary>
    [Fact]
    public void EqualImagesShareOneArenaImage()
    {
        var (png, image, digest) = Png(64, 64, static (x, y) => (x + y) & 0xFF);
        var (otherPng, otherImage, otherDigest) = Png(64, 64, static (x, y) => (x * y) & 0xFF);

        // <summary>Builds two programmed material occurrences and measures the packed arena produced by their actual route plan.</summary>
        // <param name="secondDigest">The second material's image identity, equal or distinct in the two controls.</param>
        // <param name="secondPng">The encoded bytes of the second document image.</param>
        // <returns>The packed arena byte length used to measure whether equal image content is shared.</returns>
        long Arena(string secondDigest, byte[] secondPng)
        {
            var document = Document(
            [
                ScenePaletteLightMaterials.Create("a", new SceneTextureBinding(0, 0),
                    Constant(digest, ScenePaletteLightValue.Zero)),
                ScenePaletteLightMaterials.Create("b", new SceneTextureBinding(1, 0),
                    Constant(secondDigest, ScenePaletteLightValue.FromLiteral(1)))
            ], [png, secondPng], [Quad(0), Quad(1)]);
            var environment = FixtureEnvironment([ShiftTable("shift", 2)], [image, otherImage]);
            var plan = ScenePaletteLightRoutePlan.Create(document, _ => environment);
            return ScenePaletteLightGpuData.Build(document, environment, plan.Materials,
                plan.Primitives.Select(static route => (route.MeshIndex, route.PrimitiveIndex)).ToArray(),
                plan.Placements, TestContext.Current.CancellationToken).Bytes.Length;
        }

        Assert.Equal(64 * 64, Arena(otherDigest, otherPng) - Arena(digest, png));
    }

    /// <summary>The input layout signature reads each Int32 stream's selected components and the position stream.</summary>
    [Fact]
    public void InputLayoutsFollowTheSelectedComponents()
    {
        var (_, _, digest) = Png(2, 2, static (_, _) => 0);
        var cell = new ScenePaletteLightInput("cell", ScenePaletteLightInputDomain.Vertex,
            SceneAttributeComponentType.Int32, 1, 2);
        var term = ScenePaletteLightTerm.ChebyshevGridBonus(ScenePaletteLightValue.FromLiteral(256), [1], cell);
        var program = new ScenePaletteLightProgram(Rule, EnvironmentId, digest,
            new ScenePaletteLightRow(ScenePaletteLightEvaluation.Vertex,
                [new ScenePaletteLightBaseTerm(ScenePaletteLightValue.Zero)], [term], minimum: 0, maximum: 1),
            new ScenePaletteLightOutput(ScenePaletteLightOutputKind.PaletteEntries, "gray"), "shift");
        var layout = ScenePaletteLightInputLayout.Create(program);
        Assert.Equal(3, layout.Signature);
        var elements = ScenePaletteLightPipelines.InputElements(layout.Signature);
        Assert.Equal(3, elements.Length);
        Assert.Equal(Vortice.DXGI.Format.R32G32B32_SInt, elements[2].Format);
        Assert.Equal(16, Enumerable.Range(0, 16).Select(static variant => ScenePaletteLightPipelines.Slot(0,
            (variant & 8) != 0, (variant & 4) != 0, (variant & 2) != 0, (variant & 1) != 0)).Distinct().Count());
    }
}
