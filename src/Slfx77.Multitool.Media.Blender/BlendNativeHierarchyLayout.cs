// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Owns an explicit original-node layout without substituting it for complete hierarchy fidelity evidence.</summary>
internal sealed class BlendNativeHierarchyLayout
{
    private const int MaximumVisits = 1_048_576;
    private readonly bool[] _direct;

    /// <summary>Retains the immutable source association and a privately owned node selection.</summary>
    private BlendNativeHierarchyLayout(ModelDocument source, bool[] direct)
    {
        Source = source;
        _direct = direct;
    }

    /// <summary>The exact original document whose indices and declarations were validated.</summary>
    internal ModelDocument Source { get; }

    /// <summary>The complete original-node domain.</summary>
    internal int NodeCount => _direct.Length;

    /// <summary>Returns whether one original node executes identity components and a complete parent-inverse matrix.</summary>
    internal bool IsDirectMatrix(int nodeIndex)
    {
        return _direct[nodeIndex];
    }

    /// <summary>Returns the exact stored destination local used by measurement, comparison and final import.</summary>
    /// <param name="nodeIndex">The original node index in this layout's structurally validated source.</param>
    /// <returns>The selected rigid palette's inverse bind, identity for joint-local binding, or the authored local.</returns>
    /// <remarks>
    ///     A rigid node remains an unskinned child of its palette joint. Its original identity-local declaration
    ///     stays in the source document; complete hierarchy and geometry comparison must bound destination arithmetic.
    ///     Selection takes constant time and allocates no storage.
    /// </remarks>
    internal Matrix4x4 GetDestinationRestMatrix(int nodeIndex)
    {
        var node = Source.Nodes[nodeIndex];
        if (node.RigidSkinBinding is not { } binding)
        {
            return node.LocalTransform;
        }

        var skin = Source.Skins[binding.SkinIndex];
        return skin.BindMode == SceneSkinBindMode.JointLocalIdentity
            ? Matrix4x4.Identity
            : skin.InverseBindMatrices[binding.JointIndex];
    }

    /// <summary>Requires the same immutable document association before another component consumes the layout.</summary>
    internal void RequireSource(ModelDocument document)
    {
        if (!ReferenceEquals(Source, document))
        {
            throw new ArgumentException("A native hierarchy layout belongs to its exact original document.",
                nameof(document));
        }
    }

    /// <summary>Validates a bounded explicit node selection against rest declarations and every original clip.</summary>
    /// <remarks>This is a construction contract, not a source-versus-destination arithmetic certificate.</remarks>
    internal static BlendNativeHierarchyLayout Create(ModelDocument document,
        IReadOnlyList<int> directMatrixNodeIndices,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(directMatrixNodeIndices);
        cancellationToken.ThrowIfCancellationRequested();
        RequireBudget(document, directMatrixNodeIndices.Count, cancellationToken);
        var direct = new bool[document.Nodes.Count];
        foreach (var index in directMatrixNodeIndices)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if ((uint)index >= (uint)direct.Length || direct[index])
            {
                throw new ArgumentException("Direct matrix indices must be unique original node identities.",
                    nameof(directMatrixNodeIndices));
            }

            direct[index] = true;
        }

        RequireNodes(document, direct, cancellationToken);
        RequireClips(document, direct, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        return new BlendNativeHierarchyLayout(document, direct);
    }

    /// <summary>Caps source scans before allocating any node selection or inspecting individual channel declarations.</summary>
    private static void RequireBudget(ModelDocument document, int selectedCount, CancellationToken cancellationToken)
    {
        if (document.Nodes.Count is 0 or > SceneHierarchyArithmeticCertificate.MaximumNodes ||
            selectedCount == 0 || selectedCount > document.Nodes.Count || document.Animations.Count > MaximumVisits)
        {
            throw new NotSupportedException(
                "An explicit native layout requires 1 through 65,536 nodes and bounded clips.");
        }

        var visits = document.Nodes.Count + (long)document.Animations.Count;
        foreach (var clip in document.Animations)
        {
            cancellationToken.ThrowIfCancellationRequested();
            visits += (long)clip.TransformTracks.Count + clip.EulerRotationTracks.Count + clip.TransformBases.Count +
                      clip.MatrixTracks.Count;
            if (visits > MaximumVisits)
            {
                throw new NotSupportedException(
                    "Explicit native layout validation exceeds 1,048,576 node, clip and transform visits.");
            }
        }
    }

