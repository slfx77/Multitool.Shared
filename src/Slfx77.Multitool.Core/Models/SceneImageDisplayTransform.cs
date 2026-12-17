namespace Slfx77.Multitool.Core.Models;

/// <summary>Typed display interpretation kept separate from the source's encoded channels.</summary>
/// <remarks>Only the shared assembly defines implementations, so documents cannot retain arbitrary adapter objects.</remarks>
public abstract class SceneImageDisplayTransform
{
    /// <summary>Preserves the origin of a shared display rule without applying it to source pixels.</summary>
    /// <param name="provenance">Whether the rule is authored, verified, assumed or unknown.</param>
    /// <param name="evidence">Exact optional supporting evidence.</param>
    /// <exception cref="ArgumentOutOfRangeException">The provenance value is undefined.</exception>
    private protected SceneImageDisplayTransform(SceneValueProvenance provenance, string? evidence)
    {
        if (!Enum.IsDefined(provenance))
        {
            throw new ArgumentOutOfRangeException(nameof(provenance));
        }

        Provenance = provenance;
        Evidence = evidence;
    }

    /// <summary>The declared basis for applying this display rule.</summary>
    public SceneValueProvenance Provenance { get; }

    /// <summary>Exact optional evidence, not a rendering command.</summary>
    public string? Evidence { get; }
}
