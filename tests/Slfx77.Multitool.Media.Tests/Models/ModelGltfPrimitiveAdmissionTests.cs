// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks typed primitive failures are available before image preparation without changing existing row APIs.</summary>
public sealed class ModelGltfPrimitiveAdmissionTests
{
    /// <summary>Recoverable missing directions are admitted with explicit degraded evidence before geometry application.</summary>
    [Fact]
    public void RecoverableZeroNormalIsSupportedWithMatchingDegradedEvidence()
    {
        var source = new ScenePrimitive("zero normal", Vertices(Vector3.Zero), [0, 1, 2]);
        var target = new SceneElementRef(SceneElementKind.Primitive, 4, 2);

        var geometry = ModelGltfGeometry.PlanDetailed(source, target, 1, TestContext.Current.CancellationToken);
        var primitive = ModelGltfPrimitives.PlanDetailed(source, target, 1, TestContext.Current.CancellationToken);

        Assert.True(geometry.IsSupported);
        Assert.True(primitive.IsSupported);
        Assert.Null(geometry.Limitation);
        Assert.Null(primitive.Limitation);
        Assert.Equal(geometry.Fidelity, primitive.Fidelity);
        Assert.Equal(ModelGltfGeometry.Plan(source, target, 1, TestContext.Current.CancellationToken),
            geometry.Fidelity);
        Assert.Equal(ModelGltfPrimitives.Plan(source, target, 1, TestContext.Current.CancellationToken),
            primitive.Fidelity);
        var normals = Assert.Single(primitive.Fidelity,
            row => row.Target == target && row.FeatureId == "geometry/normals");
        Assert.Equal(ModelFidelityOutcome.Degraded, normals.Outcome);
        Assert.Equal("geometry.zero-normals-reconstructed", normals.ReasonCode);
        Assert.Null(normals.Bounds);
        var applied = ModelGltfPrimitives.Apply(source, target, 1, TestContext.Current.CancellationToken);
        Assert.Equal(primitive.Fidelity, applied.Fidelity);
        Assert.All(applied.Primitive.Vertices, vertex => Assert.Equal(Vector3.UnitZ, vertex.Normal));
        Assert.All(source.Vertices, vertex => Assert.Equal(Vector3.Zero, vertex.Normal));
    }

    /// <summary>Referenced degenerate or canceling faces stay unsupported even when unused zero-normal slots also exist.</summary>
    /// <param name="kind">The independently constructed unrecoverable incident-triangle domain.</param>
    [Theory]
    [InlineData("degenerate")]
    [InlineData("opposing")]
    public void UnrecoverableZeroNormalsRemainUnsupported(string kind)
    {
        var vertices = Vertices(Vector3.Zero);
        int[] indices = [0, 1, 2];
        switch (kind)
        {
            case "degenerate": vertices[2] = vertices[2] with { Position = 2 * Vector3.UnitX }; break;
            case "opposing": indices = [0, 1, 2, 0, 2, 1]; break;
            default: throw new ArgumentOutOfRangeException(nameof(kind));
        }

        vertices = vertices.Append(new SceneVertex(Vector3.Zero, Vector3.Zero, Vector4.One, Vector2.One)).ToArray();
        var source = new ScenePrimitive("unrecoverable", vertices, indices);
        var target = new SceneElementRef(SceneElementKind.Primitive, 4, 2);
        var token = TestContext.Current.CancellationToken;

        var geometry = ModelGltfGeometry.PlanDetailed(source, target, 1, token);
        var primitive = ModelGltfPrimitives.PlanDetailed(source, target, 1, token);

        Assert.False(geometry.IsSupported);
        Assert.False(primitive.IsSupported);
        Assert.NotNull(geometry.Limitation);
        Assert.Equal(geometry.Limitation, primitive.Limitation);
        Assert.Equal(geometry.Fidelity, primitive.Fidelity);
        Assert.Contains(primitive.Fidelity, row => row.Target == target && row.FeatureId == "geometry/normals" &&
                                                   row.Outcome == ModelFidelityOutcome.Degraded);
        Assert.Throws<InvalidDataException>(() => ModelGltfPrimitives.Apply(source, target, 1, token));
        Assert.Equal(vertices, source.Vertices);
        Assert.Equal(indices, source.Indices);
    }

