// SPDX-License-Identifier: 0BSD

using System.Collections.ObjectModel;

namespace Slfx77.Multitool.Core.Models;

/// <summary>
///     Owns explicit component TBC boundary tangents without guessing missing neighbors or an engine endpoint
///     convention.
/// </summary>
/// <remarks>
///     Both vectors use normalized-segment tangent units, not derivatives per second. These values
///     establish the caller's boundary behavior; they do not establish NIF endpoint or quaternion Squad semantics.
/// </remarks>
public sealed class SceneTbcEndpointTangents
{
    /// <summary>Copies equal-width, nonempty, finite boundary vectors.</summary>
    /// <param name="startOutgoing">The tangent leaving the first key across the first normalized segment.</param>
    /// <param name="endIncoming">The tangent entering the final key across the final normalized segment.</param>
    /// <exception cref="ArgumentNullException">Either sequence is null.</exception>
    /// <exception cref="ArgumentException">The vectors are empty, have different widths or contain nonfinite values.</exception>
    public SceneTbcEndpointTangents(IEnumerable<float> startOutgoing, IEnumerable<float> endIncoming)
    {
        ArgumentNullException.ThrowIfNull(startOutgoing);
        ArgumentNullException.ThrowIfNull(endIncoming);
        var start = SceneCollections.Copy(startOutgoing);
        var end = SceneCollections.Copy(endIncoming);
        if (start.Count == 0 || start.Count != end.Count)
        {
            throw new ArgumentException("TBC boundary tangents must have the same nonzero component count.",
                nameof(endIncoming));
        }

        ValidateFinite(start, nameof(startOutgoing));
        ValidateFinite(end, nameof(endIncoming));
        StartOutgoing = start;
        EndIncoming = end;
    }

    /// <summary>The owned tangent leaving the first key, in normalized first-segment units.</summary>
    public IReadOnlyList<float> StartOutgoing { get; }

    /// <summary>The owned tangent entering the final key, in normalized last-segment units.</summary>
    public IReadOnlyList<float> EndIncoming { get; }

    /// <summary>Rejects nonfinite caller-supplied component tangents before publishing either vector.</summary>
    /// <param name="values">The privately owned values.</param>
    /// <param name="name">The caller-visible parameter name.</param>
    private static void ValidateFinite(ReadOnlyCollection<float> values, string name)
    {
        for (var i = 0; i < values.Count; i++)
        {
            if (!float.IsFinite(values[i]))
            {
                throw new ArgumentException("TBC boundary tangents must be finite.", name);
            }
        }
    }
}
