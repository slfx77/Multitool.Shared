using System.Numerics;
using System.Runtime.CompilerServices;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Pins the root-constant payload the pipeline's root signature is sized against.</summary>
/// <remarks>
///     The type declares a DWORD count and a byte length as separate constants, documents field
///     offsets, and the root signature is configured from the DWORD count independently. Nothing
///     connects any of those to the struct itself. A field added or reordered changes the layout
///     while the root signature keeps the old size, and the GPU then reads a matrix out of whatever
///     follows it â€” a wrong picture on a device, which a portable suite cannot see, from arithmetic
///     a portable suite can check exactly.
/// </remarks>
public sealed class SceneShaderConstantsTests
{
    /// <summary>PBR identity remains distinguishable from Lambert at every valid IOR boundary without losing precision.</summary>
    /// <param name="ior">A finite source IOR, including zero's effective-infinity convention.</param>
    /// <param name="expected">The ABI's exact first lane, independent of the other material factors.</param>
    [Theory]
    [InlineData(0f, -1f)]
    [InlineData(1f, 1f)]
    [InlineData(1.0000001f, 1.0000001f)]
    [InlineData(1.5f, 1.5f)]
    [InlineData(2.4f, 2.4f)]
    [InlineData(float.MaxValue, float.MaxValue)]
    public void IorRetainsExactValueWithinTheExistingLightingLane(float ior, float expected)
    {
        var material = new SceneMaterial("dielectric", Vector4.One, unlit: false)
        {
            LightingModel = SceneLightingModel.MetallicRoughness,
            IndexOfRefraction = ior,
            MetallicFactor = 0.25f, RoughnessFactor = 0.625f, SpecularFactor = 0.75f
        };
        Assert.Equal(new Vector4(expected, 0.25f, 0.625f, 0.75f), SceneShaderConstants.CreatePbrFlags(material));
        Assert.Equal(new Vector4(0, 0, 1, 1), SceneShaderConstants.CreatePbrFlags(null));
        Assert.Equal(new Vector4(0, 0, 1, 1),
            SceneShaderConstants.CreatePbrFlags(new SceneMaterial("Lambert", Vector4.One, unlit: false)));
    }

    /// <summary>Creates default material constants with distinct ambient values.</summary>
    private static SceneShaderConstants Constants()
    {
        return new SceneShaderConstants(
            Matrix4x4.Identity, Vector4.One, new Vector4(0f, 1f, 0f, 2f),
            new Vector4(0.1f, 0.2f, 0.3f, 0f), new Vector4(1f, 0.5f, 0f, 1f));
    }

    /// <summary>Byte offset of a four-component field from the start of the struct.</summary>
    private static int OffsetOf(in SceneShaderConstants value, in Vector4 field)
    {
        return (int)Unsafe.ByteOffset(
            ref Unsafe.AsRef(in Unsafe.As<SceneShaderConstants, byte>(ref Unsafe.AsRef(in value))),
            ref Unsafe.As<Vector4, byte>(ref Unsafe.AsRef(in field)));
    }

    /// <summary>The complete upload fits beside four one-DWORD descriptor tables.</summary>
    [Fact]
    public void TheDwordCountTheByteLengthAndTheActualSizeAllAgree()
    {
        // Three independent statements of one number. The root signature is built from the first,
        // the upload from the second, and the copy from the third.
        Assert.Equal(240, SceneShaderConstants.ByteLength);
        Assert.Equal(60u, SceneShaderConstants.DwordCount);
        Assert.Equal(240, Unsafe.SizeOf<SceneShaderConstants>());
        Assert.Equal(SceneShaderConstants.ByteLength, (int)SceneShaderConstants.DwordCount * sizeof(uint));
        Assert.Equal(64u, SceneShaderConstants.DwordCount + 4);
        Assert.Equal(1, Constants().AmbientColor.W);
        Assert.Equal(Vector2.One, Constants().SpecularColorGB);
        Assert.Equal(0f, Constants().TransmissionFactor);
        Assert.Equal(0u, Constants().Padding);
        Assert.Equal(Vector4.Zero, Constants().Clearcoat);
    }

