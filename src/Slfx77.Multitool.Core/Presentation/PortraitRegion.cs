using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Core.Presentation;

/// <summary>An adapter-resolved face anchor and head-and-shoulders region in the composed actor's coordinates.</summary>
/// <remarks>The region does not resolve skeleton names, equipment, idle poses or source ownership.</remarks>
public sealed class PortraitRegion
{
    /// <summary>Retains a finite face anchor and immutable bounds without substituting their geometric center.</summary>
    /// <param name="faceAnchor">The adapter's resolved point to center in the portrait.</param>
    /// <param name="headAndShouldersBounds">The complete posed region to contain around the face.</param>
    /// <exception cref="ArgumentNullException">The region bounds are null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The face anchor is not finite.</exception>
    public PortraitRegion(Vector3 faceAnchor, Bounds3 headAndShouldersBounds)
    {
        CameraMath.RequireFinite(faceAnchor, nameof(faceAnchor));
        ArgumentNullException.ThrowIfNull(headAndShouldersBounds);
        FaceAnchor = faceAnchor;
        HeadAndShouldersBounds = headAndShouldersBounds;
    }

    /// <summary>Gets the explicit face point to place at the center of the image.</summary>
    public Vector3 FaceAnchor { get; }

    /// <summary>Gets the posed head-and-shoulders bounds supplied by the application adapter.</summary>
    public Bounds3 HeadAndShouldersBounds { get; }

    /// <summary>Measures indexed posed geometry belonging to explicitly resolved anatomical nodes.</summary>
    /// <param name="pose">A published pose borrowed only for this call; its document supplies exact node and skin identities.</param>
    /// <param name="faceAnchor">The adapter's face point in the same posed document coordinates.</param>
    /// <param name="regionNodeIndices">Exact joint nodes contributing to the region, plus any explicitly included rigid mesh nodes.
    /// Descendants are not inferred. Adapters resolve anatomy and attached equipment before calling.</param>
    /// <param name="cancellationToken">Cancellation checked while validating nodes and visiting indexed geometry.</param>
    /// <returns>The measured region with the supplied face point retained unchanged.</returns>
    /// <exception cref="ArgumentException">The face point is nonfinite, the node set is empty, or a node is outside the document.</exception>
    /// <exception cref="InvalidOperationException">No complete pose has been published.</exception>
    /// <exception cref="InvalidDataException">The selected scene has no indexed geometry belonging to the supplied nodes.</exception>
    /// <remarks>All positive skin influences participate, including slots beyond four. Coincident vertices and repeated mesh
    /// instances retain their own skin palettes and transforms. Unreferenced vertices and zero-weight joints do not enlarge
    /// the region. Time is O(nodes + indexed vertices × skin stride), with O(nodes) auxiliary storage.</remarks>
    public static PortraitRegion FromPose(ScenePoseWorkspace pose, Vector3 faceAnchor,
        IReadOnlyCollection<int> regionNodeIndices, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(pose);
        ArgumentNullException.ThrowIfNull(regionNodeIndices);
        cancellationToken.ThrowIfCancellationRequested();
        CameraMath.RequireFinite(faceAnchor, nameof(faceAnchor));
        if (!pose.HasPose) throw new InvalidOperationException("Portrait regions require a published pose.");
        if (regionNodeIndices.Count == 0) throw new ArgumentException("A portrait region requires explicit source nodes.", nameof(regionNodeIndices));
        var selected = new HashSet<int>();
        foreach (var node in regionNodeIndices)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if ((uint)node >= (uint)pose.Document.Nodes.Count)
                throw new ArgumentOutOfRangeException(nameof(regionNodeIndices));
            selected.Add(node);
        }

        var minimum = new Vector3(float.PositiveInfinity);
        var maximum = new Vector3(float.NegativeInfinity);
        var found = false;
        for (var instanceIndex = 0; instanceIndex < pose.Instances.Count; instanceIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var instance = pose.Instances[instanceIndex];
            var primitive = pose.Document.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex];
            var skin = instance.SkinIndex is { } skinIndex ? pose.Document.Skins[skinIndex] : null;
            if (skin is null && !selected.Contains(instance.NodeIndex)) continue;
            var positions = pose.GetWorldPositions(instanceIndex).Span;
            for (var index = 0; index < primitive.Indices.Count; index++)
            {
                if ((index & 1023) == 0) cancellationToken.ThrowIfCancellationRequested();
                var vertex = primitive.Indices[index];
                if (skin is not null && !HasSelectedInfluence(primitive.SkinInfluences!, skin, vertex, selected)) continue;
                minimum = Vector3.Min(minimum, positions[vertex]);
                maximum = Vector3.Max(maximum, positions[vertex]);
                found = true;
            }
        }
        cancellationToken.ThrowIfCancellationRequested();
        if (!found) throw new InvalidDataException("The selected portrait nodes have no indexed geometry in this scene.");
        return new PortraitRegion(faceAnchor, new Bounds3(minimum, maximum));
    }

    /// <summary>Tests the complete authored skin palette without pruning small positive contributions.</summary>
    /// <param name="influences">Validated vertex-major weights for this primitive.</param>
    /// <param name="skin">The exact instance's joint-node palette.</param>
    /// <param name="vertex">The indexed source vertex.</param>
    /// <param name="selected">Explicit anatomical node identities.</param>
    /// <returns>Whether a positive influence belongs to an included source node.</returns>
    private static bool HasSelectedInfluence(SceneSkinInfluences influences, SceneSkin skin, int vertex, HashSet<int> selected)
    {
        var offset = vertex * influences.InfluencesPerVertex;
        for (var slot = 0; slot < influences.InfluencesPerVertex; slot++)
            if (influences.Weights[offset + slot] > 0 &&
                selected.Contains(skin.JointNodeIndices[influences.JointIndices[offset + slot]])) return true;
        return false;
    }
}
