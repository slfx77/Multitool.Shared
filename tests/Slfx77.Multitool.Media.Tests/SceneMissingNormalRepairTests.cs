// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Runtime.InteropServices;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks nonmutating missing-normal measurement shared by export admission and public normal preparation.</summary>
public sealed class SceneMissingNormalRepairTests
{
    /// <summary>Only absent directions follow effective winding; valid authored components stay outside the scratch result.</summary>
    /// <param name="reverseWinding">Whether the effective output triangles reverse the source front.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MissingDirectionsRespectWindingWithoutTouchingAuthoredValues(bool reverseWinding)
    {
        SceneVertex[] vertices =
        [
            Vertex(Vector3.Zero, Vector3.Zero), Vertex(Vector3.UnitX, new Vector3(-0f, 0f, 1.00002f)),
            Vertex(Vector3.UnitY, -Vector3.UnitZ)
        ];
        int[] indices = [0, 1, 2];
        var before = Bytes(vertices);
        var normals = Assert.IsType<Vector3[]>(SceneVertexNormals.ReconstructMissing(vertices, indices,
            reverseWinding, TestContext.Current.CancellationToken));
        Assert.Equal(reverseWinding ? -Vector3.UnitZ : Vector3.UnitZ, normals[0]);
        Assert.Equal(Vector3.Zero, normals[1]);
        Assert.Equal(Vector3.Zero, normals[2]);
        Assert.Equal(before, Bytes(vertices));
        int[] expectedIndices = [0, 1, 2];
        Assert.Equal(expectedIndices, indices);
    }

    /// <summary>The list and span entry points share the exact area-weighted recipe without welding coincident seams.</summary>
    [Fact]
    public void ReconstructionMatchesPublicRepairAcrossAreaWeightsAndSeams()
    {
        SceneVertex[] vertices =
        [
            Vertex(Vector3.Zero, Vector3.Zero), Vertex(new Vector3(2, 0, 0), Vector3.UnitZ),
            Vertex(new Vector3(0, 2, 0), Vector3.UnitZ), Vertex(Vector3.UnitZ, Vector3.UnitY),
            Vertex(Vector3.UnitX, Vector3.UnitY), Vertex(Vector3.Zero, Vector3.Zero)
        ];
        int[] indices = [0, 1, 2, 0, 3, 4, 5, 3, 4];
        var before = Bytes(vertices);
        var normals = Assert.IsType<Vector3[]>(SceneVertexNormals.ReconstructMissing(vertices, indices,
            false, TestContext.Current.CancellationToken));
        var repaired = vertices.ToArray();
        Assert.Equal(2,
            SceneVertexNormals.NormalizeAndRepair(repaired, indices, TestContext.Current.CancellationToken));
        Assert.Equal(repaired[0].Normal, normals[0]);
        Assert.Equal(repaired[5].Normal, normals[5]);
        Assert.InRange(Vector3.Distance(Vector3.Normalize(new Vector3(0, 1, 4)), normals[0]), 0, .000001f);
        Assert.Equal(Vector3.UnitY, normals[5]);
        Assert.NotEqual(normals[0], normals[5]);
        Assert.Equal(before, Bytes(vertices));
    }

    /// <summary>Double arithmetic preserves missing directions at both finite coordinate extremes.</summary>
    /// <param name="huge">Whether triangle differences would overflow Float32 rather than products underflowing it.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReconstructionSharesExtremeCoordinateBehavior(bool huge)
    {
        var maximum = huge ? float.MaxValue : float.Epsilon;
        var minimum = huge ? -maximum : 0;
        SceneVertex[] vertices =
        [
            Vertex(new Vector3(minimum, minimum, 0), Vector3.Zero),
            Vertex(new Vector3(maximum, minimum, 0), Vector3.Zero),
            Vertex(new Vector3(minimum, maximum, 0), Vector3.Zero)
        ];
        var before = Bytes(vertices);
        var normals = Assert.IsType<Vector3[]>(SceneVertexNormals.ReconstructMissing(vertices, [0, 1, 2],
            false, TestContext.Current.CancellationToken));
        Assert.All(normals, normal => Assert.Equal(Vector3.UnitZ, normal));
        Assert.Equal(before, Bytes(vertices));
    }

