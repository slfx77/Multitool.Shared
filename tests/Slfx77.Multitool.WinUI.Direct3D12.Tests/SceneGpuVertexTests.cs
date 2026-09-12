using System.Numerics;
using System.Runtime.CompilerServices;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Pins the vertex layout the input assembler is configured against.</summary>
/// <remarks>
///     <c>SceneGpuVertex</c> declares a 48-byte stride and documents each attribute's byte offset,
///     and the pipeline's input-element descriptions repeat those numbers independently. Nothing
///     connects the two, so inserting or reordering a field changes the struct while the descriptions
///     keep the old offsets: the GPU then reads normals out of positions. That produces a wrong
///     picture on a device, which a portable suite cannot see - but the layout itself is ordinary
///     managed memory, so the arithmetic behind it can be checked here.
/// </remarks>
public sealed class SceneGpuVertexTests
{
    /// <summary>Byte offset of a field from the start of the struct.</summary>
    private static int OffsetOf(in SceneGpuVertex vertex, in Vector3 field) =>
        (int)Unsafe.ByteOffset(ref Unsafe.AsRef(in Unsafe.As<SceneGpuVertex, byte>(ref Unsafe.AsRef(in vertex))),
            ref Unsafe.As<Vector3, byte>(ref Unsafe.AsRef(in field)));

    /// <summary>Byte offset of a four-component field from the start of the struct.</summary>
    private static int OffsetOf(in SceneGpuVertex vertex, in Vector4 field) =>
        (int)Unsafe.ByteOffset(ref Unsafe.AsRef(in Unsafe.As<SceneGpuVertex, byte>(ref Unsafe.AsRef(in vertex))),
            ref Unsafe.As<Vector4, byte>(ref Unsafe.AsRef(in field)));

    /// <summary>Byte offset of a two-component field from the start of the struct.</summary>
    private static int OffsetOf(in SceneGpuVertex vertex, in Vector2 field) =>
        (int)Unsafe.ByteOffset(ref Unsafe.AsRef(in Unsafe.As<SceneGpuVertex, byte>(ref Unsafe.AsRef(in vertex))),
            ref Unsafe.As<Vector2, byte>(ref Unsafe.AsRef(in field)));

    [Fact]
    public void TheDeclaredStrideMatchesTheActualSize()
    {
        // The constant is what the pipeline is configured with; the size is what is actually copied.
        // A mismatch writes each vertex at the wrong address without any error being raised.
        Assert.Equal(48, SceneGpuVertex.Stride);
        Assert.Equal(48, Unsafe.SizeOf<SceneGpuVertex>());
    }

    [Fact]
    public void EveryAttributeSitsAtTheOffsetItsDocumentationClaims()
    {
        var vertex = new SceneGpuVertex(Vector3.Zero, Vector3.Zero, Vector4.Zero, Vector2.Zero);

        Assert.Equal(0, OffsetOf(vertex, vertex.Position));
        Assert.Equal(12, OffsetOf(vertex, vertex.Normal));
        Assert.Equal(24, OffsetOf(vertex, vertex.Color));
        Assert.Equal(40, OffsetOf(vertex, vertex.TexCoord));
    }

    [Fact]
    public void TheAttributesTogetherAccountForTheWholeStride()
    {
        // 12 + 12 + 16 + 8 = 48 with no padding. If a future field forced alignment padding, the
        // stride constant would have to change with it, and this is what says so.
        Assert.Equal(SceneGpuVertex.Stride,
            Unsafe.SizeOf<Vector3>() + Unsafe.SizeOf<Vector3>()
            + Unsafe.SizeOf<Vector4>() + Unsafe.SizeOf<Vector2>());
    }

    [Fact]
    public void EveryComponentIsStoredUnchanged()
    {
        // The type's own remark is that no source colour, index, influence or coincident vertex is
        // quantized or merged, so a value in is the same value out, including a negative and a
        // greater-than-one colour channel that a normalised format would clip.
        var vertex = new SceneGpuVertex(
            new Vector3(1.5f, -2.25f, 3.125f), new Vector3(0f, -1f, 0f),
            new Vector4(2f, -0.5f, 0.25f, 1f), new Vector2(7.875f, -0.125f));

        Assert.Equal(new Vector3(1.5f, -2.25f, 3.125f), vertex.Position);
        Assert.Equal(new Vector3(0f, -1f, 0f), vertex.Normal);
        Assert.Equal(new Vector4(2f, -0.5f, 0.25f, 1f), vertex.Color);
        Assert.Equal(new Vector2(7.875f, -0.125f), vertex.TexCoord);
    }

    [Fact]
    public void AZeroNormalSurvivesAsTheDocumentedUnlitSentinel()
    {
        // The constructor's documentation calls a zero normal the explicit undefined/unlit sentinel,
        // so it must not be normalised or replaced on the way in.
        Assert.Equal(Vector3.Zero,
            new SceneGpuVertex(Vector3.One, Vector3.Zero, Vector4.One, Vector2.Zero).Normal);
    }
}
