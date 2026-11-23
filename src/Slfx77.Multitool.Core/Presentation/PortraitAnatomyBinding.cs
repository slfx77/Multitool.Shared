// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Core.Presentation;

/// <summary>Measures portrait anatomy from explicit landmark and region node identities in one exact scene.</summary>
/// <remarks>
///     The immutable document is borrowed for the binding's lifetime; no geometry or pose buffers are copied.
///     The adapter resolves names, hierarchy and region membership. Callers select poses and serialize evaluation with
///     measurement. A replacement document requires a new binding even when its labels and indices are identical.
/// </remarks>
public sealed class PortraitAnatomyBinding
{
    private readonly ModelDocument _document;
    private readonly int _firstMouthNodeIndex;
    private readonly int _headNodeIndex;
    private readonly int _leftEyeNodeIndex;
    private readonly int _rightEyeNodeIndex;
    private readonly int _secondMouthNodeIndex;

    /// <summary>Retains the exact immutable document and copies a bounded distinct set of explicit region nodes.</summary>
    /// <param name="document">The borrowed immutable document owning every supplied node index.</param>
    /// <param name="headNodeIndex">Head anchor used to verify that the facial normal points outward.</param>
    /// <param name="leftEyeNodeIndex">Left eye landmark, defining the positive eye-to-eye direction.</param>
    /// <param name="rightEyeNodeIndex">Right eye landmark, defining the negative eye-to-eye direction.</param>
    /// <param name="upperLipNodeIndex">Upper lip landmark contributing to the lip midpoint.</param>
    /// <param name="lowerLipNodeIndex">Lower lip landmark contributing to the lip midpoint.</param>
    /// <param name="regionNodeIndices">
    ///     Explicit joint and rigid mesh nodes, without inferred descendants. Supply one
    ///     through the document's node count entries; duplicates are retained only once, in first occurrence order.
    /// </param>
    /// <exception cref="ArgumentNullException">The document or region collection is null.</exception>
    /// <exception cref="ArgumentException">The region collection is empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     A node index is outside the document, or the region input contains
    ///     more entries than the document's node count.
    /// </exception>
    public PortraitAnatomyBinding(ModelDocument document, int headNodeIndex, int leftEyeNodeIndex,
        int rightEyeNodeIndex, int upperLipNodeIndex, int lowerLipNodeIndex,
        IReadOnlyCollection<int> regionNodeIndices)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(regionNodeIndices);
        RequireNode(headNodeIndex, document.Nodes.Count, nameof(headNodeIndex));
        RequireNode(leftEyeNodeIndex, document.Nodes.Count, nameof(leftEyeNodeIndex));
        RequireNode(rightEyeNodeIndex, document.Nodes.Count, nameof(rightEyeNodeIndex));
        RequireNode(upperLipNodeIndex, document.Nodes.Count, nameof(upperLipNodeIndex));
        RequireNode(lowerLipNodeIndex, document.Nodes.Count, nameof(lowerLipNodeIndex));
        if (regionNodeIndices.Count == 0)
        {
            throw new ArgumentException("A portrait region requires explicit source nodes.", nameof(regionNodeIndices));
        }

