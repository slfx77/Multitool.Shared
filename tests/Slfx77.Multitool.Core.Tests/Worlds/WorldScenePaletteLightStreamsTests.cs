// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Worlds;
using Xunit;
using static Slfx77.Multitool.Core.Tests.ScenePaletteLightFixtures;

namespace Slfx77.Multitool.Core.Tests.Worlds;

/// <summary>After the world source lowering, exactly the streams a program selects come back.</summary>
public sealed class WorldScenePaletteLightStreamsTests
{
    /// <summary>
    ///     The selected Vertex and Face streams and the face list return; another stream on the same primitive stays
    ///     dropped; an unprogrammed primitive is the lowering's output unchanged.
    /// </summary>
    [Fact]
    public void ExactlyTheSelectedStreamsReturn()
    {
        var token = TestContext.Current.CancellationToken;
        var (png, _, digest) = Png(2, 2, static (_, _) => 0);
        var cell = new ScenePaletteLightInput("light", ScenePaletteLightInputDomain.Vertex,
            SceneAttributeComponentType.Int32);
        var k = new ScenePaletteLightInput("k", ScenePaletteLightInputDomain.Face, SceneAttributeComponentType.Int32);
        var program = new ScenePaletteLightProgram(Rule, EnvironmentId, digest,
            new ScenePaletteLightRow(ScenePaletteLightEvaluation.Vertex,
                [new ScenePaletteLightBaseTerm(ScenePaletteLightValue.FromInput(cell))], shift: 8,
                offset: ScenePaletteLightValue.FromInput(k), minimum: 0, maximum: 0x3F00),
            new ScenePaletteLightOutput(ScenePaletteLightOutputKind.PaletteEntries, "gray"), "shift");
        var programmed = Quad([
            Ints("light", SceneAttributeDomain.Vertex, 1, 1, 2, 3, 4), Ints("k", SceneAttributeDomain.Face, 1, 1, 2),
            Ints("unused", SceneAttributeDomain.Vertex, 1, 9, 9, 9, 9)
        ], true);
        var plain = new ScenePrimitive("plain", programmed.Vertices, programmed.Indices, 1)
        {
            Attributes = [Ints("other", SceneAttributeDomain.Vertex, 1, 5, 6, 7, 8)]
        };
        var document = new ModelDocument("fixture", "world model", [new SceneDefinition("main", [0])],
            [new SceneNode("quad", Matrix4x4.Identity, meshIndex: 0)], [new SceneMesh("quad", [programmed, plain])],
            [
                ScenePaletteLightMaterials.Create("lit", new SceneTextureBinding(0, 0), program),
                new SceneMaterial("plain", Vector4.One)
            ], [new SceneImage("base", png)], [new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat)]);
        var lowering = WorldSceneSourceLowering.Lower(document, "model", token);
        Assert.All(lowering.Document.Meshes[0].Primitives, primitive => Assert.Empty(primitive.Attributes));

        var restored = WorldScenePaletteLightStreams.Restore(lowering, token);
        var primitive = restored.Meshes[0].Primitives[0];
        Assert.Equal(new[] { "light", "k" }, primitive.Attributes.Select(static stream => stream.Name));
        Assert.Same(programmed.Faces, primitive.Faces);
        Assert.Same(lowering.Document.Meshes[0].Primitives[1], restored.Meshes[0].Primitives[1]);
        Assert.Same(programmed.Attributes[0], primitive.Attributes[0]);
    }

    /// <summary>A document without programs is the lowering's document itself.</summary>
    [Fact]
    public void DocumentsWithoutProgramsAreUnchanged()
    {
        var token = TestContext.Current.CancellationToken;
        var document = new ModelDocument("fixture", "plain", [new SceneDefinition("main", [0])],
            [new SceneNode("quad", Matrix4x4.Identity, meshIndex: 0)],
            [new SceneMesh("quad", [Quad([Ints("a", SceneAttributeDomain.Vertex, 1, 1, 2, 3, 4)])])],
            [new SceneMaterial("plain", Vector4.One)]);
        var lowering = WorldSceneSourceLowering.Lower(document, null, token);
        Assert.True(lowering.IsLowered);
        Assert.Same(lowering.Document, WorldScenePaletteLightStreams.Restore(lowering, token));
    }

    /// <summary>A selected stream the source lacks is a named error.</summary>
    [Fact]
    public void AMissingStreamIsRefused()
    {
        var token = TestContext.Current.CancellationToken;
        var (png, _, digest) = Png(2, 2, static (_, _) => 0);
        var input = new ScenePaletteLightInput("row", ScenePaletteLightInputDomain.Face,
            SceneAttributeComponentType.Int32);
        var document = Document(png, ConstantProgram(digest, ScenePaletteLightValue.FromInput(input)),
            [Ints("other", SceneAttributeDomain.Face, 1, 1, 2)], true);
        var lowering = WorldSceneSourceLowering.Lower(document, "model", token);
        var error = Assert.Throws<InvalidDataException>(() => WorldScenePaletteLightStreams.Restore(lowering, token));
        Assert.Contains("row", error.Message, StringComparison.Ordinal);
    }
}
