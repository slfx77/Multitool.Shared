// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Retains a source track's priority declaration without imposing an engine's arbitration rules.</summary>
public sealed class SceneAnimationTrackSourcePolicy
{
    /// <summary>Copies an optional original priority and evidence without narrowing them to one source format.</summary>
    /// <param name="priority">The original integral priority, or null when absent; no ordering or range policy is inferred.</param>
    /// <param name="provenance">The evidence category for the priority interpretation.</param>
    /// <param name="evidence">Optional exact source or interpretation evidence.</param>
    /// <exception cref="ArgumentOutOfRangeException">Provenance is undefined.</exception>
    public SceneAnimationTrackSourcePolicy(int? priority = null,
        SceneValueProvenance provenance = SceneValueProvenance.Unknown, string? evidence = null)
    {
        if (!Enum.IsDefined(provenance))
        {
            throw new ArgumentOutOfRangeException(nameof(provenance));
        }

        Priority = priority;
        Provenance = provenance;
        Evidence = evidence;
    }

    /// <summary>The exact source priority, or null when absent; ordinary channel sampling does not arbitrate by this value.</summary>
    public int? Priority { get; }

    /// <summary>The supplied evidence category for this declaration.</summary>
    public SceneValueProvenance Provenance { get; }

    /// <summary>The exact evidence text, or null when absent.</summary>
    public string? Evidence { get; }
}
