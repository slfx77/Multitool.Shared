// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;
using static Slfx77.Multitool.Core.Tests.ScenePaletteLightFixtures;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>The bake's exact, proved-bound and unsupported triangles, and its observed-error wording.</summary>
public sealed class ScenePaletteLightBakeTests
{
    /// <summary>Constant per-face rows split the primitive per row, every triangle exact.</summary>
    [Fact]
    public void ConstantRowsSplitPerRow()
    {
        var (png, image, digest) = Png(2, 2, static (_, _) => 0);
        var input = new ScenePaletteLightInput("row", ScenePaletteLightInputDomain.Face,
            SceneAttributeComponentType.Int32);
        var document = Document(png, ConstantProgram(digest, ScenePaletteLightValue.FromInput(input)),
            [Ints("row", SceneAttributeDomain.Face, 1, 2, 5)], faces: true);
        var environment = FixtureEnvironment([ShiftTable("shift", 8)], images: [image]);
        var result = Bake(document, environment);
        Assert.Equal(2, result.ExactTriangles);
        Assert.True(result.IsQualified);
        var primitives = result.Document.Meshes[0].Primitives;
        Assert.Equal(2, primitives.Count);
        Assert.Equal(3, result.Document.Materials.Count);
        var variant = ScenePaletteIndexImage.Decode(result.Document.Images[^1].LegacyContent);
        Assert.Equal(image.Indices.ToArray(), variant.Indices.ToArray());
    }

    /// <summary>
    ///     A varying Perspective vertex row splits along its iso-lines into exact pieces. The quad's light is 512 x, so at
    ///     shift 8 the cuts lie at L = 256 (x 0.5) and L = 512 (x 1): ten pieces (three of them of zero area on the x 1
    ///     edge), each drawn at the row the evaluator gives at its centroid, tiling the quad's area exactly, and the two
    ///     source triangles count exact once each (near miss: a split step that ignores the shift cuts at every integer
    ///     light and emits far more pieces, past the split budget).
    /// </summary>
    [Fact]
    public void PerspectiveVertexRowsSplitOnIsoLines()
    {
        var document = VertexDocument(ScenePaletteLightInterpolation.Perspective, out var environment);
        var result = Bake(document, environment);
        Assert.Equal(0, result.ApproximatedTriangles);
        Assert.Equal(2, result.ExactTriangles);
        Assert.True(result.IsQualified);
        var program = document.Materials[0].Source!.PaletteLight!;
        var evaluator = new ScenePaletteLightEvaluator(environment);
        var pieces = 0;
        var area = 0.0;
        foreach (var primitive in result.Document.Meshes[0].Primitives)
        {
            var materialIndex = Assert.IsType<int>(primitive.MaterialIndex);
            var label = result.Document.Materials[materialIndex].Name;
            var drawn = long.Parse(label[(label.LastIndexOf(' ') + 1)..], CultureInfo.InvariantCulture);
            for (var corner = 0; corner < primitive.Indices.Count; corner += 3)
            {
                var a = primitive.Vertices[primitive.Indices[corner]].Position;
                var b = primitive.Vertices[primitive.Indices[corner + 1]].Position;
                var c = primitive.Vertices[primitive.Indices[corner + 2]].Position;
                var centroidLight = 512.0 * ((a.X + b.X + c.X) / 3);
                Assert.Equal(evaluator.RowOfInterpolated(program.Row, centroidLight, Point(Vector3.Zero), 0), drawn);
                area += Vector3.Cross(b - a, c - a).Length() / 2;
                pieces++;
            }
        }

        Assert.Equal(10, pieces);
        Assert.Equal(1.0, area, 5);
    }

