using System.Numerics;
using System.Runtime.CompilerServices;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Pins the vertex layout the input assembler is configured against.</summary>
/// <remarks>
///     <c>SceneGpuVertex</c> declares a 152-byte stride and documents each attribute's byte offset,
///     and the pipeline's input-element descriptions repeat those numbers independently. Nothing
///     connects the two, so inserting or reordering a field changes the struct while the descriptions
///     keep the old offsets: the GPU then reads normals out of positions. That produces a wrong
///     picture on a device, which a portable suite cannot see - but the layout itself is ordinary
///     managed memory, so the arithmetic behind it can be checked here.
/// </remarks>
public sealed class SceneGpuVertexTests
{
    /// <summary>Byte offset of a field from the start of the struct.</summary>
    private static int OffsetOf(in SceneGpuVertex vertex, in Vector3 field)
    {
        return (int)Unsafe.ByteOffset(ref Unsafe.AsRef(in Unsafe.As<SceneGpuVertex, byte>(ref Unsafe.AsRef(in vertex))),
            ref Unsafe.As<Vector3, byte>(ref Unsafe.AsRef(in field)));
    }

    /// <summary>Byte offset of a four-component field from the start of the struct.</summary>
    private static int OffsetOf(in SceneGpuVertex vertex, in Vector4 field)
    {
        return (int)Unsafe.ByteOffset(ref Unsafe.AsRef(in Unsafe.As<SceneGpuVertex, byte>(ref Unsafe.AsRef(in vertex))),
            ref Unsafe.As<Vector4, byte>(ref Unsafe.AsRef(in field)));
    }

    /// <summary>Byte offset of a two-component field from the start of the struct.</summary>
    private static int OffsetOf(in SceneGpuVertex vertex, in Vector2 field)
    {
        return (int)Unsafe.ByteOffset(ref Unsafe.AsRef(in Unsafe.As<SceneGpuVertex, byte>(ref Unsafe.AsRef(in vertex))),
            ref Unsafe.As<Vector2, byte>(ref Unsafe.AsRef(in field)));
    }

    /// <summary>The declared native stride matches the exact managed upload size.</summary>
    [Fact]
    public void TheDeclaredStrideMatchesTheActualSize()
    {
        // The constant is what the pipeline is configured with; the size is what is actually copied.
        // A mismatch writes each vertex at the wrong address without any error being raised.
        Assert.Equal(152, SceneGpuVertex.Stride);
        Assert.Equal(152, Unsafe.SizeOf<SceneGpuVertex>());
    }

    /// <summary>Every retained and appended input occupies its documented byte offset.</summary>
    [Fact]
    public void EveryAttributeSitsAtTheOffsetItsDocumentationClaims()
    {
        var vertex = new SceneGpuVertex(Vector3.Zero, Vector3.Zero, Vector4.Zero, Vector2.Zero);

        Assert.Equal(0, OffsetOf(vertex, vertex.Position));
        Assert.Equal(12, OffsetOf(vertex, vertex.Normal));
        Assert.Equal(24, OffsetOf(vertex, vertex.Color));
        Assert.Equal(40, OffsetOf(vertex, vertex.TexCoord));
        Assert.Equal(48, OffsetOf(vertex, vertex.Tangent));
        Assert.Equal(60, OffsetOf(vertex, vertex.Bitangent));
        Assert.Equal(72, OffsetOf(vertex, vertex.NormalTexCoord));
        Assert.Equal(80, OffsetOf(vertex, vertex.OcclusionTexCoord));
        Assert.Equal(88, OffsetOf(vertex, vertex.MetallicRoughnessTexCoord));
        Assert.Equal(96, OffsetOf(vertex, vertex.SpecularTexCoord));
        Assert.Equal(104, OffsetOf(vertex, vertex.EmissiveTexCoord));
        Assert.Equal(112, OffsetOf(vertex, vertex.SpecularColorTexCoord));
        Assert.Equal(120, OffsetOf(vertex, vertex.TransmissionTexCoord));
        Assert.Equal(128, OffsetOf(vertex, vertex.ClearcoatTexCoord));
        Assert.Equal(136, OffsetOf(vertex, vertex.ClearcoatRoughnessTexCoord));
        Assert.Equal(144, OffsetOf(vertex, vertex.ClearcoatNormalTexCoord));
    }