    /// <summary>The eleven-role mask uses only the former alignment DWORD and retains every role bit.</summary>
    [Fact]
    public void PointMagnificationMaskRetainsAllElevenRolesWithoutGrowingRootConstants()
    {
        var constants = new SceneShaderConstants(Matrix4x4.Identity, Vector4.One, Vector4.UnitX,
            Vector4.Zero, Vector4.Zero, pointMagnificationMask: 0x7ffu);
        Assert.Equal(0x7ffu, constants.Padding);
        Assert.Equal(240, Unsafe.SizeOf<SceneShaderConstants>());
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
        Assert.Equal(208, OffsetOf(constants, constants.Clearcoat));
        Assert.Equal(224, OffsetOf(constants, constants.ViewDepthOffset));
        Assert.Equal(192, (int)Unsafe.ByteOffset(
            ref Unsafe.AsRef(in Unsafe.As<SceneShaderConstants, byte>(ref Unsafe.AsRef(in constants))),
            ref Unsafe.As<Vector2, byte>(ref Unsafe.AsRef(in constants.SpecularColorGB))));
        Assert.Equal(200, (int)Unsafe.ByteOffset(
            ref Unsafe.AsRef(in Unsafe.As<SceneShaderConstants, byte>(ref Unsafe.AsRef(in constants))),
            ref Unsafe.As<float, byte>(ref Unsafe.AsRef(in constants.TransmissionFactor))));
        Assert.Equal(204, (int)Unsafe.ByteOffset(
            ref Unsafe.AsRef(in Unsafe.As<SceneShaderConstants, byte>(ref Unsafe.AsRef(in constants))),
            ref Unsafe.As<uint, byte>(ref Unsafe.AsRef(in constants.Padding))));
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
            new Vector4(1, 0.3f, 0.7f, 0.8f), new Vector4(2, 3, 4, 1), new Vector4(0.2f, 0.4f, 0.6f, 15),
            new Vector3(50, 0.25f, 2), 0.625f);

