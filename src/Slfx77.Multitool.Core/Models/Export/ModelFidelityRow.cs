namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Classifies one exact document element's feature without using a display name as its identity.</summary>
public sealed record ModelFidelityRow
{
    /// <summary>Creates one result or explicitly pending row with a reason and any applicable measured bound.</summary>
    /// <param name="target">The exact indexed document element, including nested primitive or morph identity.</param>
    /// <param name="featureId">An ordinal feature-instance key within that element, such as layers/2/blend.</param>
    /// <param name="outcome">The established classification, or null while work such as decoding is pending.</param>
    /// <param name="reasonCode">An invariant reason code, also required for exact and pending rows.</param>
    /// <param name="description">The concrete handling, assumptions or outstanding work.</param>
    /// <param name="bounds">Optional numerical evidence; required and within limit for Approximated.</param>
    /// <exception cref="ArgumentException">
    ///     An identity is blank, text exceeds its limit, the outcome is invalid,
    ///     or an approximation lacks an established error within its declared limit.
    /// </exception>
    public ModelFidelityRow(SceneElementRef target, string featureId, ModelFidelityOutcome? outcome,
        string reasonCode, string description, ModelFidelityBounds? bounds = null)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentException.ThrowIfNullOrWhiteSpace(featureId);
        ArgumentException.ThrowIfNullOrWhiteSpace(reasonCode);
        ArgumentException.ThrowIfNullOrWhiteSpace(description);
        if (featureId.Length > 1024 || reasonCode.Length > 1024 || description.Length > 8192 ||
            (outcome is { } value && !Enum.IsDefined(value)))
        {
            throw new ArgumentException("The fidelity row contains an invalid outcome or oversized text.",
                nameof(outcome));
        }

        if (outcome == ModelFidelityOutcome.Approximated && bounds?.IsWithinLimit != true)
        {
            throw new ArgumentException("An approximation requires an established error within its declared bound.",
                nameof(bounds));
        }

        Target = target;
        FeatureId = featureId;
        Outcome = outcome;
        ReasonCode = reasonCode;
        Description = description;
        Bounds = bounds;
    }

    /// <summary>The exact element within the plan's document.</summary>
    public SceneElementRef Target { get; }

    /// <summary>The ordinal feature-instance key within the element.</summary>
    public string FeatureId { get; }

    /// <summary>The established fidelity class; null is explicit pending work, never Exact.</summary>
    public ModelFidelityOutcome? Outcome { get; }

    /// <summary>The stable machine-readable explanation.</summary>
    public string ReasonCode { get; }

    /// <summary>The concrete behavior, assumptions or outstanding work.</summary>
    public string Description { get; }

    /// <summary>Explicit error evidence where applicable.</summary>
    public ModelFidelityBounds? Bounds { get; }

    /// <summary>Whether the writer still needs evidence before classifying this feature.</summary>
    public bool IsPending => Outcome is null;
}
