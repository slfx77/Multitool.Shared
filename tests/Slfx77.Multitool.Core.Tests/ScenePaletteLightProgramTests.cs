// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;
using static Slfx77.Multitool.Core.Tests.ScenePaletteLightFixtures;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Pins the program's identity and the validation rules V2 to V9, each with its near miss.</summary>
public sealed class ScenePaletteLightProgramTests
{
    /// <summary>Only opting in to the lens door changes the package 1 program's canonical identity.</summary>
    [Fact]
    public void LensDoorChangesTheExistingProgramDigestOnlyWhenEnabled()
    {
        var (_, _, imageDigest) = Png(2, 2, static (x, y) => x + y);
        var original = ConstantProgram(imageDigest, ScenePaletteLightValue.FromLiteral(3));
        ScenePaletteLightProgram Copy(bool door) => new(original.Rule, original.Environment, original.BaseImageDigest,
            original.Row, original.Output, original.RowTable, original.Post, original.TransparentIndex, lensDoor: door);

        Assert.False(original.LensDoor);
        Assert.Equal(original.Digest, Copy(false).Digest);
        var enabled = Copy(true);
        Assert.True(enabled.LensDoor);
        Assert.NotEqual(original.Digest, enabled.Digest);
    }

    /// <summary>Two separately built equal programs share a digest; one changed literal does not (no reference equality).</summary>
    [Fact]
    public void DigestIsCanonical()
    {
        var (_, _, digest) = Png(2, 2, static (x, y) => x + y);
        var first = ConstantProgram(digest, ScenePaletteLightValue.FromLiteral(3));
        var second = ConstantProgram(digest, ScenePaletteLightValue.FromLiteral(3));
        var other = ConstantProgram(digest, ScenePaletteLightValue.FromLiteral(4));
        Assert.NotSame(first, second);
        Assert.Equal(first.Digest, second.Digest);
        Assert.NotEqual(first.Digest, other.Digest);
    }

    /// <summary>A row exactly below the table's rows is accepted in every state; the row at the count is refused.</summary>
    [Fact]
    public void ReachIsCheckedInEveryState()
    {
        var (png, image, digest) = Png(2, 2, static (_, _) => 1);
        var states = new[]
        {
            new ScenePaletteLightState("day"),
            new ScenePaletteLightState("night", new Dictionary<string, long> { ["row"] = 16 })
        };
        var environment = FixtureEnvironment([ShiftTable("shift", 16)], images: [image],
            scalars: new Dictionary<string, long> { ["row"] = 15 }, states: states);
        var document = Document(png, ConstantProgram(digest, ScenePaletteLightValue.FromScalar("row")));
        var problems = ScenePaletteLightValidation.CheckDocument(document, _ => environment);
        Assert.Single(problems, problem => problem.Contains("state night", StringComparison.Ordinal));
        var fits = FixtureEnvironment([ShiftTable("shift", 16)], images: [image],
            scalars: new Dictionary<string, long> { ["row"] = 15 });
        Assert.Empty(ScenePaletteLightValidation.CheckDocument(document, _ => fits));
    }

    /// <summary>A ColorCodes x555 table decoded as palette entries is refused; through X555Replicated it is accepted.</summary>
    [Fact]
    public void TableChainsFollowTheirCodeDomain()
    {
        var (png, image, digest) = Png(2, 2, static (_, _) => 0);
        var environment = FixtureEnvironment([Table("htbl", ScenePaletteLightTableLayout.ColorCodes, new byte[512])],
            images: [image]);

        // <summary>Builds a constant zero-row palette-light program against the captured image digest and htbl table.</summary>
        // <param name="output">The output-domain decoding declaration under validation.</param>
        // <returns>The program used to compare palette-entry and X555 output rules.</returns>
        ScenePaletteLightProgram Program(ScenePaletteLightOutput output)
        {
            return new ScenePaletteLightProgram(Rule, EnvironmentId, digest,
                new ScenePaletteLightRow(ScenePaletteLightEvaluation.Constant,
                    [new ScenePaletteLightBaseTerm(ScenePaletteLightValue.Zero)]), output, "htbl");
        }

        var wrong = Document(png,
            Program(new ScenePaletteLightOutput(ScenePaletteLightOutputKind.PaletteEntries, "gray")));
        var right = Document(png, Program(new ScenePaletteLightOutput(ScenePaletteLightOutputKind.X555Replicated)));
        Assert.Contains(ScenePaletteLightValidation.CheckDocument(wrong, _ => environment),
            problem => problem.Contains("does not decode its code domain", StringComparison.Ordinal));
        Assert.Empty(ScenePaletteLightValidation.CheckDocument(right, _ => environment));
    }

