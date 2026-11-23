namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>States a numerical error budget and optional observed error in an explicit domain and unit.</summary>
public sealed record ModelFidelityBounds
{
    /// <summary>Retains a finite, nonnegative budget without substituting an estimate for a measurement.</summary>
    /// <param name="domain">The bounded quantity, such as output position, alpha or display-referred color.</param>
    /// <param name="unit">The invariant unit, such as meters, degrees, alpha or ulp.</param>
    /// <param name="maximumError">The accepted upper bound, including output scale where applicable.</param>
    /// <param name="observedError">The measured or mathematically established upper error, null while pending.</param>
    /// <exception cref="ArgumentException">Domain or unit is blank, or a bound is negative or nonfinite.</exception>
    public ModelFidelityBounds(string domain, string unit, double maximumError, double? observedError = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(domain);
        ArgumentException.ThrowIfNullOrWhiteSpace(unit);
        if (domain.Length > 1024 || unit.Length > 128)
        {
            throw new ArgumentException("The fidelity domain or unit exceeds its text limit.", nameof(domain));
        }

        if (!double.IsFinite(maximumError) || maximumError < 0 ||
            (observedError is { } observed && (!double.IsFinite(observed) || observed < 0)))
        {
            throw new ArgumentException("Fidelity bounds must be finite and nonnegative.", nameof(maximumError));
        }

        Domain = domain;
        Unit = unit;
        MaximumError = maximumError;
        ObservedError = observedError;
    }

    /// <summary>The precise quantity for which the bound holds.</summary>
    public string Domain { get; }

    /// <summary>The unit used by both numbers.</summary>
    public string Unit { get; }

    /// <summary>The accepted maximum error.</summary>
    public double MaximumError { get; }

    /// <summary>The established error, or null when still unknown.</summary>
    public double? ObservedError { get; }

    /// <summary>True only when an actual bound has been established and meets the accepted budget.</summary>
    public bool IsWithinLimit => ObservedError is { } value && value <= MaximumError;
}
