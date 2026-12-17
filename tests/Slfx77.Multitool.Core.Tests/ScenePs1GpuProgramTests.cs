// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>A program's kind: packet by default, and a Display program states nothing the v6 surface does not have.</summary>
public sealed class ScenePs1GpuProgramTests
{
    private static readonly SceneMaterialRule Rule = new("ps1-gpu.fixture", SceneValueProvenance.Assumed, "synthetic fixture");

    /// <summary>A program built as before P2b is a packet program with the values it was given.</summary>
    [Fact]
    public void AProgramIsAPacketProgramByDefault()
    {
        var program = new ScenePs1GpuProgram(Rule, SceneTextureCoordinateInterpolation.ScreenLinear, true, true,
            ScenePs1GpuBlendRate.Subtract);

        Assert.Equal(ScenePs1GpuSurfaceKind.Packet, program.Kind);
        Assert.Equal(SceneTextureCoordinateInterpolation.ScreenLinear, program.TexelAddresses);
        Assert.True(program.Dither);
        Assert.True(program.DisplayTarget);
        Assert.Equal(ScenePs1GpuBlendRate.Subtract, program.BlendRate);
        Assert.Same(Rule, program.Rule);
    }

    /// <summary>The Display factory and the explicit constructor give the same v6 program.</summary>
    [Fact]
    public void CreateDisplayStatesTheV6Surface()
    {
        var created = ScenePs1GpuProgram.CreateDisplay(Rule);
        var constructed = new ScenePs1GpuProgram(Rule, SceneTextureCoordinateInterpolation.PerspectiveCorrect, false,
            false, null, ScenePs1GpuSurfaceKind.Display);

        foreach (var program in new[] { created, constructed })
        {
            Assert.Equal(ScenePs1GpuSurfaceKind.Display, program.Kind);
            Assert.Equal(SceneTextureCoordinateInterpolation.PerspectiveCorrect, program.TexelAddresses);
            Assert.False(program.Dither);
            Assert.False(program.DisplayTarget);
            Assert.Null(program.BlendRate);
            Assert.Same(Rule, program.Rule);
        }

        Assert.Throws<ArgumentNullException>(() => ScenePs1GpuProgram.CreateDisplay(null!));
    }

    /// <summary>
    ///     A Display program with screen-linear texel addresses, a dither, a display target or a blend rate is refused:
    ///     NeversoftMultitool's v6 surface has none of them.
    /// </summary>
    [Fact]
    public void ADisplayProgramWithPacketStateIsRefused()
    {
        const SceneTextureCoordinateInterpolation perspective = SceneTextureCoordinateInterpolation.PerspectiveCorrect;
        Func<ScenePs1GpuProgram>[] refused =
        [
            () => new ScenePs1GpuProgram(Rule, SceneTextureCoordinateInterpolation.ScreenLinear, false, false, null,
                ScenePs1GpuSurfaceKind.Display),
            () => new ScenePs1GpuProgram(Rule, perspective, true, false, null, ScenePs1GpuSurfaceKind.Display),
            () => new ScenePs1GpuProgram(Rule, perspective, false, true, null, ScenePs1GpuSurfaceKind.Display),
            () => new ScenePs1GpuProgram(Rule, perspective, false, false, ScenePs1GpuBlendRate.Average,
                ScenePs1GpuSurfaceKind.Display)
        ];
        foreach (var create in refused)
        {
            var refusal = Assert.Throws<ArgumentException>(create);
            Assert.Equal("kind", refusal.ParamName);
        }
    }

    /// <summary>A kind outside the enumeration is refused by its parameter name.</summary>
    [Fact]
    public void AnUnknownKindIsRefused()
    {
        var refusal = Assert.Throws<ArgumentOutOfRangeException>(() => new ScenePs1GpuProgram(Rule,
            SceneTextureCoordinateInterpolation.PerspectiveCorrect, false, false, null, (ScenePs1GpuSurfaceKind)2));
        Assert.Equal("kind", refusal.ParamName);
    }

    /// <summary>A Display program keeps the packet texel classes unchanged; its coverage is the material's cutoff.</summary>
    [Fact]
    public void ADisplayProgramKeepsThePacketTexelClasses()
    {
        var program = ScenePs1GpuProgram.CreateDisplay(Rule);

        Assert.Equal(ScenePs1GpuTexelClass.Transparent, program.ClassifyTexel(0));
        Assert.Equal(ScenePs1GpuTexelClass.Solid, program.ClassifyTexel(253));
        Assert.Equal(ScenePs1GpuTexelClass.SemiTransparent, program.ClassifyTexel(254));
        Assert.Equal(ScenePs1GpuTexelClass.Solid, program.ClassifyTexel(255));
        Assert.Null(program.ClassifyTexel(128));
    }
}
