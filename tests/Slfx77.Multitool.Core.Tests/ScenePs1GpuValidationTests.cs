// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>A PS1 GPU program is a complete, unmixed declaration; documents without one validate as before.</summary>
public sealed class ScenePs1GpuValidationTests
{
    private static readonly SceneMaterialRule Rule = new("ps1-gpu.fixture", SceneValueProvenance.Assumed, "synthetic fixture");

    [Fact]
    public void AnUnknownRateOrInterpolationIsRefused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ScenePs1GpuProgram(Rule,
            SceneTextureCoordinateInterpolation.ScreenLinear, true, true, (ScenePs1GpuBlendRate)4));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ScenePs1GpuProgram(Rule,
            (SceneTextureCoordinateInterpolation)7, true, true));
        Assert.Throws<ArgumentNullException>(() => new ScenePs1GpuProgram(null!,
            SceneTextureCoordinateInterpolation.ScreenLinear, true, true));
    }

    /// <summary>
    ///     Texels class by their alpha code; a portable 255 reads as solid only on a surface that does not blend, where
    ///     a semi-transparent surface needs the runtime decode.
    /// </summary>
    [Fact]
    public void TexelsAreClassedByTheirAlphaCodeAndSurface()
    {
        var opaque = Program(true);
        Assert.Equal(ScenePs1GpuTexelClass.Transparent, opaque.ClassifyTexel(0));
        Assert.Equal(ScenePs1GpuTexelClass.Solid, opaque.ClassifyTexel(253));
        Assert.Equal(ScenePs1GpuTexelClass.Solid, opaque.ClassifyTexel(255));
        Assert.Equal(ScenePs1GpuTexelClass.SemiTransparent, opaque.ClassifyTexel(254));
        Assert.Null(opaque.ClassifyTexel(128));

        var blended = Program(true, ScenePs1GpuBlendRate.Add);
        Assert.Equal(ScenePs1GpuTexelClass.Transparent, blended.ClassifyTexel(0));
        Assert.Equal(ScenePs1GpuTexelClass.Solid, blended.ClassifyTexel(253));
        Assert.Equal(ScenePs1GpuTexelClass.SemiTransparent, blended.ClassifyTexel(254));
        Assert.Null(blended.ClassifyTexel(255));
        Assert.Null(blended.ClassifyTexel(128));
    }

    /// <summary>A complete document passes the program check and the source-retaining structural validation.</summary>
    [Fact]
    public void ACompleteDocumentPassesBothChecks()
    {
        var document = Document(Program(true), Program(true, ScenePs1GpuBlendRate.AddQuarter));

        Assert.Empty(ScenePs1GpuValidation.Check(document));
        SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken);
    }

    /// <summary>A document without programs or streams has nothing to check and the legacy validation is unchanged.</summary>
    [Fact]
    public void ADocumentWithoutProgramsHasNothingToCheck()
    {
        var document = Document(null, null, streams: false);

        Assert.Empty(ScenePs1GpuValidation.Check(document));
        SceneValidation.Validate(document, TestContext.Current.CancellationToken);
    }

    [Fact]
    public void MixedProgramsAreRefused()
    {
        Assert.Contains(ScenePs1GpuValidation.Check(Document(Program(true), null)),
            static problem => problem.Contains("has no PS1 GPU program", StringComparison.Ordinal));
        Assert.Contains(ScenePs1GpuValidation.Check(Document(Program(true), Program(false))),
            static problem => problem.Contains("mixes display-encoded and linear", StringComparison.Ordinal));
        Assert.Throws<InvalidDataException>(() => ScenePs1GpuValidation.Validate(Document(Program(true), null)));
    }

    /// <summary>
    ///     A blending program must keep frame-buffer values: averaging white over black on linear values shows about
    ///     188/255 where the console shows 123/255.
    /// </summary>
    [Fact]
    public void ABlendOnLinearValuesIsRefused()
    {
        var problems = ScenePs1GpuValidation.Check(Document(Program(false), Program(false, ScenePs1GpuBlendRate.Average)));

        Assert.Contains(problems, static problem => problem.Contains("blends by a PS1 rate on linear values",
            StringComparison.Ordinal));
        Assert.Single(problems);
    }

    /// <summary>The texel address is coordinate set 0 with no transform, as the console has no stage for either.</summary>
    [Fact]
    public void AnotherTexelAddressIsRefused()
    {
        var binding = new SceneTextureBinding(0, 0);
        foreach (var addressed in new[]
                 {
                     binding with { TextureCoordinateSet = 1 },
                     binding with { Transform = new SceneTextureTransform(new Vector2(0.5f, 0), Vector2.One) }
                 })
        {
            Assert.Contains(ScenePs1GpuValidation.Check(Document(Program(true), Program(true), texture: addressed)),
                static problem => problem.Contains("other than coordinate set 0 untransformed", StringComparison.Ordinal));
        }
    }

    [Fact]
    public void APrimitiveWithoutItsStreamsIsRefused()
    {
        var document = Document(Program(true), Program(true), streams: false);

        Assert.Contains(ScenePs1GpuValidation.Check(document),
            static problem => problem.Contains("lacks the PS1 GPU packet colour", StringComparison.Ordinal));
    }

    [Fact]
    public void ALinearSamplerIsRefused()
    {
        var document = Document(Program(true), Program(true), filter: SceneTextureFilter.Linear);

        Assert.Contains(ScenePs1GpuValidation.Check(document),
            static problem => problem.Contains("level 0 nearest", StringComparison.Ordinal));
    }

    private static ScenePs1GpuProgram Program(bool displayTarget, ScenePs1GpuBlendRate? rate = null) =>
        new(Rule, SceneTextureCoordinateInterpolation.ScreenLinear, true, displayTarget, rate);

    /// <summary>
    ///     Two one-triangle primitives, one per material, the second textured. A material with a program is derived from
    ///     its source, whose textured base layer is bound to the image; one without is an ordinary portable material.
    /// </summary>
    private static ModelDocument Document(ScenePs1GpuProgram? first, ScenePs1GpuProgram? second, bool streams = true,
        SceneTextureFilter filter = SceneTextureFilter.Nearest, SceneTextureBinding? texture = null)
    {
        var binding = texture ?? new SceneTextureBinding(0, 0);

        SceneMaterial Material(string name, ScenePs1GpuProgram? program, SceneTextureBinding? bound)
        {
            if (program is null)
            {
                return new SceneMaterial(name, Vector4.One, bound);
            }

            var source = new SceneMaterialSource(Vector4.One, true, SceneLightingModel.Lambert,
                bound is { } layer ? [ScenePaletteLightMaterials.BaseLayer(layer)] : null)
            {
                Ps1Gpu = program
            };
            return SceneMaterial.FromSource(name, source);
        }

        ScenePrimitive Primitive(int material)
        {
            SceneVertex[] vertices =
            [
                new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
                new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
            ];
            return new ScenePrimitive("triangle", vertices, [0, 1, 2], material)
            {
                Attributes = streams
                    ? [Stream(ScenePs1GpuProgram.PacketColorSemantic, 4), Stream(ScenePs1GpuProgram.PrimitiveFlagsSemantic, 3)]
                    : []
            };
        }

        return new ModelDocument("fixture", "ps1-gpu", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)],
            [new SceneMesh("mesh", [Primitive(0), Primitive(1)])],
            [Material("flat", first, null), Material("textured", second, binding)],
            [Image()], [new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat, filter, filter)]);
    }

    private static SceneAttributeStream Stream(string semantic, int components) =>
        new(semantic, semantic, SceneAttributeDomain.Vertex, SceneAttributeComponentType.Float32, components, 3,
            new byte[3 * components * 4]);

    private static SceneImage Image() => new("texture", Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVQIHWP4z8DwHwAFgAI/ScLbtAAAAABJRU5ErkJggg=="));
}
