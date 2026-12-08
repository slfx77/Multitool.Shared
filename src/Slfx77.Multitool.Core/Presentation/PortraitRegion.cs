using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Core.Presentation;

/// <summary>An adapter-resolved face anchor and head-and-shoulders region in the composed actor's coordinates.</summary>
/// <remarks>The region does not resolve skeleton names, equipment, idle poses or source ownership.</remarks>
public sealed class PortraitRegion
{
    private readonly Vector3[]? _framingCorners;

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

    /// <summary>Retains eight privately owned oriented corners without retaining any borrowed pose memory.</summary>
    /// <param name="faceAnchor">The resolved face point in document coordinates.</param>
    /// <param name="bounds">The complete region's world-axis bounds.</param>
    /// <param name="framingCorners">Eight newly allocated corners owned exclusively by this region.</param>
    internal PortraitRegion(Vector3 faceAnchor, Bounds3 bounds, Vector3[] framingCorners)
        : this(faceAnchor, bounds)
    {
        _framingCorners = framingCorners;
    }

    /// <summary>Gets the explicit face point to place at the center of the image.</summary>
    public Vector3 FaceAnchor { get; }

    /// <summary>Gets the posed head-and-shoulders bounds supplied by the application adapter.</summary>
    public Bounds3 HeadAndShouldersBounds { get; }

    /// <summary>Measures indexed posed geometry belonging to explicitly resolved anatomical nodes.</summary>
    /// <param name="pose">A published pose borrowed only for this call; its document supplies exact node and skin identities.</param>
    /// <param name="faceAnchor">The adapter's face point in the same posed document coordinates.</param>
    /// <param name="regionNodeIndices">
    ///     Exact joint nodes contributing to the region, plus any explicitly included rigid mesh nodes.
    ///     Descendants are not inferred. Adapters resolve anatomy and attached equipment before calling.
    /// </param>
    /// <param name="cancellationToken">Cancellation checked while validating nodes and visiting indexed geometry.</param>
    /// <returns>The measured region with the supplied face point retained unchanged.</returns>
    /// <exception cref="ArgumentException">
    ///     The face point is nonfinite, the node set is empty, or a node is outside the
    ///     document.
    /// </exception>
    /// <exception cref="InvalidOperationException">No complete pose has been published.</exception>
    /// <exception cref="InvalidDataException">The selected scene has no indexed geometry belonging to the supplied nodes.</exception>
    /// <remarks>
    ///     All positive skin influences participate, including slots beyond four. Coincident vertices and repeated mesh
    ///     instances retain their own skin palettes and transforms. Unreferenced vertices and zero-weight joints do not
    ///     enlarge
    ///     the region. Time is O(nodes + indexed vertices × skin stride), with O(nodes) auxiliary storage.
    /// </remarks>
    public static PortraitRegion FromPose(ScenePoseWorkspace pose, Vector3 faceAnchor,
        IReadOnlyCollection<int> regionNodeIndices, CancellationToken cancellationToken = default)
    {
        return Measure(pose, faceAnchor, regionNodeIndices, null, Vector3.Zero, double.NegativeInfinity,
            cancellationToken);
    }

    /// <summary>Measures indexed posed geometry directly in the default shallow character portrait orientation.</summary>
    /// <param name="pose">A published pose borrowed only during this call.</param>
    /// <param name="faceAnchor">The adapter's face point in posed document coordinates.</param>
    /// <param name="regionNodeIndices">Exact anatomical joint and rigid mesh nodes; descendants are not inferred.</param>
    /// <param name="facing">Nonzero actor-facing direction, matching the subsequent portrait frame.</param>
    /// <param name="up">Nonparallel actor-up reference, matching the subsequent portrait frame.</param>
    /// <param name="cancellationToken">Cancellation checked during admission and the complete indexed-geometry scan.</param>
    /// <returns>An immutable region retaining world bounds and eight oriented framing corners.</returns>
    /// <exception cref="ArgumentException">An input node, face point or orientation is invalid.</exception>
    /// <exception cref="InvalidOperationException">The pose has not been published.</exception>
    /// <exception cref="InvalidDataException">No indexed geometry belongs to the supplied nodes.</exception>
    /// <exception cref="ArithmeticException">The oriented corners cannot be represented in finite document coordinates.</exception>
    /// <remarks>
    ///     The crop fits actual indexed geometry in this orientation instead of projecting a world-axis box.
    ///     All positive skin influences participate. Only eight owned corners are retained; no source positions are borrowed
    ///     after return. A different subsequent framing orientation remains conservative but may produce a larger crop.
    ///     Time is O(nodes + indexed vertices × skin stride), with O(nodes) auxiliary storage.
    /// </remarks>
    public static PortraitRegion FromPose(ScenePoseWorkspace pose, Vector3 faceAnchor,
        IReadOnlyCollection<int> regionNodeIndices, Vector3 facing, Vector3 up,
        CancellationToken cancellationToken = default)
    {
        return FromPose(pose, faceAnchor, regionNodeIndices, facing, up,
            PortraitFramingOrientation.CharacterFacingRight, cancellationToken);
    }

