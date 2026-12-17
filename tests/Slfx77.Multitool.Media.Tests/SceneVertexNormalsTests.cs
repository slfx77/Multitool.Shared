using System.Numerics;
using System.Runtime.InteropServices;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks explicit normal repair, seam identity, numeric extremes and publication without partial mutations.</summary>
public sealed class SceneVertexNormalsTests
{
    /// <summary>A missing triangle normal follows authored winding and leaves unrelated vertex fields untouched.</summary>
    [Fact]
    public void ZeroNormalUsesItsIncidentTriangle()
    {
        SceneVertex[] vertices =
        [
            Vertex(Vector3.Zero, Vector3.Zero), Vertex(Vector3.UnitX, Vector3.UnitZ),
            Vertex(Vector3.UnitY, Vector3.UnitZ)
        ];
        var original = vertices.ToArray();
        Assert.Equal(1,
            SceneVertexNormals.NormalizeAndRepair(vertices, [0, 1, 2], TestContext.Current.CancellationToken));
        Assert.Equal(Vector3.UnitZ, vertices[0].Normal);
        Assert.Equal(original[1], vertices[1]);
        Assert.Equal(original[2], vertices[2]);
        Assert.Equal(original[0] with { Normal = Vector3.UnitZ }, vertices[0]);
    }

    /// <summary>Unequal triangle areas contribute unequal weights; face normals are not averaged after per-face normalization.</summary>
    [Fact]
    public void IncidentTrianglesUseAreaWeights()
    {
        SceneVertex[] vertices =
        [
            Vertex(Vector3.Zero, Vector3.Zero), Vertex(new Vector3(2, 0, 0), Vector3.UnitZ),
            Vertex(new Vector3(0, 2, 0), Vector3.UnitZ), Vertex(Vector3.UnitZ, Vector3.UnitY),
            Vertex(Vector3.UnitX, Vector3.UnitY)
        ];
        Assert.Equal(1,
            SceneVertexNormals.NormalizeAndRepair(vertices, [0, 1, 2, 0, 3, 4], TestContext.Current.CancellationToken));
        Near(Vector3.Normalize(new Vector3(0, 1, 4)), vertices[0].Normal);
    }

    /// <summary>Coincident render vertices on different faces receive independent normals and preserve the hard seam.</summary>
    [Fact]
    public void CoincidentPositionsAreNotWeldedAcrossSeams()
    {
        SceneVertex[] vertices =
        [
            Vertex(Vector3.Zero, Vector3.Zero), Vertex(Vector3.UnitX, Vector3.UnitZ),
            Vertex(Vector3.UnitY, Vector3.UnitZ),
            Vertex(Vector3.Zero, Vector3.Zero), Vertex(Vector3.UnitZ, Vector3.UnitY),
            Vertex(Vector3.UnitX, Vector3.UnitY)
        ];
        Assert.Equal(2,
            SceneVertexNormals.NormalizeAndRepair(vertices, [0, 1, 2, 3, 4, 5], TestContext.Current.CancellationToken));
        Assert.Equal(Vector3.UnitZ, vertices[0].Normal);
        Assert.Equal(Vector3.UnitY, vertices[3].Normal);
        Assert.Equal(vertices[0].Position, vertices[3].Position);
    }

    /// <summary>Already admitted normals, including signed zero and tolerance-edge length differences, remain byte-identical.</summary>
    [Fact]
    public void ValidUnitNormalsRemainByteIdentical()
    {
        SceneVertex[] vertices =
        [
            Vertex(Vector3.Zero, new Vector3(-0f, 0f, 1f)),
            Vertex(Vector3.UnitX, new Vector3(1.00002f, 0, 0)),
            Vertex(Vector3.UnitY, -Vector3.UnitZ)
        ];
        var before = Bytes(vertices);
        Assert.Equal(0,
            SceneVertexNormals.NormalizeAndRepair(vertices, [0, 1, 2], TestContext.Current.CancellationToken));
        Assert.Equal(before, Bytes(vertices));
    }

    /// <summary>
    ///     Finite very large and very small nonzero directions are normalized without treating squared-length overflow or
    ///     underflow as missing art.
    /// </summary>
    /// <param name="magnitude">The common finite component magnitude.</param>
    [Theory]
    [InlineData(float.MaxValue)]
    [InlineData(float.Epsilon)]
    [InlineData(1e-30f)]
    [InlineData(2f)]
    public void NonzeroDirectionsNormalizeRobustly(float magnitude)
    {
        SceneVertex[] vertices = [Vertex(Vector3.Zero, new Vector3(magnitude, magnitude, -magnitude))];
        Assert.Equal(0, SceneVertexNormals.NormalizeAndRepair(vertices, [], TestContext.Current.CancellationToken));
        Near(Vector3.Normalize(new Vector3(1, 1, -1)), vertices[0].Normal);
    }

    /// <summary>
    ///     Double subtraction and area calculations preserve triangles whose Float32 differences overflow or whose
    ///     products underflow.
    /// </summary>
    /// <param name="huge">Whether the fixture spans both signs of the maximum finite coordinate or one minimum subnormal step.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExtremeFiniteTrianglesRepairWithoutOverflowOrUnderflow(bool huge)
    {
        var magnitude = huge ? float.MaxValue : float.Epsilon;
        var minimum = huge ? -magnitude : 0f;
        SceneVertex[] vertices =
        [
            Vertex(new Vector3(minimum, minimum, 0), Vector3.Zero),
            Vertex(new Vector3(magnitude, minimum, 0), Vector3.Zero),
            Vertex(new Vector3(minimum, magnitude, 0), Vector3.Zero)
        ];
        Assert.Equal(3,
            SceneVertexNormals.NormalizeAndRepair(vertices, [0, 1, 2], TestContext.Current.CancellationToken));
        Assert.All(vertices, vertex => Assert.Equal(Vector3.UnitZ, vertex.Normal));
    }

