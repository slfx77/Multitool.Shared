namespace Slfx77.Multitool.Core.Models;

/// <summary>Retains the exact stated meters-per-source-unit factor and the evidence supporting its interpretation.</summary>
/// <remarks>
///     This metadata performs no scaling. A factor of one with unknown provenance is an arithmetic fallback,
///     not a declaration that the source was authored in meters. Readers remain responsible for supplying evidence.
/// </remarks>
public sealed class SceneUnits
{
    /// <summary>Creates immutable unit metadata without rounding the supplied factor or inventing physical scale.</summary>
    /// <param name="metersPerUnit">The positive finite meters-per-source-unit factor retained as a double.</param>
    /// <param name="provenance">Whether the factor was authored, reverse engineered, assumed or remains unknown.</param>
    /// <param name="evidence">Optional exact source or reasoning evidence; no trimming or rewriting is performed.</param>
    /// <exception cref="ArgumentOutOfRangeException">The factor is nonpositive or nonfinite, or provenance is undefined.</exception>
    public SceneUnits(double metersPerUnit, SceneValueProvenance provenance = SceneValueProvenance.Unknown,
        string? evidence = null)
    {
        if (!double.IsFinite(metersPerUnit) || metersPerUnit <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(metersPerUnit),
                "The unit factor must be positive and finite.");
        }

        if (!Enum.IsDefined(provenance))
        {
            throw new ArgumentOutOfRangeException(nameof(provenance));
        }

        MetersPerUnit = metersPerUnit;
        Provenance = provenance;
        Evidence = evidence;
    }

    /// <summary>The shared unknown fallback: factor one without a claim of verified meter units.</summary>
    public static SceneUnits Unknown { get; } = new(1);

    /// <summary>The exact positive finite conversion factor; it has not been applied to any geometry.</summary>
    public double MetersPerUnit { get; }

    /// <summary>The evidence category for the factor, independent of its numeric magnitude.</summary>
    public SceneValueProvenance Provenance { get; }

    /// <summary>Optional immutable evidence retained exactly as supplied by the reader.</summary>
    public string? Evidence { get; }
}
