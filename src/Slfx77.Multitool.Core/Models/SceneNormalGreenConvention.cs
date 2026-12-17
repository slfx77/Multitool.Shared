namespace Slfx77.Multitool.Core.Models;

/// <summary>Retains a reader-declared normal green-channel convention and its supporting evidence.</summary>
/// <remarks>This declaration does not invert pixels, change tangent handedness, or establish a renderer's convention.</remarks>
public sealed record SceneNormalGreenConvention
{
    /// <summary>Records the exact declared channel direction and evidence without modifying source pixels.</summary>
    /// <param name="green">The encoded direction corresponding to positive tangent-space Y.</param>
    /// <param name="provenance">Whether this interpretation is authored, verified, assumed, or unknown.</param>
    /// <param name="evidence">Exact optional evidence, including any intentionally retained whitespace.</param>
    /// <exception cref="ArgumentOutOfRangeException">The channel direction or provenance is undefined.</exception>
    public SceneNormalGreenConvention(SceneNormalGreen green,
        SceneValueProvenance provenance = SceneValueProvenance.Unknown, string? evidence = null)
    {
        if (!Enum.IsDefined(green))
        {
            throw new ArgumentOutOfRangeException(nameof(green));
        }

        if (!Enum.IsDefined(provenance))
        {
            throw new ArgumentOutOfRangeException(nameof(provenance));
        }

        Green = green;
        Provenance = provenance;
        Evidence = evidence;
    }

    /// <summary>The direction in which encoded green represents positive tangent-space Y.</summary>
    public SceneNormalGreen Green { get; }

    /// <summary>The declared basis for interpreting the source normal texture.</summary>
    public SceneValueProvenance Provenance { get; }

    /// <summary>The reader's exact optional supporting evidence.</summary>
    public string? Evidence { get; }
}