    /// <summary>The complete attribute sizes account for every uploaded byte without padding.</summary>
    [Fact]
    public void TheAttributesTogetherAccountForTheWholeStride()
    {
        // 12 + 12 + 16 + 8 + 12 + 12 + 10*8 = 152 with no padding. If a future field forced alignment padding, the
        // stride constant would have to change with it, and this is what says so.
        Assert.Equal(SceneGpuVertex.Stride,
            Unsafe.SizeOf<Vector3>() + Unsafe.SizeOf<Vector3>()
                                     + Unsafe.SizeOf<Vector4>() + 11 * Unsafe.SizeOf<Vector2>() +
                                     2 * Unsafe.SizeOf<Vector3>());
    }

    /// <summary>Appending a tangent basis does not quantize or normalize any stored source component.</summary>
    [Fact]
    public void EveryComponentIsStoredUnchanged()
    {
        // The type's own remark is that no source color, index, influence or coincident vertex is
        // quantized or merged, so a value in is the same value out, including a negative and a
        // greater-than-one color channel that a normalized format would clip.
        var vertex = new SceneGpuVertex(
            new Vector3(1.5f, -2.25f, 3.125f), new Vector3(0f, -1f, 0f),
            new Vector4(2f, -0.5f, 0.25f, 1f), new Vector2(7.875f, -0.125f),
            new Vector3(0.25f, -3f, 0.5f), new Vector3(-7f, 2.25f, 4f));

        Assert.Equal(new Vector3(1.5f, -2.25f, 3.125f), vertex.Position);
        Assert.Equal(new Vector3(0f, -1f, 0f), vertex.Normal);
        Assert.Equal(new Vector4(2f, -0.5f, 0.25f, 1f), vertex.Color);
        Assert.Equal(new Vector2(7.875f, -0.125f), vertex.TexCoord);
        Assert.Equal(new Vector3(0.25f, -3f, 0.5f), vertex.Tangent);
        Assert.Equal(new Vector3(-7f, 2.25f, 4f), vertex.Bitangent);
        Assert.Equal(vertex.TexCoord, vertex.NormalTexCoord);
        Assert.Equal(vertex.TexCoord, vertex.OcclusionTexCoord);
        Assert.Equal(vertex.TexCoord, vertex.MetallicRoughnessTexCoord);
        Assert.Equal(vertex.TexCoord, vertex.SpecularTexCoord);
        Assert.Equal(vertex.TexCoord, vertex.EmissiveTexCoord);
        Assert.Equal(vertex.TexCoord, vertex.SpecularColorTexCoord);
        Assert.Equal(vertex.TexCoord, vertex.TransmissionTexCoord);
    }

    /// <summary>The original four-argument construction retains zero normals and supplies zero tangent sentinels.</summary>
    [Fact]
    public void AZeroNormalSurvivesAsTheDocumentedUnlitSentinel()
    {
        // The constructor's documentation calls a zero normal the explicit undefined/unlit sentinel,
        // so it must not be normalized or replaced on the way in.
        var vertex = new SceneGpuVertex(Vector3.One, Vector3.Zero, Vector4.One, Vector2.Zero);
        Assert.Equal(Vector3.Zero, vertex.Normal);
        Assert.Equal(Vector3.Zero, vertex.Tangent);
        Assert.Equal(Vector3.Zero, vertex.Bitangent);
    }

