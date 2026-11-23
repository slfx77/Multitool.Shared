namespace Slfx77.Multitool.Core.Models;

/// <summary>Retains whether source normals were authored or generated, including the exact smoothing recipe.</summary>
public sealed class SceneNormalProvenance
{
    /// <summary>Records a normal source without generating, normalizing or replacing any directions.</summary>
    /// <param name="kind">The reader-declared source of normal directions.</param>
    /// <param name="ruleId">A nonblank recipe required only for DerivedSmooth, such as newell.</param>
    /// <exception cref="ArgumentException">The kind is unknown or its recipe presence is inconsistent.</exception>
    public SceneNormalProvenance(SceneNormalProvenanceKind kind, string? ruleId = null)
    {
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind));
        }

        if (kind == SceneNormalProvenanceKind.DerivedSmooth)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(ruleId);
        }
        else if (ruleId is not null)
        {
            throw new ArgumentException("Only derived smooth normals declare a smoothing recipe.", nameof(ruleId));
        }

        Kind = kind;
        RuleId = ruleId;
    }

    /// <summary>The declared source of normal directions.</summary>
    public SceneNormalProvenanceKind Kind { get; }

    /// <summary>The exact reader recipe, present only for derived smooth normals.</summary>
    public string? RuleId { get; }
}
