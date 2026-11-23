// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Records how a node's local rest transform was obtained without changing the transform.</summary>
/// <remarks>
///     An invented pose supplies missing source data, for example an identity skeleton for an
///     animation-only file. Its numerical validity does not establish the original rest pose or bind pose.
///     Absence of this declaration, or unknown provenance, never implies an authored pose.
/// </remarks>
public sealed class SceneRestPoseProvenance
{
    /// <summary>Retains the declared evidence and whether the reader supplied missing rest data.</summary>
    /// <param name="provenance">The evidence category for the rest-transform interpretation.</param>
    /// <param name="isInvented">Whether missing source rest data was replaced with an invented pose.</param>
    /// <param name="evidence">Optional exact explanation, including empty text; no policy is inferred from it.</param>
    /// <param name="source">Optional original source occurrence and location supporting the declaration.</param>
    /// <exception cref="ArgumentOutOfRangeException">The provenance category is undefined.</exception>
    /// <exception cref="ArgumentException">An invented pose is also declared explicitly authored in source data.</exception>
    public SceneRestPoseProvenance(SceneValueProvenance provenance = SceneValueProvenance.Unknown,
        bool isInvented = false, string? evidence = null, SceneSourceLocation? source = null)
    {
        if (!Enum.IsDefined(provenance))
        {
            throw new ArgumentOutOfRangeException(nameof(provenance));
        }

        if (isInvented && provenance == SceneValueProvenance.Authored)
        {
            throw new ArgumentException("An invented rest pose cannot also be authored source data.",
                nameof(provenance));
        }

        Provenance = provenance;
        IsInvented = isInvented;
        Evidence = evidence;
        Source = source;
    }

    /// <summary>The evidence category for the local rest transform, independently of animation keys.</summary>
    public SceneValueProvenance Provenance { get; }

    /// <summary>Whether missing rest data was invented; false alone does not establish an authored pose.</summary>
    public bool IsInvented { get; }

    /// <summary>The exact explanation, or null when no explanation was supplied.</summary>
    public string? Evidence { get; }

    /// <summary>The original source occurrence and location, never a display-name-based skeleton binding.</summary>
    public SceneSourceLocation? Source { get; }
}