    /// <summary>A Face input naming a Vertex-domain stream is refused; the same name on a Face stream is accepted.</summary>
    [Fact]
    public void FaceInputsNeedFaceStreams()
    {
        var (png, image, digest) = Png(2, 2, static (_, _) => 0);
        var environment = FixtureEnvironment([ShiftTable("shift", 8)], images: [image]);
        var input = new ScenePaletteLightInput("row", ScenePaletteLightInputDomain.Face,
            SceneAttributeComponentType.Int32);
        var program = ConstantProgram(digest, ScenePaletteLightValue.FromInput(input));
        var vertex = Document(png, program, [Ints("row", SceneAttributeDomain.Vertex, 1, 0, 1, 2, 3)]);
        var face = Document(png, program, [Ints("row", SceneAttributeDomain.Face, 1, 2, 5)], faces: true);
        Assert.NotEmpty(ScenePaletteLightValidation.CheckDocument(vertex, _ => environment));
        Assert.Empty(ScenePaletteLightValidation.CheckDocument(face, _ => environment));
    }

    /// <summary>Under Vertex evaluation a Face input before the clamp is refused; in the offset it is admitted.</summary>
    [Fact]
    public void VertexEvaluationAdmitsFaceInputsOnlyAfterTheClamp()
    {
        var (png, image, digest) = Png(2, 2, static (_, _) => 0);
        var environment = FixtureEnvironment([ShiftTable("shift", 8)], images: [image]);
        var face = new ScenePaletteLightInput("k", ScenePaletteLightInputDomain.Face,
            SceneAttributeComponentType.Int32);

        // <summary>Builds a vertex-evaluated program placing the captured face input either before the row clamp or in its post-clamp offset.</summary>
        // <param name="before">Whether to place the face input in the base term instead of the offset.</param>
        // <returns>The program for face-domain placement validation.</returns>
        ScenePaletteLightProgram Program(bool before)
        {
            var row = new ScenePaletteLightRow(ScenePaletteLightEvaluation.Vertex,
                [
                    new ScenePaletteLightBaseTerm(before
                        ? ScenePaletteLightValue.FromInput(face)
                        : ScenePaletteLightValue.Zero)
                ],
                offset: before ? null : ScenePaletteLightValue.FromInput(face), minimum: 0, maximum: 3);
            return new ScenePaletteLightProgram(Rule, EnvironmentId, digest, row,
                new ScenePaletteLightOutput(ScenePaletteLightOutputKind.PaletteEntries, "gray"), "shift");
        }

        var stream = Ints("k", SceneAttributeDomain.Face, 1, 1, 2);
        Assert.Contains(ScenePaletteLightValidation.CheckDocument(Document(png, Program(true), [stream], true),
            _ => environment), problem => problem.Contains("only after the clamp", StringComparison.Ordinal));
        Assert.Empty(ScenePaletteLightValidation.CheckDocument(Document(png, Program(false), [stream], true),
            _ => environment));
    }

    /// <summary>A non-uniform engine mapping is refused; a uniform 1/256 scale with a half turn is accepted.</summary>
    [Fact]
    public void EngineMappingIsASimilarity()
    {
        Assert.Throws<ArgumentException>(() => FixtureEnvironment(engineFromWorld: Matrix4x4.CreateScale(1, 2, 1)));
        var bs6 = Matrix4x4.CreateScale(1 / 256f, -1 / 256f, -1 / 256f);
        Assert.Equal(1 / 256.0, FixtureEnvironment(engineFromWorld: bs6).EngineScale, 9);
    }

    /// <summary>A table one byte short of a whole row is refused.</summary>
    [Fact]
    public void TablesTileTheirLayout()
    {
        Assert.Throws<ArgumentException>(() =>
            Table("short", ScenePaletteLightTableLayout.IndexRemap, new byte[16 * 256 - 1]));
        Assert.Equal(16, Table("whole", ScenePaletteLightTableLayout.IndexRemap, new byte[16 * 256]).Rows);
    }

    /// <summary>An unresolved environment is refused naming the material and the id; present, it is accepted.</summary>
    [Fact]
    public void EnvironmentIdsResolve()
    {
        var (png, image, digest) = Png(2, 2, static (_, _) => 0);
        var document = Document(png, ConstantProgram(digest, ScenePaletteLightValue.Zero));
        var problem = Assert.Single(ScenePaletteLightValidation.CheckBindings(document, _ => null));
        Assert.Contains("material 0 (lit)", problem, StringComparison.Ordinal);
        Assert.Contains(EnvironmentId, problem, StringComparison.Ordinal);
        Assert.Empty(ScenePaletteLightValidation.CheckBindings(document,
            _ => FixtureEnvironment([ShiftTable("shift", 1)], images: [image])));
    }