    /// <summary>Opposing, degenerate, and absent incident areas fail without publishing earlier normalization work.</summary>
    /// <param name="kind">The unresolved geometric case.</param>
    [Theory]
    [InlineData("opposing")]
    [InlineData("degenerate")]
    [InlineData("unreferenced")]
    public void UnresolvedZeroNormalsDoNotInventADirection(string kind)
    {
        SceneVertex[] vertices =
        [
            Vertex(Vector3.Zero, Vector3.Zero), Vertex(Vector3.UnitX, 2 * Vector3.UnitZ),
            Vertex(Vector3.UnitY, Vector3.UnitZ)
        ];
        int[] indices = kind switch
        {
            "opposing" => [0, 1, 2, 0, 2, 1],
            "degenerate" => [0, 1, 1],
            _ => []
        };
        var before = Bytes(vertices);
        Assert.Throws<InvalidDataException>(() =>
            SceneVertexNormals.NormalizeAndRepair(vertices, indices, TestContext.Current.CancellationToken));
        Assert.Equal(before, Bytes(vertices));
    }

    /// <summary>Invalid triples and index references are rejected even when all normal directions could be normalized.</summary>
    /// <param name="kind">The malformed index case.</param>
    [Theory]
    [InlineData("incomplete")]
    [InlineData("negative")]
    [InlineData("outside")]
    public void InvalidIndicesDoNotPartiallyNormalizeVertices(string kind)
    {
        SceneVertex[] vertices =
        [
            Vertex(Vector3.Zero, 2 * Vector3.UnitZ), Vertex(Vector3.UnitX, Vector3.UnitZ),
            Vertex(Vector3.UnitY, Vector3.UnitZ)
        ];
        int[] indices = kind switch
        {
            "incomplete" => [0, 1],
            "negative" => [0, -1, 2],
            _ => [0, 1, 3]
        };
        var before = Bytes(vertices);
        Assert.Throws<InvalidDataException>(() =>
            SceneVertexNormals.NormalizeAndRepair(vertices, indices, TestContext.Current.CancellationToken));
        Assert.Equal(before, Bytes(vertices));
    }

    /// <summary>All input positions and directions must be finite, including vertices not addressed by a triangle.</summary>
    /// <param name="position">Whether the invalid component occurs in position or normal data.</param>
    /// <param name="value">The nonfinite component.</param>
    [Theory]
    [InlineData(false, float.NaN)]
    [InlineData(true, float.NaN)]
    [InlineData(false, float.PositiveInfinity)]
    [InlineData(true, float.NegativeInfinity)]
    public void NonfiniteInputsFailBeforePublication(bool position, float value)
    {
        var bad = position
            ? Vertex(new Vector3(value, 0, 0), Vector3.UnitZ)
            : Vertex(Vector3.Zero, new Vector3(0, value, 0));
        SceneVertex[] vertices = [Vertex(Vector3.Zero, 2 * Vector3.UnitZ), bad];
        var before = Bytes(vertices);
        Assert.Throws<InvalidDataException>(() =>
            SceneVertexNormals.NormalizeAndRepair(vertices, [], TestContext.Current.CancellationToken));
        Assert.Equal(before, Bytes(vertices));
    }

    /// <summary>Pre-cancellation leaves caller-owned vertex bytes untouched, including otherwise repairable normals.</summary>
    [Fact]
    public void CancellationDoesNotPublishChanges()
    {
        SceneVertex[] vertices =
        [
            Vertex(Vector3.Zero, Vector3.Zero), Vertex(Vector3.UnitX, 2 * Vector3.UnitZ),
            Vertex(Vector3.UnitY, Vector3.UnitZ)
        ];
        var before = Bytes(vertices);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var error = Assert.Throws<OperationCanceledException>(() =>
            SceneVertexNormals.NormalizeAndRepair(vertices, [0, 1, 2], cancellation.Token));
        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.Equal(before, Bytes(vertices));
    }

    /// <summary>Creates a source vertex whose non-normal fields detect unintended replacement or clearing.</summary>
    /// <param name="position">The source coordinate.</param>
    /// <param name="normal">The source direction.</param>
    /// <returns>The prepared vertex.</returns>
    private static SceneVertex Vertex(Vector3 position, Vector3 normal)
    {
        return new SceneVertex(position, normal, new Vector4(.1f, .2f, .3f, .4f), new Vector2(.25f, .75f));
    }

    /// <summary>Copies the complete source bytes to check signed-zero preservation and failure atomicity.</summary>
    /// <param name="vertices">The source vertex array.</param>
    /// <returns>The owned byte snapshot.</returns>
    private static byte[] Bytes(SceneVertex[] vertices)
    {
        return MemoryMarshal.AsBytes(vertices.AsSpan()).ToArray();
    }

    /// <summary>Checks both the expected direction and the exact tolerance required by Shared scene validation.</summary>
    /// <param name="expected">The independently derived unit direction.</param>
    /// <param name="actual">The prepared normal.</param>
    private static void Near(Vector3 expected, Vector3 actual)
    {
        Assert.InRange(Vector3.Distance(expected, actual), 0, 0.000001f);
        Assert.InRange(MathF.Abs(actual.LengthSquared() - 1), 0, 0.0001f);
    }
}