    /// <summary>
    ///     Rounded authored tangents are admitted with the same measured evidence and repaired domain used by composed
    ///     application.
    /// </summary>
    [Fact]
    public void RoundedTangentsAreSupportedWithMatchingMeasuredEvidence()
    {
        var values = Enumerable.Repeat(new Vector4(0.70703125f, 0.70703125f, 0, -1), 3).ToArray();
        var source = new ScenePrimitive("rounded tangents", Vertices(Vector3.UnitZ), [0, 1, 2],
            tangents: new SceneTangents(values));
        var target = new SceneElementRef(SceneElementKind.Primitive, 4, 2);
        var token = TestContext.Current.CancellationToken;

        var geometry = ModelGltfGeometry.PlanDetailed(source, target, 1, token);
        var primitive = ModelGltfPrimitives.PlanDetailed(source, target, 1, token);
        var applied = ModelGltfPrimitives.Apply(source, target, 1, token);

        Assert.True(geometry.IsSupported);
        Assert.True(primitive.IsSupported);
        Assert.Null(geometry.Limitation);
        Assert.Null(primitive.Limitation);
        Assert.Equal(geometry.Fidelity, primitive.Fidelity);
        Assert.Equal(primitive.Fidelity, applied.Fidelity);
        var row = Assert.Single(primitive.Fidelity,
            value => value.Target == target && value.FeatureId == "geometry/tangents");
        Assert.Equal(ModelFidelityOutcome.Approximated, row.Outcome);
        Assert.Equal("geometry.tangents-normalized", row.ReasonCode);
        Assert.True(row.Bounds!.IsWithinLimit);
        Assert.All(applied.Primitive.Tangents!.Values, value =>
        {
            Assert.InRange(Math.Abs(new Vector3(value.X, value.Y, value.Z).LengthSquared() - 1), 0, 0.0001f);
            Assert.Equal(-1, value.W);
        });
        Assert.Equal(values, source.Tangents!.Values);
    }

    /// <summary>
    ///     Unknown selected color interpretation blocks composed admission while valid geometry remains independently
    ///     supported.
    /// </summary>
    [Fact]
    public void UnknownPrimaryColorCannotHideBehindSupportedGeometry()
    {
        var stream = new SceneAttributeStream("color", "reader-primary", SceneAttributeDomain.Vertex,
            SceneAttributeComponentType.UInt8, 4, 3, Enumerable.Repeat((byte)128, 12).ToArray(), true,
            SceneColorSpace.Unknown, SceneValueProvenance.Unknown);
        var source = new ScenePrimitive("color", Vertices(Vector3.UnitZ), [0, 1, 2])
            { Attributes = [stream], PrimaryColorAttributeIndex = 0 };
        var target = new SceneElementRef(SceneElementKind.Primitive, 4, 2);

        var geometry = ModelGltfGeometry.PlanDetailed(source, target, 1, TestContext.Current.CancellationToken);
        var primitive = ModelGltfPrimitives.PlanDetailed(source, target, 1, TestContext.Current.CancellationToken);

        Assert.True(geometry.IsSupported);
        Assert.Null(geometry.Limitation);
        Assert.False(primitive.IsSupported);
        Assert.NotNull(primitive.Limitation);
        Assert.Contains("vertex-color", primitive.Limitation, StringComparison.Ordinal);
        Assert.Equal(ModelGltfPrimitives.Plan(source, target, 1, TestContext.Current.CancellationToken),
            primitive.Fidelity);
        var colors = ModelGltfVertexColors.Plan(source, 4, 2, TestContext.Current.CancellationToken);
        Assert.False(colors.IsSupported);
        Assert.Equal(geometry.Fidelity.Concat(colors.Fidelity), primitive.Fidelity);
        Assert.Same(stream, source.Attributes[0]);
        Assert.Throws<NotSupportedException>(() => ModelGltfPrimitives.Apply(source, target, 1,
            TestContext.Current.CancellationToken));
    }

    /// <summary>Creates a triangle with controlled normal direction and unchanged legacy color placeholders.</summary>
    /// <param name="normal">The direction being admitted independently of color interpretation.</param>
    /// <returns>A caller-owned vertex array.</returns>
    private static SceneVertex[] Vertices(Vector3 normal)
    {
        return
        [
            new(Vector3.Zero, normal, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, normal, Vector4.One, Vector2.UnitX),
            new(Vector3.UnitY, normal, Vector4.One, Vector2.UnitY)
        ];
    }
}