    /// <summary>Measures indexed posed geometry in the explicit orientation used by the subsequent portrait camera.</summary>
    /// <param name="pose">A published pose borrowed only during this call.</param>
    /// <param name="faceAnchor">The adapter's face or object anchor in posed document coordinates.</param>
    /// <param name="regionNodeIndices">Exact joint and rigid mesh nodes; descendants are not inferred.</param>
    /// <param name="facing">Nonzero subject-facing direction, matching the subsequent portrait frame.</param>
    /// <param name="up">Nonparallel subject-up reference, matching the subsequent portrait frame.</param>
    /// <param name="orientation">Explicit character or object camera recipe; anatomy availability does not select it.</param>
    /// <param name="cancellationToken">Cancellation checked during admission and the complete indexed-geometry scan.</param>
    /// <returns>An immutable region retaining world bounds and eight oriented framing corners.</returns>
    /// <exception cref="ArgumentException">An input node, anchor, axes or orientation is invalid.</exception>
    /// <exception cref="InvalidOperationException">The pose has not been published.</exception>
    /// <exception cref="InvalidDataException">No indexed geometry belongs to the supplied nodes.</exception>
    /// <exception cref="ArithmeticException">The oriented corners cannot be represented in finite document coordinates.</exception>
    /// <remarks>
    ///     All positive skin influences participate. The region owns its eight corners and borrows no source positions
    ///     after return. Use the same orientation in <see cref="PortraitFraming.Create" /> to retain this measured crop.
    ///     Time is O(nodes + indexed vertices × skin stride), with O(nodes) auxiliary storage.
    /// </remarks>
    public static PortraitRegion FromPose(ScenePoseWorkspace pose, Vector3 faceAnchor,
        IReadOnlyCollection<int> regionNodeIndices, Vector3 facing, Vector3 up,
        PortraitFramingOrientation orientation, CancellationToken cancellationToken = default)
    {
        return FromPose(pose, faceAnchor, regionNodeIndices, facing, up, orientation, Vector3.Zero,
            double.NegativeInfinity, cancellationToken);
    }

    /// <summary>
    ///     Measures indexed posed geometry in an explicit orientation, leaving out the skinned vertices built at or below
    ///     a height.
    /// </summary>
    /// <param name="pose">A published pose borrowed only during this call.</param>
    /// <param name="faceAnchor">The adapter's face or object anchor in posed document coordinates.</param>
    /// <param name="regionNodeIndices">Exact joint and rigid mesh nodes; descendants are not inferred.</param>
    /// <param name="facing">Nonzero subject-facing direction, matching the subsequent portrait frame.</param>
    /// <param name="up">Nonparallel subject-up reference, matching the subsequent portrait frame.</param>
    /// <param name="orientation">Explicit character or object camera recipe; anatomy availability does not select it.</param>
    /// <param name="bindUp">The unit direction along which source positions are read (<see cref="BindHeight" />).</param>
    /// <param name="bindFloor">
    ///     The highest bind height left out: an indexed vertex of a primitive skinned in
    ///     <see cref="SceneSkinBindMode.InverseBind" /> whose source position lies at or below it is not measured. Rigid
    ///     geometry and joint-local skins are measured whole. Negative infinity leaves nothing out.
    /// </param>
    /// <param name="cancellationToken">Cancellation checked during admission and the complete indexed-geometry scan.</param>
    /// <returns>An immutable region retaining world bounds and eight oriented framing corners.</returns>
    /// <exception cref="ArgumentException">An input node, anchor, axes or orientation is invalid.</exception>
    /// <exception cref="InvalidOperationException">The pose has not been published.</exception>
    /// <exception cref="InvalidDataException">No indexed geometry that is not left out belongs to the supplied nodes.</exception>
    /// <exception cref="ArithmeticException">The oriented corners cannot be represented in finite document coordinates.</exception>
    /// <remarks>
    ///     The source position of a vertex skinned with inverse binds is where the figure was built, so the floor cuts
    ///     the same vertices whatever the pose. Time is O(nodes + indexed vertices × skin stride), with O(nodes)
    ///     auxiliary storage.
    /// </remarks>
    internal static PortraitRegion FromPose(ScenePoseWorkspace pose, Vector3 faceAnchor,
        IReadOnlyCollection<int> regionNodeIndices, Vector3 facing, Vector3 up,
        PortraitFramingOrientation orientation, Vector3 bindUp, double bindFloor, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var (direction, upHint) = PortraitFraming.Directions(facing, up, orientation);
        return Measure(pose, faceAnchor, regionNodeIndices,
            new CameraPose(Vector3.Zero, -direction, upHint), bindUp, bindFloor, cancellationToken);
    }

