using System.Numerics;
using System.Runtime.InteropServices;
using SharpGLTF.Memory;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks the extracted smoother against real glTF accessor bytes, primitive boundaries and cancellation.</summary>
public sealed class GltfNormalSmootherTests
{
    private static readonly double[] ZeroBounds = [0, 0, 0];

    /// <summary>Every split vertex contributes once while authored UVs, positions and indices remain intact.</summary>
    [Fact]
    public void CoincidentVerticesPreserveUvSplitsAndDuplicateWeights()
    {
        var model = ModelRoot.CreateModel();
        var primitive = AddPrimitive(model, model.CreateMesh(),
            [Vector3.Zero, Vector3.Zero, Vector3.Zero, Vector3.UnitX],
            [Vector3.UnitX, Vector3.UnitY, Vector3.UnitY, Vector3.UnitZ]);
        Vector2[] uvs = [Vector2.Zero, Vector2.UnitX, Vector2.UnitY, Vector2.One];
        primitive.SetVertexAccessor("TEXCOORD_0", Attribute(model, uvs, DimensionType.VEC2));
        ushort[] indices = [0, 1, 3, 2, 1, 3];
        var indexAccessor = model.CreateAccessor();
        indexAccessor.SetIndexData(model.UseBufferView(MemoryMarshal.AsBytes(indices.AsSpan()).ToArray(),
            target: BufferMode.ELEMENT_ARRAY_BUFFER), 0, indices.Length, IndexEncodingType.UNSIGNED_SHORT);
        primitive.SetIndexAccessor(indexAccessor);
        var positionBytes = Bytes(primitive.GetVertexAccessor("POSITION"));
        var uvBytes = Bytes(primitive.GetVertexAccessor("TEXCOORD_0"));
        var indexBytes = Bytes(indexAccessor);

        GltfNormalSmoother.SmoothNormals(model, TestContext.Current.CancellationToken);

        var normals = primitive.GetVertexAccessor("NORMAL").AsVector3Array();
        var expected = Vector3.Normalize(new Vector3(1, 2, 0));
        for (var index = 0; index < 3; index++)
        {
            Near(expected, normals[index]);
        }

        Assert.Equal(Vector3.UnitZ, normals[3]);
        Assert.Equal(4, primitive.GetVertexAccessor("POSITION").Count);
        Assert.Equal(positionBytes, Bytes(primitive.GetVertexAccessor("POSITION")));
        Assert.Equal(uvBytes, Bytes(primitive.GetVertexAccessor("TEXCOORD_0")));
        Assert.Equal(indexBytes, Bytes(indexAccessor));
        Assert.Equal(uvs, primitive.GetVertexAccessor("TEXCOORD_0").AsVector2Array());
        var bounds = primitive.GetVertexAccessor("NORMAL").Bounds;
        Assert.Equal(ZeroBounds, bounds.Min);
        Assert.Equal(new double[] { expected.X, expected.Y, 1 }, bounds.Max);
    }

    /// <summary>Opposite normals and the inclusive cancellation-length threshold keep their exact authored bytes.</summary>
    [Fact]
    public void OppositeAndThresholdNormalsRemainUnchanged()
    {
        var model = ModelRoot.CreateModel();
        var primitive = AddPrimitive(model, model.CreateMesh(),
            [Vector3.Zero, Vector3.Zero, Vector3.UnitX, Vector3.UnitX],
            [Vector3.UnitZ, -Vector3.UnitZ, Vector3.Zero, new Vector3(0.001f, 0, 0)]);
        var before = Bytes(primitive.GetVertexAccessor("NORMAL"));

        GltfNormalSmoother.SmoothNormals(model, TestContext.Current.CancellationToken);

        Assert.Equal(before, Bytes(primitive.GetVertexAccessor("NORMAL")));
    }

    /// <summary>Half-quantum midpoints round to even, and positions across the next boundary stay separate.</summary>
    [Fact]
    public void PositionGroupingRetains1024QuantizationAndMidpointRule()
    {
        var model = ModelRoot.CreateModel();
        var primitive = AddPrimitive(model, model.CreateMesh(),
            [Vector3.Zero, new Vector3(0.5f / 1024, 0, 0), new Vector3(0.75f / 1024, 0, 0)],
            [Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ]);

        GltfNormalSmoother.SmoothNormals(model, TestContext.Current.CancellationToken);

        var normals = primitive.GetVertexAccessor("NORMAL").AsVector3Array();
        var expected = Vector3.Normalize(new Vector3(1, 1, 0));
        Near(expected, normals[0]);
        Near(expected, normals[1]);
        Assert.Equal(Vector3.UnitZ, normals[2]);
    }