    /// <summary>Requires the explicit matrix representation for native and matrix-only rests without adding helper layouts.</summary>
    private static void RequireNodes(ModelDocument document, bool[] direct, CancellationToken cancellationToken)
    {
        for (var index = 0; index < direct.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var node = document.Nodes[index];
            if (node.Billboard is not null || BlendBillboardConstraints.IsCameraFacing(node))
            {
                throw new NotSupportedException(
                    "Explicit native hierarchy layout does not substitute presentation helpers.");
            }

            if (!Enum.IsDefined(node.WorldComposition) ||
                (!direct[index] && (node.LocalTrs is null || node.WorldComposition != SceneWorldComposition.Standard ||
                                    node.Granny2Transform is not null)))
            {
                throw new NotSupportedException(
                    "A matrix-only or native source node requires its explicit direct matrix layout.");
            }
        }
    }

    /// <summary>Checks every original clip against the one persistent object layout, including absent-track reset phases.</summary>
    private static void RequireClips(ModelDocument document, bool[] direct, CancellationToken cancellationToken)
    {
        foreach (var clip in document.Animations)
        {
            cancellationToken.ThrowIfCancellationRequested();
            foreach (var track in clip.TransformTracks)
            {
                RequireComponentNode(track.NodeIndex, direct, cancellationToken);
            }

            foreach (var track in clip.EulerRotationTracks)
            {
                RequireComponentNode(track.NodeIndex, direct, cancellationToken);
            }

            foreach (var basis in clip.TransformBases)
            {
                RequireComponentNode(basis.NodeIndex, direct, cancellationToken);
            }

            foreach (var index in clip.MatrixTracks.Select(static track => track.NodeIndex))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if ((uint)index >= (uint)direct.Length || !direct[index])
                {
                    throw new NotSupportedException(
                        "Every complete local matrix channel requires its explicit direct matrix node.");
                }
            }
        }
    }

    /// <summary>Requires complete indexed bounds before a layout declaration can enter an executable package.</summary>
    /// <remarks>
    ///     Checks the report contract only; the caller's source-bound coordinator must establish these bounds for this
    ///     exact layout.
    /// </remarks>
    internal void RequireFidelity(ModelFidelityReport fidelity, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(fidelity);
        cancellationToken.ThrowIfCancellationRequested();
        var seen = new bool[NodeCount];
        var count = 0;
        foreach (var row in fidelity.Rows)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (row.FeatureId != "transform/world-composition")
            {
                continue;
            }

            var index = row.Target.Index.GetValueOrDefault(-1);
            if (row.Target.Kind != SceneElementKind.Node || (uint)index >= (uint)seen.Length || seen[index] ||
                row.Target.PrimitiveIndex is not null || row.Target.MorphTargetIndex is not null ||
                row.Outcome != ModelFidelityOutcome.Approximated ||
                row.ReasonCode != BlendReasonCodes.NodeWorldCompositionBounded ||
                row.Bounds is not { Unit: "matrix-component", IsWithinLimit: true })
            {
                throw new ArgumentException(
                    "An explicit native layout requires complete finite original-node hierarchy bounds.",
                    nameof(fidelity));
            }

            seen[index] = true;
            count++;
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (count != NodeCount)
        {
            throw new ArgumentException("An explicit native layout requires a hierarchy bound for every original node.",
                nameof(fidelity));
        }
    }

    /// <summary>Rejects component or basis execution on a selected node without dropping an original clip.</summary>
    private static void RequireComponentNode(int index, bool[] direct, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if ((uint)index >= (uint)direct.Length || direct[index])
        {
            throw new NotSupportedException(
                "A direct matrix node cannot execute component, Euler or basis channels in any original clip.");
        }
    }
}