    /// <summary>
    ///     A varying ScreenLinear vertex row takes its centroid row with a proved bound equal to the evaluator's largest
    ///     difference over the vertex row range (rows 0 to 2 against chosen rows 1 and 0: 2 of 255).
    /// </summary>
    [Fact]
    public void ScreenLinearRowsCarryAProvedBound()
    {
        var document = VertexDocument(ScenePaletteLightInterpolation.ScreenLinear, out var environment);
        var result = Bake(document, environment);
        Assert.Equal(2, result.ApproximatedTriangles);
        Assert.Equal(2, result.LargestProvedColorDifference);
        var evaluator = new ScenePaletteLightEvaluator(environment);
        var program = document.Materials[0].Source!.PaletteLight!;
        var chosen = evaluator.Decode(program, evaluator.Code(program, 0, 0, 0), 0);
        var far = evaluator.Decode(program, evaluator.Code(program, 0, 2, 0), 0);
        Assert.Equal(far.R - chosen.R, result.LargestProvedColorDifference);
        Assert.Contains(result.Document.Diagnostics, row => row.Code == "scene.palette-light.bake.approximated");
    }

    /// <summary>Pixel rows have no proved bound: unsupported, not qualified, their figures called observed.</summary>
    [Fact]
    public void PixelRowsAreUnsupportedWithObservedErrors()
    {
        var (png, image, digest) = Png(2, 2, static (_, _) => 0);
        var term = ScenePaletteLightTerm.OctagonalRampRow("lights", ScenePaletteLightValue.FromLiteral(13),
            ScenePaletteLightValue.FromLiteral(14), ScenePaletteLightValue.FromLiteral(13));
        var program = new ScenePaletteLightProgram(Rule, EnvironmentId, digest,
            new ScenePaletteLightRow(ScenePaletteLightEvaluation.Pixel,
                [new ScenePaletteLightBaseTerm(ScenePaletteLightValue.Zero)], [term]),
            new ScenePaletteLightOutput(ScenePaletteLightOutputKind.PaletteEntries, "gray"), "shift");
        var environment = FixtureEnvironment([ShiftTable("shift", 16)],
            [new ScenePaletteLightSet("lights", [new ScenePaletteLight(new Vector3(0.5f, 0.5f, 0), 4)])], [image]);
        var result = Bake(Document(png, program), environment);
        Assert.Equal(2, result.UnsupportedTriangles);
        Assert.False(result.IsQualified);
        var row = Assert.Single(result.Document.Diagnostics, row => row.Code == "scene.palette-light.bake.unsupported");
        Assert.Contains("observed, not a bound", row.Message.SourceValue, StringComparison.Ordinal);
    }

    /// <summary>Bakes in the default state with no camera.</summary>
    private static ScenePaletteLightBakeResult Bake(ModelDocument document, ScenePaletteLightEnvironment environment)
    {
        return ScenePaletteLightBake.Bake(document, _ => environment, "default", ScenePaletteLightBakeMoment.Static,
            cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>A quad whose vertex light is 0, 512, 512 and 0 (rows 0, 2, 2, 0 at shift 8).</summary>
    private static ModelDocument VertexDocument(ScenePaletteLightInterpolation interpolation,
        out ScenePaletteLightEnvironment environment)
    {
        var (png, image, digest) = Png(2, 2, static (_, _) => 0);
        var input = new ScenePaletteLightInput("light", ScenePaletteLightInputDomain.Vertex,
            SceneAttributeComponentType.Int32);
        var program = new ScenePaletteLightProgram(Rule, EnvironmentId, digest,
            new ScenePaletteLightRow(ScenePaletteLightEvaluation.Vertex,
                [new ScenePaletteLightBaseTerm(ScenePaletteLightValue.FromInput(input))], shift: 8,
                interpolation: interpolation, minimum: 0, maximum: 0x3FF),
            new ScenePaletteLightOutput(ScenePaletteLightOutputKind.PaletteEntries, "gray"), "shift");
        environment = FixtureEnvironment([ShiftTable("shift", 4)], images: [image]);
        return Document(png, program, [Ints("light", SceneAttributeDomain.Vertex, 1, 0, 512, 512, 0)]);
    }
}