    /// <summary>A base image whose bytes do not hash to the program's digest is refused.</summary>
    [Fact]
    public void BaseImageDigestMustMatch()
    {
        var (png, image, digest) = Png(2, 2, static (_, _) => 0);
        var (otherPng, _, _) = Png(2, 2, static (_, _) => 1);
        var environment = FixtureEnvironment([ShiftTable("shift", 1)], images: [image]);
        var program = ConstantProgram(digest, ScenePaletteLightValue.Zero);
        Assert.Empty(ScenePaletteLightValidation.CheckDocument(Document(png, program), _ => environment));
        Assert.Contains(ScenePaletteLightValidation.CheckDocument(Document(otherPng, program), _ => environment),
            problem => problem.Contains("digest", StringComparison.Ordinal));
    }

    /// <summary>
    ///     V2 refuses a base binding the route would sample differently from the fallback: texture coordinate set 1, a
    ///     texture transform, and a source that is not the factory's one identity layer (an added layer). The factory
    ///     material over UV set 0 with no transform is the control, accepted.
    /// </summary>
    [Fact]
    public void BaseBindingMustBeTheFactorys()
    {
        var (png, image, digest) = Png(2, 2, static (_, _) => 0);
        var environment = FixtureEnvironment([ShiftTable("shift", 1)], images: [image]);
        var program = ConstantProgram(digest, ScenePaletteLightValue.Zero);
        var factory = ScenePaletteLightMaterials.Create("lit", new SceneTextureBinding(0, 0), program);
        Assert.Empty(ScenePaletteLightValidation.CheckDocument(Document(png, factory), _ => environment));
        var secondSet = ScenePaletteLightMaterials.Create("lit",
            new SceneTextureBinding(0, 0) { TextureCoordinateSet = 1 }, program);
        var transformed = ScenePaletteLightMaterials.Create("lit",
            new SceneTextureBinding(0, 0) { Transform = new SceneTextureTransform(Vector2.Zero, new Vector2(2, 2)) },
            program);
        foreach (var material in new[] { secondSet, transformed })
        {
            Assert.Contains(ScenePaletteLightValidation.CheckDocument(Document(png, material), _ => environment),
                problem => problem.Contains("texture coordinate set 0", StringComparison.Ordinal));
        }

        var source = factory.Source!;
        var layer = source.Layers[0];
        var glow = new SceneTextureLayer(SceneTextureLayerRole.Glow, layer.Binding, layer.Swizzle, layer.ColorOp,
            layer.AlphaOp, layer.ResultScale, layer.Constant);
        var layered = SceneMaterial.FromSource("lit", source.WithLayers([layer, glow]), factory.RenderState);
        Assert.Contains(ScenePaletteLightValidation.CheckDocument(Document(png, layered), _ => environment),
            problem => problem.Contains("factory's", StringComparison.Ordinal));
    }

    /// <summary>The material the factory builds keys exactly the transparent index (Mask) or none (Opaque).</summary>
    [Fact]
    public void MaterialsDeclareExactAlpha()
    {
        var (_, _, digest) = Png(2, 2, static (_, _) => 0);
        var opaque = ScenePaletteLightMaterials.Create("a", new SceneTextureBinding(0, 0),
            ConstantProgram(digest, ScenePaletteLightValue.Zero));
        var keyed = ScenePaletteLightMaterials.Create("b", new SceneTextureBinding(0, 0),
            ConstantProgram(digest, ScenePaletteLightValue.Zero, transparent: 0));
        Assert.Equal(SceneAlphaMode.Opaque, opaque.AlphaMode);
        Assert.Equal(SceneAlphaMode.Mask, keyed.AlphaMode);
        Assert.True(opaque.Unlit);
        Assert.NotNull(keyed.Source?.PaletteLight);
        foreach (var material in new[] { opaque, keyed })
        {
            Assert.Equal(SceneCullMode.Back, material.RenderState!.Cull);
            Assert.Equal(SceneFaceWinding.CounterClockwise, material.RenderState.FrontFace);
            Assert.False(material.DoubleSided);
        }

        var twoSided = ScenePaletteLightMaterials.Create("two-sided", new SceneTextureBinding(0, 0),
            ConstantProgram(digest, ScenePaletteLightValue.Zero), doubleSided: true);
        Assert.Equal(SceneCullMode.None, twoSided.RenderState!.Cull);
        Assert.Null(twoSided.RenderState.FrontFace);
        Assert.True(twoSided.DoubleSided);
    }
}
