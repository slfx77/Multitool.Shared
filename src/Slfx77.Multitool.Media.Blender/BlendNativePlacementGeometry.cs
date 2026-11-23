// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Compares every vertex of one unskinned original placement against its prepared Blender hierarchy.</summary>
/// <remarks>
///     Position execution uses the existing conditional binary32 point profile. Normal execution uses the
///     existing conditional cofactor and scaled-normalization profile, with the actual importer's Float32 custom-normal
///     storage enclosed separately. These caller premises do not certify an arbitrary Blender render kernel or pixels.
///     Source and destination normal profiles normalize directions, so no raw skin-normal amplitude claim is made.
///     Tangents remain importer metadata. Queries take O(vertices) time and constant additional scratch storage.
/// </remarks>
internal static class BlendNativePlacementGeometry
{
    private const string NonfiniteBoundsMessage = "Rigid geometry has no finite complete displacement or normal bound.";

    /// <summary>Measures complete rigid geometry over the window without accepting any fidelity budget.</summary>
    /// <param name="window">The complete source/destination hierarchy for a common original phase interval.</param>
    /// <param name="nodeIndex">Original unskinned mesh placement identity.</param>
    /// <param name="primitiveIndex">Original primitive within that placement's mesh.</param>
    /// <param name="chargeWork">The complete-export owner's persistent counter, charged before each point and direction.</param>
    /// <param name="token">Cancels each vertex and publication; no partial result escapes.</param>
    /// <returns>All original vertex bounds under the declared arithmetic, independently of admission limits.</returns>
    /// <exception cref="ArgumentException">The placement does not identify complete unskinned hierarchy evidence.</exception>
    /// <exception cref="NotSupportedException">Geometry requires skinning, reconstructed normals, morphs or point remapping.</exception>
    internal static BlendNativeSkinGeometryWindow Enclose(BlendNativeHierarchyWindow window, int nodeIndex,
        int primitiveIndex, Action<int> chargeWork, CancellationToken token)
    {
        return EncloseCore(window, nodeIndex, primitiveIndex, chargeWork, double.PositiveInfinity,
            double.PositiveInfinity, out _, token)!;
    }

    /// <summary>Rejects after the first finite excessive bound; accepted results cover every original vertex and normal.</summary>
    /// <param name="window">The complete source/destination hierarchy for a common original phase interval.</param>
    /// <param name="nodeIndex">Original unskinned mesh placement identity.</param>
    /// <param name="primitiveIndex">Original primitive within that placement's mesh.</param>
    /// <param name="chargeWork">The complete-export owner's persistent counter, charged before each point and direction.</param>
    /// <param name="positionLimit">Finite nonnegative output-position allowance.</param>
    /// <param name="angleLimit">Finite normal-direction allowance from zero through 180 degrees.</param>
    /// <param name="token">Cancels each vertex and publication; no partial result escapes.</param>
    /// <returns>Complete maxima within both limits, or null with no partial evidence on rejection.</returns>
    /// <exception cref="ArgumentOutOfRangeException">An allowance is outside its finite domain.</exception>
    internal static BlendNativeSkinGeometryWindow? EncloseWithinBounds(BlendNativeHierarchyWindow window, int nodeIndex,
        int primitiveIndex, Action<int> chargeWork, double positionLimit, double angleLimit, CancellationToken token)
    {
        return EncloseWithinBounds(window, nodeIndex, primitiveIndex, chargeWork, positionLimit, angleLimit, out _,
            token);
    }

    /// <summary>Retains the existing first finite refusal without evaluating any additional vertex or normal.</summary>
    /// <param name="window">The exact original hierarchy window.</param>
    /// <param name="nodeIndex">Original placement.</param>
    /// <param name="primitiveIndex">Original primitive.</param>
    /// <param name="chargeWork">The unchanged persistent work owner.</param>
    /// <param name="positionLimit">The position allowance.</param>
    /// <param name="angleLimit">The normal allowance.</param>
    /// <param name="rejection">The already measured first refusal, or null on acceptance.</param>
    /// <param name="token">Cancels the same query work before publication.</param>
    /// <returns>Complete accepted maxima or null.</returns>
    internal static BlendNativeSkinGeometryWindow? EncloseWithinBounds(BlendNativeHierarchyWindow window, int nodeIndex,
        int primitiveIndex, Action<int> chargeWork, double positionLimit, double angleLimit,
        out BlendNativeGeometryRejection? rejection, CancellationToken token)
    {
        rejection = null;
        token.ThrowIfCancellationRequested();
        if (!double.IsFinite(positionLimit) || positionLimit < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(positionLimit));
        }

        if (!double.IsFinite(angleLimit) || angleLimit < 0 || angleLimit > 180)
        {
            throw new ArgumentOutOfRangeException(nameof(angleLimit));
        }