        Assert.Equal(new Vector4(2f, -1f, 0.5f, 1f), constants.BaseColor);
        Assert.Equal(new Vector4(0f, 0f, 7f, 3f), constants.LightDirectionAndIntensity);
        Assert.Equal(new Vector4(0.1f, 0.2f, 0.3f, 50), constants.AmbientColor);
        Assert.Equal(new Vector4(2f, 0.25f, 1f, 1f), constants.Flags);
        Assert.Equal(new Vector4(1f, 0.5f, 1f, 0.25f), constants.Maps);
        Assert.Equal(new Vector4(1, 0.3f, 0.7f, 0.8f), constants.Pbr);
        Assert.Equal(new Vector4(2, 3, 4, 1), constants.View);
        Assert.Equal(new Vector4(0.2f, 0.4f, 0.6f, 15), constants.Emission);
        Assert.Equal(new Vector2(0.25f, 2), constants.SpecularColorGB);
        Assert.Equal(0.625f, constants.TransmissionFactor);
        Assert.Equal(0u, constants.Padding);
    }

    /// <summary>Normal-map mode distinguishes an absent map, an authored basis and a derivative basis.</summary>
    /// <param name="mapped">Whether the material includes a normal texture.</param>
    /// <param name="authoredTangents">Whether the source includes complete tangents.</param>
    /// <param name="expectedMode">The shader's disabled, authored or derivative mode.</param>
    [Theory]
    [InlineData(false, false, 0f)]
    [InlineData(false, true, 0f)]
    [InlineData(true, true, 1f)]
    [InlineData(true, false, 2f)]
    public void MapFlagsSelectTheAvailableNormalBasis(bool mapped, bool authoredTangents, float expectedMode)
    {
        var primitive = Triangle(authoredTangents);
        var material = new SceneMaterial("surface", Vector4.One, unlit: false)
        {
            NormalTexture = mapped ? new SceneTextureBinding(0, 0) : null,
            NormalScale = 0.5f,
            OcclusionTexture = new SceneTextureBinding(1, 0),
            OcclusionStrength = 0.25f
        };

        var maps = SceneShaderConstants.CreateMapFlags(material, primitive);

        Assert.Equal(new Vector4(expectedMode, 0.5f, 1f, 0.25f), maps);
        Assert.Equal(authoredTangents, primitive.Tangents is not null);
    }

    /// <summary>Default geometry without a material never activates a normal or occlusion map.</summary>
    /// <param name="authoredTangents">Whether the source carries an unused tangent basis.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MissingMaterialDisablesMaps(bool authoredTangents)
    {
        Assert.Equal(new Vector4(0f, 1f, 0f, 1f),
            SceneShaderConstants.CreateMapFlags(null, Triangle(authoredTangents)));
    }

    /// <summary>Derivative mode preserves a zero normal scale without enabling an absent occlusion map.</summary>
    [Fact]
    public void ZeroNormalScaleDoesNotChangeTheBasisOrEnableOcclusion()
    {
        var material = new SceneMaterial("surface", Vector4.One, unlit: false)
        {
            NormalTexture = new SceneTextureBinding(0, 0),
            NormalScale = 0f,
            OcclusionStrength = 0.125f
        };

        Assert.Equal(new Vector4(2f, 0f, 0f, 0.125f),
            SceneShaderConstants.CreateMapFlags(material, Triangle(false)));
    }

    /// <summary>Flat surfaces ignore an authored basis while retaining its immutable source data.</summary>
    /// <param name="mapped">Whether normal mapping is enabled for this draw.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FlatSurfacesIgnoreAuthoredTangents(bool mapped)
    {
        var source = Triangle(true);
        var primitive = new ScenePrimitive(source.Name, source.Vertices, source.Indices,
            tangents: source.Tangents, normalMode: SceneNormalMode.Flat);
        var material = new SceneMaterial("flat", Vector4.One, unlit: false)
        {
            NormalTexture = mapped ? new SceneTextureBinding(0, 0) : null
        };
        Assert.Equal(mapped ? 2f : 0f, SceneShaderConstants.CreateMapFlags(material, primitive).X);
        Assert.Same(source.Tangents, primitive.Tangents);
    }

    /// <summary>Surface-derived mode is distinct from failed authored-normal admission in the shader ABI.</summary>
    /// <param name="status">A normal sample outcome.</param>
    /// <param name="expected">The corresponding shader policy value.</param>
    [Theory]
    [InlineData(SceneNormalStatus.Defined, 0f)]
    [InlineData(SceneNormalStatus.Unlit, 0f)]
    [InlineData(SceneNormalStatus.SurfaceDerived, 2f)]
    [InlineData(SceneNormalStatus.SingularMap, 1f)]
    [InlineData(SceneNormalStatus.IllConditionedMap, 1f)]
    [InlineData(SceneNormalStatus.UndefinedNormalVector, 1f)]
    [InlineData((SceneNormalStatus)999, 1f)]
    public void NormalFlagsPreserveAdmissionOutcomes(SceneNormalStatus status, float expected)
    {
        Assert.Equal(expected, SceneShaderConstants.CreateNormalFlag(status));
    }

    /// <summary>Creates exact geometry with an optional complete authored basis for material-flag selection.</summary>
    /// <param name="authoredTangents">Whether to preserve a source tangent at each vertex.</param>
    /// <returns>A triangle with stable geometry and optional tangent data.</returns>
    private static ScenePrimitive Triangle(bool authoredTangents)
    {
        return new ScenePrimitive("triangle",
        [
            new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ], [0, 1, 2], tangents: authoredTangents
            ? new SceneTangents(Enumerable.Repeat(new Vector4(1f, 0f, 0f, 1f), 3))
            : null);
    }

    /// <summary>The root constants contain no uninitialized padding.</summary>
    [Fact]
    public void TheFieldsTogetherAccountForTheWholePayload()
    {
        // A matrix, ten four-component vectors, one two-component vector and two scalar lanes occupy 240 bytes. Additional alignment padding
        // would have to move both constants with it, and this is what says so.
        Assert.Equal(SceneShaderConstants.ByteLength,
            Unsafe.SizeOf<Matrix4x4>() + 10 * Unsafe.SizeOf<Vector4>() + Unsafe.SizeOf<Vector2>() + 2 * sizeof(float));
    }
}
