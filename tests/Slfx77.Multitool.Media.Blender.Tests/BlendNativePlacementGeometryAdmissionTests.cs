// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks early rigid-geometry rejection without substituting partial evidence for complete queries.</summary>
public sealed class BlendNativePlacementGeometryAdmissionTests
{
    /// <summary>Excessive positions and normals stop before the tail, while accepted queries retain complete maxima.</summary>
    /// <param name="rejectNormal">Visits the first direction before rejecting instead of stopping after its position.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BoundedQueryRejectsBeforeTailAndAcceptedQueryMatchesComplete(bool rejectNormal)
    {
        var token = TestContext.Current.CancellationToken;
        var window = Window();
        var charged = 0;
        var complete = BlendNativePlacementGeometry.Enclose(window, 0, 0, count => charged += count, token);
        Assert.Equal(6, charged);
        Assert.Equal(3, complete.VertexCount);
        Assert.True(complete.MaximumPositionError > 0);
        Assert.True(complete.MaximumNormalErrorDegrees > 0);
        Assert.Equal(2, complete.PositionDiagnostic?.Vertex);
        charged = 0;
        var accepted = Assert.IsType<BlendNativeSkinGeometryWindow>(BlendNativePlacementGeometry.EncloseWithinBounds(
            window, 0, 0, count => charged += count, complete.MaximumPositionError, complete.MaximumNormalErrorDegrees,
            token));
        Assert.Equal(6, charged);
        Assert.Equal(complete.VertexCount, accepted.VertexCount);
        Assert.Equal(complete.MaximumPositionError, accepted.MaximumPositionError);
        Assert.Equal(complete.MaximumNormalErrorDegrees, accepted.MaximumNormalErrorDegrees);
        Assert.Equal(complete.MaximumRawNormalLengthChange, accepted.MaximumRawNormalLengthChange);
        Assert.Equal(complete.UndefinedZeroNormalCount, accepted.UndefinedZeroNormalCount);
        Assert.Equal(complete.PositionDiagnostic?.Vertex, accepted.PositionDiagnostic?.Vertex);

        var firstPoint = window.Layout.Source.Meshes[0].Primitives[0].Vertices[0].Position;
        var firstPosition =
            SceneHierarchyPositionCertificate.Enclose(window.Hierarchy[0], firstPoint, window.Output, token);
        Assert.True(firstPosition.MaximumEuclideanDisplacement > 0);
        var limit = rejectNormal ? 2 : 1;
        var tailFailure = new InvalidDataException("A rejected query visited the primitive tail.");

        // Fail if a refused query attempts any work after its first excessive point or normal.
        // <summary>Accumulates charged work and throws the sentinel failure when a rejected query visits beyond the permitted prefix.</summary>
        // <param name="count">Additional work units charged by the geometry query.</param>
        void Charge(int count)
        {
            charged += count;
            if (charged > limit)
            {
                throw tailFailure;
            }
        }

        charged = 0;
        Assert.Null(BlendNativePlacementGeometry.EncloseWithinBounds(window, 0, 0, Charge,
            rejectNormal ? double.MaxValue : firstPosition.MaximumEuclideanDisplacement / 2,
            rejectNormal ? complete.MaximumNormalErrorDegrees / 2 : 180, out var rejection, token));
        Assert.Equal(limit, charged);
        var refused = Assert.IsType<BlendNativeGeometryRejection>(rejection);
        Assert.Equal(rejectNormal, refused.IsNormal);
        Assert.Equal(0, refused.Position.Vertex);
        Assert.True(double.IsFinite(refused.Bound) && refused.Bound > refused.Limit);
        charged = 0;
        Assert.Same(tailFailure,
            Record.Exception(() => BlendNativePlacementGeometry.Enclose(window, 0, 0, Charge, token)));
    }

    /// <summary>Creates three original points under an exactly representable root with a nonzero native rounding allowance.</summary>
    private static BlendNativeHierarchyWindow Window()
    {
        var token = TestContext.Current.CancellationToken;
        var normal = Vector3.Normalize(new Vector3(2, 1, .5f));
        SceneVertex[] vertices =
        [
            new(new Vector3(1, 2, 3), normal, Vector4.One, Vector2.Zero),
            new(new Vector3(100, 200, 300), normal, Vector4.One, Vector2.Zero),
            new(new Vector3(1000, 2000, 3000), normal, Vector4.One, Vector2.Zero)
        ];
        var source = new ModelDocument("fixture", "rigid admission", [new SceneDefinition("scene", [0])],
            [new SceneNode("mesh", Matrix4x4.Identity, meshIndex: 0)],
            [new SceneMesh("mesh", [new ScenePrimitive("triangle", vertices, [0, 1, 2])])],
            units: new SceneUnits(1, SceneValueProvenance.Authored), sourceBasis: BlendTestScenes.ZUp);
        var layout = BlendNativeHierarchyLayout.Create(source, [0], token);
        var owner = BlendNativeHierarchyPreparation.Create(ScenePoseEvaluator.CreateSourceSpace(source, token),
            layout, new BlendGrannySrtPreparation(), 2, token);
        return owner.PreparePhase(null, token).Enclose(0, 0, token);
    }
}
