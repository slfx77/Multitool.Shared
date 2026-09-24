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
    /// <summary>A missing normal direction produces an explicit unsupported flag through both geometry and composed admission.</summary>
    [Fact]
    public void ZeroNormalIsUnsupportedBeforeApplicationWithUnchangedEvidence()
    {
        var source = new ScenePrimitive("zero normal", Vertices(Vector3.Zero), [0, 1, 2]);
        var target = new SceneElementRef(SceneElementKind.Primitive, 4, 2);

        var geometry = ModelGltfGeometry.PlanDetailed(source, target, 1, TestContext.Current.CancellationToken);
        var primitive = ModelGltfPrimitives.PlanDetailed(source, target, 1, TestContext.Current.CancellationToken);

        Assert.False(geometry.IsSupported);
        Assert.False(primitive.IsSupported);
        Assert.NotNull(geometry.Limitation);
        Assert.Equal(geometry.Limitation, primitive.Limitation);
        Assert.Equal(geometry.Fidelity, primitive.Fidelity);
        Assert.Equal(ModelGltfGeometry.Plan(source, target, 1, TestContext.Current.CancellationToken), geometry.Fidelity);
        Assert.Equal(ModelGltfPrimitives.Plan(source, target, 1, TestContext.Current.CancellationToken), primitive.Fidelity);
        Assert.Contains(primitive.Fidelity, row => row.Target == target && row.FeatureId == "geometry/normals" &&
            row.Outcome == ModelFidelityOutcome.Degraded);
        Assert.All(source.Vertices, vertex => Assert.Equal(Vector3.Zero, vertex.Normal));
        Assert.Throws<InvalidDataException>(() => ModelGltfPrimitives.Apply(source, target, 1,
            TestContext.Current.CancellationToken));
    }

    /// <summary>Unknown selected color interpretation blocks composed admission while valid geometry remains independently supported.</summary>
    [Fact]
    public void UnknownPrimaryColorCannotHideBehindSupportedGeometry()
    {
        var stream = new SceneAttributeStream("color", "reader-primary", SceneAttributeDomain.Vertex,
            SceneAttributeComponentType.UInt8, 4, 3, Enumerable.Repeat((byte)128, 12).ToArray(), normalized: true,
            colorSpace: SceneColorSpace.Unknown, colorSpaceProvenance: SceneValueProvenance.Unknown);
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
        Assert.Equal(ModelGltfPrimitives.Plan(source, target, 1, TestContext.Current.CancellationToken), primitive.Fidelity);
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
    private static SceneVertex[] Vertices(Vector3 normal) =>
        [new(Vector3.Zero, normal, Vector4.One, Vector2.Zero), new(Vector3.UnitX, normal, Vector4.One, Vector2.UnitX),
            new(Vector3.UnitY, normal, Vector4.One, Vector2.UnitY)];
}