        if ((uint)regionNodeIndices.Count > (uint)document.Nodes.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(regionNodeIndices),
                "The portrait region exceeds the document's node count.");
        }

        var selected = new HashSet<int>();
        var region = new List<int>();
        var visited = 0;
        foreach (var node in regionNodeIndices)
        {
            if (visited++ == document.Nodes.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(regionNodeIndices),
                    "The portrait region exceeds the document's node count.");
            }

            RequireNode(node, document.Nodes.Count, nameof(regionNodeIndices));
            if (selected.Add(node))
            {
                region.Add(node);
            }
        }

        if (region.Count == 0)
        {
            throw new ArgumentException("A portrait region requires explicit source nodes.", nameof(regionNodeIndices));
        }

        _document = document;
        _headNodeIndex = headNodeIndex;
        _leftEyeNodeIndex = leftEyeNodeIndex;
        _rightEyeNodeIndex = rightEyeNodeIndex;
        _firstMouthNodeIndex = upperLipNodeIndex;
        _secondMouthNodeIndex = lowerLipNodeIndex;
        RegionNodeIndices = region.AsReadOnly();
    }

    /// <summary>Gets the owned distinct region identities; no descendants or additional landmark nodes are inferred.</summary>
    public IReadOnlyCollection<int> RegionNodeIndices { get; }

    /// <summary>Binds paired mouth corners whose midpoint supplies the mouth center for portrait anatomy.</summary>
    /// <param name="document">The borrowed immutable document owning every supplied node index.</param>
    /// <param name="headNodeIndex">Head anchor used to verify that the facial normal points outward.</param>
    /// <param name="leftEyeNodeIndex">Left eye landmark, defining the positive eye-to-eye direction.</param>
    /// <param name="rightEyeNodeIndex">Right eye landmark, defining the negative eye-to-eye direction.</param>
    /// <param name="leftMouthCornerNodeIndex">Left mouth corner contributing half of the paired mouth midpoint.</param>
    /// <param name="rightMouthCornerNodeIndex">Right mouth corner contributing half of the paired mouth midpoint.</param>
    /// <param name="regionNodeIndices">
    ///     Explicit joint and rigid mesh nodes, without inferred descendants. Supply one
    ///     through the document's node count entries; duplicates are retained only once, in first occurrence order.
    /// </param>
    /// <returns>A binding using the existing pose, anatomical frame and bounded region measurement.</returns>
    /// <exception cref="ArgumentNullException">The document or region collection is null.</exception>
    /// <exception cref="ArgumentException">The region collection is empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     A node index is outside the document, or the region input contains
    ///     more entries than the document's node count.
    /// </exception>
    /// <remarks>
    ///     The mouth center is the arithmetic midpoint of both posed corners. Their connecting line does not
    ///     define the up axis: up runs from this midpoint to the eye midpoint. The exact document is borrowed for the
    ///     binding's lifetime and the region identities are copied with the same ownership rules as the lip constructor.
    /// </remarks>
    public static PortraitAnatomyBinding FromMouthCorners(ModelDocument document, int headNodeIndex,
        int leftEyeNodeIndex, int rightEyeNodeIndex, int leftMouthCornerNodeIndex, int rightMouthCornerNodeIndex,
        IReadOnlyCollection<int> regionNodeIndices)
    {
        ArgumentNullException.ThrowIfNull(document);
        RequireNode(leftMouthCornerNodeIndex, document.Nodes.Count, nameof(leftMouthCornerNodeIndex));
        RequireNode(rightMouthCornerNodeIndex, document.Nodes.Count, nameof(rightMouthCornerNodeIndex));
        return new PortraitAnatomyBinding(document, headNodeIndex, leftEyeNodeIndex, rightEyeNodeIndex,
            leftMouthCornerNodeIndex, rightMouthCornerNodeIndex, regionNodeIndices);
    }

    /// <summary>Measures the facial-feature center, anatomical axes and indexed posed geometry in the explicit region.</summary>
    /// <param name="pose">A complete published pose of the exact bound document, borrowed only during this call.</param>
    /// <param name="cancellationToken">Cancellation checked before measurement and while measuring indexed geometry.</param>
    /// <returns>The immutable posed crop region, outward face direction and face-up direction.</returns>
    /// <exception cref="ArgumentNullException">The pose is null.</exception>
    /// <exception cref="ArgumentException">The pose belongs to another document.</exception>
    /// <exception cref="InvalidOperationException">The pose has not been evaluated.</exception>
    /// <exception cref="InvalidDataException">
    ///     Anatomical directions are nonfinite or degenerate, the face normal is not
    ///     outward from the head anchor, or no indexed geometry belongs to the supplied region nodes.
    /// </exception>
    /// <exception cref="OperationCanceledException">The supplied cancellation token is canceled.</exception>
    /// <exception cref="ArithmeticException">The oriented region corners cannot be represented in finite coordinates.</exception>
    /// <remarks>
    ///     The center is the mean of the eye and paired mouth-landmark midpoints, never the region's bounds center. The result
    ///     retains
    ///     no pose workspace or borrowed numeric memory and remains valid after subsequent pose evaluations.
    /// </remarks>
    public (PortraitRegion Region, Vector3 Facing, Vector3 Up) MeasureFrame(ScenePoseWorkspace pose,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(pose);
        cancellationToken.ThrowIfCancellationRequested();
        if (!ReferenceEquals(pose.Document, _document))
        {
            throw new ArgumentException("The portrait binding belongs to another source document.", nameof(pose));
        }

        if (!pose.HasPose)
        {
            throw new InvalidOperationException("Portrait measurement requires a published pose.");
        }

        var world = pose.WorldMatrices.Span;
        var left = world[_leftEyeNodeIndex].Translation;
        var right = world[_rightEyeNodeIndex].Translation;
        var eyes = left * 0.5f + right * 0.5f;
        var mouth = world[_firstMouthNodeIndex].Translation * 0.5f +
                    world[_secondMouthNodeIndex].Translation * 0.5f;
        var anchor = eyes * 0.5f + mouth * 0.5f;
        var up = Unit(eyes - mouth);
        var facing = Unit(Vector3.Cross(Unit(left - right), up));
        var headToFace = Unit(anchor - world[_headNodeIndex].Translation);
        if (Vector3.Dot(facing, headToFace) <= 0)
        {
            throw new InvalidDataException("The authored portrait face axes point inward from the head.");
        }

        return (PortraitRegion.FromPose(pose, anchor, RegionNodeIndices, facing, up, cancellationToken), facing, up);
    }

    /// <summary>Rejects any explicit identity outside its retained document before it can index a pose buffer.</summary>
    /// <param name="nodeIndex">The supplied landmark or region node identity.</param>
    /// <param name="nodeCount">The exact retained document's node count.</param>
    /// <param name="parameterName">The constructor or factory argument identifying this input.</param>
    /// <exception cref="ArgumentOutOfRangeException">The index is negative or at least the document's node count.</exception>
    private static void RequireNode(int nodeIndex, int nodeCount, string parameterName)
    {
        if ((uint)nodeIndex >= (uint)nodeCount)
        {
            throw new ArgumentOutOfRangeException(parameterName);
        }
    }

    /// <summary>Normalizes finite nonzero landmark directions without overflowing intermediate float lengths.</summary>
    /// <param name="value">A direction derived from the current posed landmarks.</param>
    /// <returns>A finite unit vector.</returns>
    /// <exception cref="InvalidDataException">The direction is nonfinite or degenerate.</exception>
    private static Vector3 Unit(Vector3 value)
    {
        var length = Math.Sqrt((double)value.X * value.X + (double)value.Y * value.Y + (double)value.Z * value.Z);
        if (!double.IsFinite(length) || length <= 1e-8)
        {
            throw new InvalidDataException(
                "The authored portrait anchors do not define a finite anatomical direction.");
        }

        return new Vector3((float)(value.X / length), (float)(value.Y / length), (float)(value.Z / length));
    }
}