    /// <summary>Unresolved source geometry has no invented fallback direction and never changes source vertex bytes.</summary>
    /// <param name="kind">The missing or cancelling incident-area case.</param>
    [Theory]
    [InlineData("opposing")]
    [InlineData("degenerate")]
    [InlineData("unreferenced")]
    public void UnresolvedGeometryReturnsNoReconstruction(string kind)
    {
        SceneVertex[] vertices =
        [
            Vertex(Vector3.Zero, Vector3.Zero), Vertex(Vector3.UnitX, Vector3.UnitZ),
            Vertex(Vector3.UnitY, Vector3.UnitZ)
        ];
        int[] indices = kind switch
        {
            "opposing" => [0, 1, 2, 0, 2, 1],
            "degenerate" => [0, 1, 1],
            _ => []
        };
        var before = Bytes(vertices);
        Assert.Null(SceneVertexNormals.ReconstructMissing(vertices, indices, false,
            TestContext.Current.CancellationToken));
        Assert.Equal(before, Bytes(vertices));
    }

    /// <summary>Malformed domains are rejected even when no normal reconstruction is needed.</summary>
    /// <param name="kind">The malformed triangle or unreferenced source value.</param>
    [Theory]
    [InlineData("incomplete")]
    [InlineData("negative")]
    [InlineData("outside")]
    [InlineData("position")]
    [InlineData("normal")]
    public void ValidationDoesNotHideBehindCompleteAuthoredNormals(string kind)
    {
        SceneVertex[] vertices =
        [
            Vertex(Vector3.Zero, Vector3.UnitZ), Vertex(Vector3.UnitX, Vector3.UnitZ),
            Vertex(Vector3.UnitY, Vector3.UnitZ), Vertex(Vector3.One, Vector3.UnitZ)
        ];
        if (kind == "position")
        {
            vertices[3] = Vertex(new Vector3(float.NaN, 0, 0), Vector3.UnitZ);
        }

        if (kind == "normal")
        {
            vertices[3] = Vertex(Vector3.One, new Vector3(float.PositiveInfinity, 0, 0));
        }

        int[] indices = kind switch
        {
            "incomplete" => [0, 1],
            "negative" => [0, -1, 2],
            "outside" => [0, 1, 4],
            _ => [0, 1, 2]
        };
        var before = Bytes(vertices);
        Assert.Throws<InvalidDataException>(() => SceneVertexNormals.ReconstructMissing(vertices, indices,
            false, TestContext.Current.CancellationToken));
        Assert.Equal(before, Bytes(vertices));
    }

    /// <summary>Cancellation takes precedence over publishing a scratch reconstruction.</summary>
    [Fact]
    public void CancellationLeavesSourceBytesUnchanged()
    {
        SceneVertex[] vertices =
        [
            Vertex(Vector3.Zero, Vector3.Zero), Vertex(Vector3.UnitX, Vector3.UnitZ),
            Vertex(Vector3.UnitY, Vector3.UnitZ)
        ];
        var before = Bytes(vertices);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var error = Assert.Throws<OperationCanceledException>(() =>
            SceneVertexNormals.ReconstructMissing(vertices, [0, 1, 2], true, cancellation.Token));
        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.Equal(before, Bytes(vertices));
    }

    /// <summary>Creates source vertices with non-normal fields that detect any unintended replacement.</summary>
    /// <param name="position">Source position.</param>
    /// <param name="normal">Exact authored normal.</param>
    /// <returns>The source vertex.</returns>
    private static SceneVertex Vertex(Vector3 position, Vector3 normal)
    {
        return new SceneVertex(position, normal, new Vector4(.1f, .2f, .3f, .4f), new Vector2(.25f, .75f));
    }

    /// <summary>Captures complete source bits, including signed zero and unchanged auxiliary values.</summary>
    /// <param name="vertices">The caller-owned source array.</param>
    /// <returns>A complete byte snapshot.</returns>
    private static byte[] Bytes(SceneVertex[] vertices)
    {
        return MemoryMarshal.AsBytes(vertices.AsSpan()).ToArray();
    }
}