    /// <summary>Reads a source position's height along a unit bind-space direction in double precision.</summary>
    /// <param name="position">A vertex's source position.</param>
    /// <param name="bindUp">The unit direction.</param>
    /// <returns>The signed height; every reader of bind heights uses this arithmetic, so equal inputs compare equal.</returns>
    internal static double BindHeight(Vector3 position, Vector3 bindUp)
    {
        return (double)position.X * bindUp.X + (double)position.Y * bindUp.Y + (double)position.Z * bindUp.Z;
    }

    /// <summary>Scans the selected indexed vertices once, retaining world and optional oriented extrema.</summary>
    /// <param name="pose">Published pose supplying exact instance geometry.</param>
    /// <param name="faceAnchor">Finite reference point for the crop and orientation coordinates.</param>
    /// <param name="regionNodeIndices">Explicit source node identities.</param>
    /// <param name="orientation">Optional portrait basis; null preserves world-box framing.</param>
    /// <param name="bindUp">The unit direction bind heights are read along.</param>
    /// <param name="bindFloor">The highest bind height left out of inverse-bind skins; negative infinity for none.</param>
    /// <param name="cancellationToken">Cancellation checked during validation and geometry traversal.</param>
    /// <returns>A complete immutable region without a retained workspace reference.</returns>
    private static PortraitRegion Measure(ScenePoseWorkspace pose, Vector3 faceAnchor,
        IReadOnlyCollection<int> regionNodeIndices, CameraPose? orientation, Vector3 bindUp, double bindFloor,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pose);
        ArgumentNullException.ThrowIfNull(regionNodeIndices);
        cancellationToken.ThrowIfCancellationRequested();
        CameraMath.RequireFinite(faceAnchor, nameof(faceAnchor));
        if (!pose.HasPose)
        {
            throw new InvalidOperationException("Portrait regions require a published pose.");
        }

        if (regionNodeIndices.Count == 0)
        {
            throw new ArgumentException("A portrait region requires explicit source nodes.", nameof(regionNodeIndices));
        }