    /// <summary>One primitive's coincident vertices cannot smooth normals belonging to a neighboring primitive.</summary>
    [Fact]
    public void SmoothingGroupsNeverCrossPrimitiveBoundaries()
    {
        var model = ModelRoot.CreateModel();
        var mesh = model.CreateMesh();
        var first = AddPrimitive(model, mesh, [Vector3.Zero, Vector3.Zero], [Vector3.UnitX, Vector3.UnitY]);
        var second = AddPrimitive(model, mesh, [Vector3.Zero, Vector3.Zero], [Vector3.UnitZ, Vector3.UnitZ]);

        GltfNormalSmoother.SmoothNormals(model, TestContext.Current.CancellationToken);

        var expected = Vector3.Normalize(new Vector3(1, 1, 0));
        Assert.All(first.GetVertexAccessor("NORMAL").AsVector3Array(), normal => Near(expected, normal));
        Assert.All(second.GetVertexAccessor("NORMAL").AsVector3Array(), normal => Assert.Equal(Vector3.UnitZ, normal));
    }

    /// <summary>Cancellation is observed before either an empty graph or writable accessor bytes can be processed.</summary>
    [Fact]
    public void PreCancellationPreservesAllNormalBytes()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var model = ModelRoot.CreateModel();
        var emptyError =
            Assert.Throws<OperationCanceledException>(() =>
                GltfNormalSmoother.SmoothNormals(model, cancellation.Token));
        Assert.Equal(cancellation.Token, emptyError.CancellationToken);
        var primitive = AddPrimitive(model, model.CreateMesh(), [Vector3.Zero, Vector3.Zero],
            [Vector3.UnitX, Vector3.UnitY]);
        var before = Bytes(primitive.GetVertexAccessor("NORMAL"));

        var error = Assert.Throws<OperationCanceledException>(() =>
            GltfNormalSmoother.SmoothNormals(model, cancellation.Token));

        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.Equal(before, Bytes(primitive.GetVertexAccessor("NORMAL")));
    }

    /// <summary>Creates independent float accessors without passing through the Shared scene builder or smoother.</summary>
    /// <param name="model">Owner of the accessor buffers.</param>
    /// <param name="mesh">Owner of the new primitive.</param>
    /// <param name="positions">Authored coordinates.</param>
    /// <param name="normals">Authored directions.</param>
    /// <returns>The primitive retaining those exact authored accessor bytes.</returns>
    private static MeshPrimitive AddPrimitive(ModelRoot model, Mesh mesh, Vector3[] positions, Vector3[] normals)
    {
        var primitive = mesh.CreatePrimitive();
        primitive.SetVertexAccessor("POSITION", Attribute(model, positions, DimensionType.VEC3));
        primitive.SetVertexAccessor("NORMAL", Attribute(model, normals, DimensionType.VEC3));
        return primitive;
    }

    /// <summary>Copies a vector array into a writable float accessor with independent source-buffer ownership.</summary>
    /// <typeparam name="T">A packed vector type matching the selected dimensions.</typeparam>
    /// <param name="model">Owner of the accessor.</param>
    /// <param name="values">Exact authored values.</param>
    /// <param name="dimensions">Number of float components in each vector.</param>
    /// <returns>The created accessor.</returns>
    private static Accessor Attribute<T>(ModelRoot model, T[] values, DimensionType dimensions) where T : unmanaged
    {
        var accessor = model.CreateAccessor();
        var bytes = MemoryMarshal.AsBytes(values.AsSpan()).ToArray();
        accessor.SetVertexData(model.UseBufferView(bytes, target: BufferMode.ARRAY_BUFFER), 0, values.Length,
            new AttributeFormat(dimensions, EncodingType.FLOAT, false));
        return accessor;
    }

    /// <summary>Snapshots the complete independently owned buffer behind one fixture accessor.</summary>
    /// <param name="accessor">Accessor whose fixture uses a separate buffer view.</param>
    /// <returns>An owned byte copy.</returns>
    private static byte[] Bytes(Accessor accessor)
    {
        return accessor.SourceBufferView.Content.ToArray();
    }

    /// <summary>Checks the expected unit direction to a tolerance tighter than glTF's normal admission tolerance.</summary>
    /// <param name="expected">Independently calculated direction.</param>
    /// <param name="actual">Mutated accessor value.</param>
    private static void Near(Vector3 expected, Vector3 actual)
    {
        Assert.InRange(Vector3.Distance(expected, actual), 0, 0.000001f);
    }
}