    /// <summary>Rigid staging preserves authored skew, handedness and linear scale while ignoring translation.</summary>
    /// <param name="handedness">The authored positive or negative bitangent sign.</param>
    [Theory]
    [InlineData(1f)]
    [InlineData(-1f)]
    public void AuthoredBasisUsesTheWorldLinearTransformWithoutRebuilding(float handedness)
    {
        var source = new SceneVertex(Vector3.Zero, Vector3.UnitZ,
            new Vector4(0.25f, 0.5f, 0.75f, 1f), new Vector2(-3f, 8f));
        var world = new Matrix4x4(
            -2f, 1f, 0f, 0f,
            0f, 3f, 0.5f, 0f,
            4f, 0f, 5f, 0f,
            100f, -200f, 300f, 1f);
        var vertex = SceneGpuVertex.FromRigidBasis(source, new Vector3(11f, 12f, 13f), Vector3.UnitX,
            new Vector4(0.6f, 0f, 0.8f, handedness), world);

        // The authored local cross product is (0, 0.6, 0), independently of the supplied world normal.
        AssertNear(new Vector3(2f, 0.6f, 4f), vertex.Tangent);
        AssertNear(new Vector3(0f, 1.8f, 0.3f) * handedness, vertex.Bitangent);
        Assert.Equal(Vector3.UnitX, vertex.Normal);
        Assert.Equal(new Vector3(11f, 12f, 13f), vertex.Position);
        Assert.Equal(source.Color, vertex.Color);
        Assert.Equal(source.TexCoord, vertex.TexCoord);
        Assert.InRange(Vector3.Dot(vertex.Normal, vertex.Tangent), 1.99f, 2.01f);
        Assert.True(vertex.Tangent.Length() > 4f);
        Assert.True(vertex.Bitangent.Length() > 1.8f);
    }

    /// <summary>Each supplied sample transform produces its own basis rather than reusing another pose bank.</summary>
    [Fact]
    public void SuppliedSampleMatricesProduceIndependentBases()
    {
        var source = new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero);
        var tangent = new Vector4(1f, 0f, 0f, 1f);
        var first = SceneGpuVertex.FromRigidBasis(source, Vector3.Zero, Vector3.UnitZ, tangent,
            Matrix4x4.CreateScale(2f, 3f, 4f));
        var second = SceneGpuVertex.FromRigidBasis(source, Vector3.Zero, Vector3.UnitZ, tangent,
            Matrix4x4.CreateScale(7f, -5f, 9f));
        Assert.Equal(new Vector3(2f, 0f, 0f), first.Tangent);
        Assert.Equal(new Vector3(0f, 3f, 0f), first.Bitangent);
        Assert.Equal(new Vector3(7f, 0f, 0f), second.Tangent);
        Assert.Equal(new Vector3(0f, -5f, 0f), second.Bitangent);
    }

    /// <summary>Parallel authored axes and singular transforms retain zero directions for shader-safe handling.</summary>
    [Fact]
    public void DegenerateDirectionsAreNotReplacedWithAnInventedBasis()
    {
        var source = new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero);
        var parallel = SceneGpuVertex.FromRigidBasis(source, Vector3.Zero, Vector3.UnitZ,
            new Vector4(0f, 0f, 1f, -1f), Matrix4x4.Identity);
        Assert.Equal(Vector3.UnitZ, parallel.Tangent);
        Assert.Equal(Vector3.Zero, parallel.Bitangent);
        var collapsed = SceneGpuVertex.FromRigidBasis(source, Vector3.Zero, Vector3.UnitZ,
            new Vector4(1f, 0f, 0f, 1f), Matrix4x4.CreateScale(0f, 2f, 3f));
        Assert.Equal(Vector3.Zero, collapsed.Tangent);
        Assert.Equal(new Vector3(0f, 2f, 0f), collapsed.Bitangent);
    }

    /// <summary>Allows only ordinary Float32 multiply/add rounding in a three-component expected basis.</summary>
    /// <param name="expected">The independently calculated vector.</param>
    /// <param name="actual">The staged vector.</param>
    private static void AssertNear(Vector3 expected, Vector3 actual)
    {
        Assert.InRange(Vector3.Distance(expected, actual), 0f, 0.00001f);
    }
}
