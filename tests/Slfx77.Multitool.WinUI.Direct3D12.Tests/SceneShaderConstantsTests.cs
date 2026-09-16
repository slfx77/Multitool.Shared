using System.Numerics;
using System.Runtime.CompilerServices;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Pins the root-constant payload the pipeline's root signature is sized against.</summary>
/// <remarks>
///     The type declares a DWORD count and a byte length as separate constants, documents field
///     offsets, and the root signature is configured from the DWORD count independently. Nothing
///     connects any of those to the struct itself. A field added or reordered changes the layout
///     while the root signature keeps the old size, and the GPU then reads a matrix out of whatever
///     follows it — a wrong picture on a device, which a portable suite cannot see, from arithmetic
///     a portable suite can check exactly.
/// </remarks>
public sealed class SceneShaderConstantsTests
{
    /// <summary>Creates default material constants with distinct ambient values.</summary>
    private static SceneShaderConstants Constants() => new(
        Matrix4x4.Identity, Vector4.One, new Vector4(0f, 1f, 0f, 2f),
        new Vector4(0.1f, 0.2f, 0.3f, 0f), new Vector4(1f, 0.5f, 0f, 1f));

    /// <summary>Byte offset of a four-component field from the start of the struct.</summary>
    private static int OffsetOf(in SceneShaderConstants value, in Vector4 field) =>
        (int)Unsafe.ByteOffset(
            ref Unsafe.AsRef(in Unsafe.As<SceneShaderConstants, byte>(ref Unsafe.AsRef(in value))),
            ref Unsafe.As<Vector4, byte>(ref Unsafe.AsRef(in field)));

    /// <summary>The complete upload fits beside fourteen one-DWORD descriptor tables.</summary>
    [Fact]
    public void TheDwordCountTheByteLengthAndTheActualSizeAllAgree()
    {
        // Three independent statements of one number. The root signature is built from the first,
        // the upload from the second, and the copy from the third.
        Assert.Equal(200, SceneShaderConstants.ByteLength);
        Assert.Equal(50u, SceneShaderConstants.DwordCount);
        Assert.Equal(200, Unsafe.SizeOf<SceneShaderConstants>());
        Assert.Equal(SceneShaderConstants.ByteLength, (int)SceneShaderConstants.DwordCount * sizeof(uint));
        Assert.Equal(64u, SceneShaderConstants.DwordCount + 14);
        Assert.Equal(1, Constants().AmbientColor.W);
        Assert.Equal(Vector2.One, Constants().SpecularColorGB);
    }

    /// <summary>Every field matches the HLSL register layout.</summary>
    [Fact]
    public void EveryFieldSitsAtTheOffsetItsDocumentationClaims()
    {
        var constants = Constants();

        Assert.Equal(0, (int)Unsafe.ByteOffset(
            ref Unsafe.AsRef(in Unsafe.As<SceneShaderConstants, byte>(ref Unsafe.AsRef(in constants))),
            ref Unsafe.As<Matrix4x4, byte>(ref Unsafe.AsRef(in constants.ViewProjection))));
        Assert.Equal(64, OffsetOf(constants, constants.BaseColor));
        Assert.Equal(80, OffsetOf(constants, constants.LightDirectionAndIntensity));
        Assert.Equal(96, OffsetOf(constants, constants.AmbientColor));
        Assert.Equal(112, OffsetOf(constants, constants.Flags));
        Assert.Equal(128, OffsetOf(constants, constants.Maps));
        Assert.Equal(144, OffsetOf(constants, constants.Pbr));
        Assert.Equal(160, OffsetOf(constants, constants.View));
        Assert.Equal(176, OffsetOf(constants, constants.Emission));
        Assert.Equal(192, (int)Unsafe.ByteOffset(
            ref Unsafe.AsRef(in Unsafe.As<SceneShaderConstants, byte>(ref Unsafe.AsRef(in constants))),
            ref Unsafe.As<Vector2, byte>(ref Unsafe.AsRef(in constants.SpecularColorGB))));
    }

    /// <summary>The row-vector transform remains byte-identical.</summary>
    [Fact]
    public void TheMatrixIsCopiedWithoutTransposition()
    {
        // The remark says row-vector order, copied as is. Transposing here would be invisible for
        // the identity matrix and wrong for every other, so the check uses an asymmetric one.
        var matrix = new Matrix4x4(
            1, 2, 3, 4,
            5, 6, 7, 8,
            9, 10, 11, 12,
            13, 14, 15, 16);

        var stored = new SceneShaderConstants(matrix, Vector4.One, Vector4.UnitX, Vector4.Zero,
            Vector4.Zero).ViewProjection;

        Assert.Equal(matrix, stored);
        Assert.Equal(2f, stored.M12);
        Assert.Equal(5f, stored.M21);
    }

    /// <summary>Ambient RGB and all specular components retain their exact linear values.</summary>
    [Fact]
    public void MaterialValuesArePackedWithoutColorConversion()
    {
        // The remark is explicit that no intensity, color conversion, normalization or material
        // fallback is introduced here, so an unnormalized direction and an out-of-range color both
        // have to survive untouched.
        var constants = new SceneShaderConstants(Matrix4x4.Identity,
            new Vector4(2f, -1f, 0.5f, 1f), new Vector4(0f, 0f, 7f, 3f),
            new Vector4(0.1f, 0.2f, 0.3f, 99f), new Vector4(2f, 0.25f, 1f, 1f), new Vector4(1f, 0.5f, 1f, 0.25f),
            new Vector4(1, 0.3f, 0.7f, 0.8f), new Vector4(2, 3, 4, 1), new Vector4(0.2f, 0.4f, 0.6f, 15), new Vector3(50, 0.25f, 2));

        Assert.Equal(new Vector4(2f, -1f, 0.5f, 1f), constants.BaseColor);
        Assert.Equal(new Vector4(0f, 0f, 7f, 3f), constants.LightDirectionAndIntensity);
        Assert.Equal(new Vector4(0.1f, 0.2f, 0.3f, 50), constants.AmbientColor);
        Assert.Equal(new Vector4(2f, 0.25f, 1f, 1f), constants.Flags);
        Assert.Equal(new Vector4(1f, 0.5f, 1f, 0.25f), constants.Maps);
        Assert.Equal(new Vector4(1, 0.3f, 0.7f, 0.8f), constants.Pbr);
        Assert.Equal(new Vector4(2, 3, 4, 1), constants.View);
        Assert.Equal(new Vector4(0.2f, 0.4f, 0.6f, 15), constants.Emission);
        Assert.Equal(new Vector2(0.25f, 2), constants.SpecularColorGB);
    }

    /// <summary>The root constants contain no uninitialized padding.</summary>
    [Fact]
    public void TheFieldsTogetherAccountForTheWholePayload()
    {
        // A matrix, eight four-component vectors and one two-component vector occupy 200 bytes. A future field forcing alignment padding
        // would have to move both constants with it, and this is what says so.
        Assert.Equal(SceneShaderConstants.ByteLength,
            Unsafe.SizeOf<Matrix4x4>() + (8 * Unsafe.SizeOf<Vector4>()) + Unsafe.SizeOf<Vector2>());
    }
}
