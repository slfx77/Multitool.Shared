// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Charges every complete or abandoned hierarchy proof attempt before allocating phase evidence.</summary>
/// <remarks>
///     Subdivision changes the number of visits, not the admitted resource ceilings. Counts include
///     failed broad-window attempts. The object is local to one export plan and uses constant storage.
/// </remarks>
internal sealed class ModelGltfHierarchyWorkBudget
{
    private readonly long _directions;
    private readonly long _influences;
    private readonly long _joints;
    private readonly int _nodes;
    private int _sourceWork;

    /// <summary>Retains nonnegative per-attempt costs from the already bounded selected geometry scan.</summary>
    internal ModelGltfHierarchyWorkBudget(int nodes, long joints, long influences, long directions)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(nodes);
        ArgumentOutOfRangeException.ThrowIfNegative(joints);
        ArgumentOutOfRangeException.ThrowIfNegative(influences);
        ArgumentOutOfRangeException.ThrowIfNegative(directions);
        _nodes = nodes;
        _joints = joints;
        _influences = influences;
        _directions = directions;
    }

    /// <summary>The number of admitted attempts, including those whose numerical proof subsequently failed.</summary>
    internal int Attempts { get; private set; }

    /// <summary>Remaining original source node, palette, channel and native-cell visits across all attempts.</summary>
    internal int RemainingSourceWork => SceneSourcePoseBounds.MaximumWorkItems - _sourceWork;

    /// <summary>Charges source preparation before work, including unselected palettes and abandoned source windows.</summary>
    /// <param name="count">Nonnegative number of original work items about to execute.</param>
    /// <exception cref="NotSupportedException">The persistent source allowance is exhausted.</exception>
    internal void ChargeSourceWork(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        if (count > RemainingSourceWork)
        {
            throw new NotSupportedException(
                "GLB source geometry certification exceeds 1,048,576 aggregate source work items.");
        }

        _sourceWork += count;
    }

    /// <summary>Reserves one visit to each selected node, palette joint, influence and lit vertex.</summary>
    /// <exception cref="NotSupportedException">The next attempt would exceed an existing work ceiling.</exception>
    internal void Charge()
    {
        RequireNext();
        Attempts++;
    }

    /// <summary>Checks the next complete attempt before proportional evidence is allocated, without consuming it.</summary>
    /// <exception cref="NotSupportedException">The next attempt cannot fit an existing work ceiling.</exception>
    internal void RequireNext()
    {
        var next = (long)Attempts + 1;
        // Divide first: an untrusted cost cannot overflow multiplication and accidentally pass admission.
        if (next > ModelGltfHierarchyProof.MaximumNodePhaseVisits ||
            _nodes > ModelGltfHierarchyProof.MaximumNodePhaseVisits / next)
        {
            throw new NotSupportedException("GLB hierarchy certification exceeds 1,048,576 node-window visits.");
        }

        if (_joints > ModelGltfHierarchyProof.MaximumNodePhaseVisits / next)
        {
            throw new NotSupportedException("GLB skin certification exceeds 1,048,576 joint-window visits.");
        }

        if (_influences > ModelGltfHierarchyGeometry.MaximumInfluencePhaseVisits / next)
        {
            throw new NotSupportedException("GLB skin certification exceeds 67,108,864 influence-window visits.");
        }

        if (_directions > ModelGltfHierarchyGeometry.MaximumInfluencePhaseVisits / next)
        {
            throw new NotSupportedException("GLB direction certification exceeds 67,108,864 vertex-window visits.");
        }
    }
}