        var selected = new HashSet<int>();
        foreach (var node in regionNodeIndices)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if ((uint)node >= (uint)pose.Document.Nodes.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(regionNodeIndices));
            }

            selected.Add(node);
        }

        var minimum = new Vector3(float.PositiveInfinity);
        var maximum = new Vector3(float.NegativeInfinity);
        Span<double> orientedMinimum = stackalloc double[3];
        Span<double> orientedMaximum = stackalloc double[3];
        orientedMinimum.Fill(double.PositiveInfinity);
        orientedMaximum.Fill(double.NegativeInfinity);
        var found = false;
        var cuts = bindFloor > double.NegativeInfinity;
        for (var instanceIndex = 0; instanceIndex < pose.Instances.Count; instanceIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var instance = pose.Instances[instanceIndex];
            var primitive = pose.Document.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex];
            var skin = instance.SkinIndex is { } skinIndex ? pose.Document.Skins[skinIndex] : null;
            if (skin is null && !selected.Contains(instance.NodeIndex))
            {
                continue;
            }

            var cut = cuts && skin is { BindMode: SceneSkinBindMode.InverseBind };
            var positions = pose.GetWorldPositions(instanceIndex).Span;
            for (var index = 0; index < primitive.Indices.Count; index++)
            {
                if ((index & 1023) == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                var vertex = primitive.Indices[index];
                if (skin is not null &&
                    !HasSelectedInfluence(primitive.SkinInfluences!, skin, vertex, selected))
                {
                    continue;
                }

                if (cut && BindHeight(primitive.Vertices[vertex].Position, bindUp) <= bindFloor)
                {
                    continue;
                }

                minimum = Vector3.Min(minimum, positions[vertex]);
                maximum = Vector3.Max(maximum, positions[vertex]);
                if (orientation is not null)
                {
                    IncludeOriented(positions[vertex], faceAnchor, orientation, orientedMinimum, orientedMaximum);
                }

                found = true;
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (!found)
        {
            throw new InvalidDataException("The selected portrait nodes have no indexed geometry in this scene.");
        }

        var bounds = new Bounds3(minimum, maximum);
        if (orientation is null)
        {
            return new PortraitRegion(faceAnchor, bounds);
        }

        var corners = OrientedCorners(faceAnchor, orientation, orientedMinimum, orientedMaximum);
        cancellationToken.ThrowIfCancellationRequested();
        return new PortraitRegion(faceAnchor, bounds, corners);
    }

    /// <summary>Projects one actual vertex without overflowing Float32 endpoint subtraction.</summary>
    /// <param name="point">Finite indexed posed vertex.</param>
    /// <param name="origin">The resolved face point.</param>
    /// <param name="basis">The requested portrait camera axes.</param>
    /// <param name="minimum">Three minimum camera-axis components updated in place.</param>
    /// <param name="maximum">Three maximum camera-axis components updated in place.</param>
    private static void IncludeOriented(Vector3 point, Vector3 origin, CameraPose basis,
        Span<double> minimum, Span<double> maximum)
    {
        var x = (double)point.X - origin.X;
        var y = (double)point.Y - origin.Y;
        var z = (double)point.Z - origin.Z;
        Span<double> components = stackalloc double[3]
        {
            x * basis.Right.X + y * basis.Right.Y + z * basis.Right.Z,
            x * basis.Up.X + y * basis.Up.Y + z * basis.Up.Z,
            x * basis.Forward.X + y * basis.Forward.Y + z * basis.Forward.Z
        };
        for (var axis = 0; axis < 3; axis++)
        {
            minimum[axis] = Math.Min(minimum[axis], components[axis]);
            maximum[axis] = Math.Max(maximum[axis], components[axis]);
        }
    }

    /// <summary>Copies the eight oriented support-box corners back to finite document coordinates.</summary>
    /// <param name="origin">The resolved face point used while measuring.</param>
    /// <param name="basis">The same orthonormal camera basis used during the scan.</param>
    /// <param name="minimum">Minimum right, up and forward components.</param>
    /// <param name="maximum">Maximum right, up and forward components.</param>
    /// <returns>Eight newly owned corners; no vertex buffer is retained.</returns>
    private static Vector3[] OrientedCorners(Vector3 origin, CameraPose basis,
        ReadOnlySpan<double> minimum, ReadOnlySpan<double> maximum)
    {
        var corners = new Vector3[8];
        for (var index = 0; index < corners.Length; index++)
        {
            var right = (index & 1) == 0 ? minimum[0] : maximum[0];
            var up = (index & 2) == 0 ? minimum[1] : maximum[1];
            var forward = (index & 4) == 0 ? minimum[2] : maximum[2];
            corners[index] = new Vector3(
                CameraMath.Scalar(origin.X + right * basis.Right.X + up * basis.Up.X + forward * basis.Forward.X),
                CameraMath.Scalar(origin.Y + right * basis.Right.Y + up * basis.Up.Y + forward * basis.Forward.Y),
                CameraMath.Scalar(origin.Z + right * basis.Right.Z + up * basis.Up.Z + forward * basis.Forward.Z));
        }

        return corners;
    }

    /// <summary>Reads one immutable framing corner, preserving legacy world-box regions when no orientation was supplied.</summary>
    /// <param name="index">Corner bit mask from zero through seven.</param>
    /// <returns>A finite point in document coordinates.</returns>
    internal Vector3 FramingCorner(int index)
    {
        if ((uint)index >= 8)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        return _framingCorners is not null
            ? _framingCorners[index]
            : new Vector3((index & 1) == 0 ? HeadAndShouldersBounds.Minimum.X : HeadAndShouldersBounds.Maximum.X,
                (index & 2) == 0 ? HeadAndShouldersBounds.Minimum.Y : HeadAndShouldersBounds.Maximum.Y,
                (index & 4) == 0 ? HeadAndShouldersBounds.Minimum.Z : HeadAndShouldersBounds.Maximum.Z);
    }

    /// <summary>Tests the complete authored skin palette without pruning small positive contributions.</summary>
    /// <param name="influences">Validated vertex-major weights for this primitive.</param>
    /// <param name="skin">The exact instance's joint-node palette.</param>
    /// <param name="vertex">The indexed source vertex.</param>
    /// <param name="selected">Explicit anatomical node identities.</param>
    /// <returns>Whether a positive influence belongs to an included source node.</returns>
    private static bool HasSelectedInfluence(SceneSkinInfluences influences, SceneSkin skin, int vertex,
        HashSet<int> selected)
    {
        var offset = vertex * influences.InfluencesPerVertex;
        for (var slot = 0; slot < influences.InfluencesPerVertex; slot++)
        {
            if (influences.Weights[offset + slot] > 0 &&
                selected.Contains(skin.JointNodeIndices[influences.JointIndices[offset + slot]]))
            {
                return true;
            }
        }

        return false;
    }
}
