// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Retains the source renderer's reflection-culling rule and the evidence supporting it.</summary>
/// <remarks>
///     This is a document-wide source declaration, not a billboard option or a writer capability.
///     It neither changes winding nor establishes the handedness of animated or skinned geometry. A consumer
///     must explicitly implement the declared rule and account for geometry it cannot classify.
/// </remarks>
public sealed class SceneReflectedFaces
{
    /// <summary>Retains a declared face rule without interpreting or rewriting its evidence.</summary>
    /// <param name="rule">The source renderer's face rule after a reflection.</param>
    /// <param name="provenance">How the adapter established that rule; absence of evidence does not imply verification.</param>
    /// <param name="evidence">Optional exact source/platform evidence, retained verbatim.</param>
    /// <exception cref="ArgumentOutOfRangeException">The rule or provenance is not a defined enum value.</exception>
    public SceneReflectedFaces(SceneReflectedFaceRule rule,
        SceneValueProvenance provenance = SceneValueProvenance.Unknown, string? evidence = null)
    {
        if (!Enum.IsDefined(rule))
        {
            throw new ArgumentOutOfRangeException(nameof(rule));
        }

        if (!Enum.IsDefined(provenance))
        {
            throw new ArgumentOutOfRangeException(nameof(provenance));
        }

        Rule = rule;
        Provenance = provenance;
        Evidence = evidence;
    }

    /// <summary>The declared source face rule, independent of the strength of its supporting evidence.</summary>
    public SceneReflectedFaceRule Rule { get; }

    /// <summary>The provenance supporting the source interpretation.</summary>
    public SceneValueProvenance Provenance { get; }

    /// <summary>Optional exact source/platform evidence without trimming or normalization.</summary>
    public string? Evidence { get; }
}