        return EncloseCore(window, nodeIndex, primitiveIndex, chargeWork, positionLimit, angleLimit, out rejection,
            token);
    }

    /// <summary>Shares exact ownership, arithmetic and work accounting between complete and bounded queries.</summary>
    private static BlendNativeSkinGeometryWindow? EncloseCore(BlendNativeHierarchyWindow window, int nodeIndex,
        int primitiveIndex, Action<int> chargeWork, double positionLimit, double angleLimit,
        out BlendNativeGeometryRejection? rejection, CancellationToken token)
    {
        rejection = null;
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(chargeWork);
        token.ThrowIfCancellationRequested();
        var source = window.Layout.Source;
        if ((uint)nodeIndex >= (uint)source.Nodes.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(nodeIndex));
        }

        if (!ReferenceEquals(window.SourcePose.Document, source) ||
            window.SourcePose.WorldMatrices.Count != source.Nodes.Count ||
            window.Hierarchy.Count != source.Nodes.Count ||
            !ReferenceEquals(window.Hierarchy[nodeIndex].SourceDocumentWorld,
                window.SourcePose.WorldMatrices[nodeIndex]))
        {
            throw new ArgumentException(
                "Rigid geometry requires exact original-source and node-world hierarchy evidence.", nameof(window));
        }

        var node = source.Nodes[nodeIndex];
        if (node.SkinIndex is not null || node.MeshIndex is not { } mesh)
        {
            throw new ArgumentException("Rigid geometry requires an unskinned mesh placement.", nameof(nodeIndex));
        }

        var primitives = source.Meshes[mesh].Primitives;
        if ((uint)primitiveIndex >= (uint)primitives.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(primitiveIndex));
        }

        var primitive = primitives[primitiveIndex];
        if (primitive.NormalMode != SceneNormalMode.Vertex || primitive.MorphTargets.Count != 0 ||
            primitive.PointIndices is not null || primitive.SkinInfluences is not null)
        {
            throw new NotSupportedException(
                "Rigid native comparison requires authored Vertex normals and unchanged unskinned positions without morphs or point remapping.");
        }

        var position = 0d;
        var angle = 0d;
        BlendNativePositionDiagnostic? positionDiagnostic = null;
        Span<B> storedNormal = stackalloc B[3];
        for (var vertexIndex = 0; vertexIndex < primitive.Vertices.Count; vertexIndex++)
        {
            token.ThrowIfCancellationRequested();
            chargeWork(1);
            token.ThrowIfCancellationRequested();
            var vertex = primitive.Vertices[vertexIndex];
            var point = SceneHierarchyPositionCertificate.Enclose(window.Hierarchy[nodeIndex],
                vertex.Position, window.Output, token);
            if (!double.IsFinite(point.MaximumEuclideanDisplacement))
            {
                throw new NotSupportedException(NonfiniteBoundsMessage);
            }

            token.ThrowIfCancellationRequested();
            if (point.MaximumEuclideanDisplacement > positionLimit)
            {
                rejection = new BlendNativeGeometryRejection(false, point.MaximumEuclideanDisplacement, positionLimit,
                    BlendNativePositionDiagnostic.FromRigid(vertexIndex, point));
                return null;
            }

            if (positionDiagnostic is null || point.MaximumEuclideanDisplacement > position)
            {
                positionDiagnostic = BlendNativePositionDiagnostic.FromRigid(vertexIndex, point);
            }

            position = Math.Max(position, point.MaximumEuclideanDisplacement);
            chargeWork(1);
            token.ThrowIfCancellationRequested();
            if (vertex.Normal == Vector3.Zero)
            {
                throw new NotSupportedException("A zero authored normal has no defined rigid angular reference.");
            }

            BlendStoredNormalBounds.Enclose(vertex.Normal, storedNormal, token);
            var direction = SceneDirectionTransportCertificate.EncloseWithStoredNormal(window.Hierarchy[nodeIndex],
                vertex.Normal, storedNormal, window.Output, cancellationToken: token);
            if (!double.IsFinite(direction.Normal.MaximumErrorDegrees))
            {
                throw new NotSupportedException(NonfiniteBoundsMessage);
            }

            token.ThrowIfCancellationRequested();
            if (direction.Normal.MaximumErrorDegrees > angleLimit)
            {
                rejection = new BlendNativeGeometryRejection(true, direction.Normal.MaximumErrorDegrees, angleLimit,
                    BlendNativePositionDiagnostic.FromRigid(vertexIndex, point));
                return null;
            }

            angle = Math.Max(angle, direction.Normal.MaximumErrorDegrees);
        }

        token.ThrowIfCancellationRequested();
        if (!double.IsFinite(position) || !double.IsFinite(angle))
        {
            throw new NotSupportedException(NonfiniteBoundsMessage);
        }

        return new BlendNativeSkinGeometryWindow(primitive.Vertices.Count, position, angle, 0, 0)
            { PositionDiagnostic = positionDiagnostic };
    }
}
