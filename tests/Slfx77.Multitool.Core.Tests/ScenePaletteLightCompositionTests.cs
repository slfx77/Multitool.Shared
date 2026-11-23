// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Composition;
using Slfx77.Multitool.Core.Models.Inspection.Dump;
using Xunit;
using static Slfx77.Multitool.Core.Tests.ScenePaletteLightFixtures;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>The program survives every copy of its source, composition and dumping.</summary>
public sealed class ScenePaletteLightCompositionTests
{
    /// <summary>WithLayers and MapBindings keep the program; the public constructor (the near miss) has none.</summary>
    [Fact]
    public void SourceCopiesKeepTheProgram()
    {
        var (_, _, digest) = Png(2, 2, static (_, _) => 0);
        var program = ConstantProgram(digest, ScenePaletteLightValue.FromLiteral(2));
        var material = ScenePaletteLightMaterials.Create("lit", new SceneTextureBinding(0, 0), program);
        var source = material.Source!;
        Assert.Same(program, source.MapBindings(static binding => binding with { ImageIndex = 3 },
            TestContext.Current.CancellationToken).PaletteLight);
        Assert.Same(program, source.WithLayers(source.Layers).PaletteLight);
        Assert.Null(new SceneMaterialSource(source.BaseColor, source.Unlit, source.LightingModel, source.Layers)
            .PaletteLight);
    }

    /// <summary>Two placements of one programmed model compose with the program on their shared material.</summary>
    [Fact]
    public void CompositionKeepsTheProgram()
    {
        var token = TestContext.Current.CancellationToken;
        var (png, _, digest) = Png(2, 2, static (_, _) => 0);
        var program = ConstantProgram(digest, ScenePaletteLightValue.FromLiteral(2));
        var model = Document(png, program);
        var composed = ModelSceneComposer.Compose("world",
        [
            new ModelScenePlacement("a", model, Matrix4x4.Identity),
            new ModelScenePlacement("b", model, Matrix4x4.CreateTranslation(5, 0, 0))
        ], SceneUnits.Unknown, cancellationToken: token).Document;
        var material = Assert.Single(composed.Materials);
        Assert.Equal(program.Digest, material.Source?.PaletteLight?.Digest);
    }

    /// <summary>A document without programs dumps no palette light member; one with a program dumps deterministically.</summary>
    [Fact]
    public void DumpsAreDeterministic()
    {
        var token = TestContext.Current.CancellationToken;
        var (png, _, digest) = Png(2, 2, static (_, _) => 0);
        var plain = new ModelDocument("fixture", "plain", [new SceneDefinition("main", [0])],
            [new SceneNode("quad", Matrix4x4.Identity, meshIndex: 0)], [new SceneMesh("quad", [Quad()])],
            [
                SceneMaterial.FromSource("plain",
                    new SceneMaterialSource(Vector4.One, true, SceneLightingModel.Lambert))
            ]);
        var programmed = Document(png, ConstantProgram(digest, ScenePaletteLightValue.FromLiteral(2)));
        Assert.DoesNotContain("paletteLight", Dump(plain, token), StringComparison.Ordinal);
        var first = Dump(programmed, token);
        Assert.Contains("\"paletteLight\"", first, StringComparison.Ordinal);
        Assert.Equal(first, Dump(programmed, token));
    }

    /// <summary>Writes a dump to text.</summary>
    private static string Dump(ModelDocument document, CancellationToken token)
    {
        using var output = new MemoryStream();
        ModelDocumentJsonWriter.Write(output, document, token);
        return System.Text.Encoding.UTF8.GetString(output.ToArray());
    }
}
