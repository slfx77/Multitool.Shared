namespace Slfx77.Multitool.Core.Models.Sources;

/// <summary>Immutable bounded-content recognition, separate from reading and target writer admission.</summary>
public sealed class ModelProbeResult
{
    /// <summary>Constructs a consistent recognition result with mandatory evidence for recognized content.</summary>
    /// <param name="kind">Non-model, supported, or recognized but unsupported.</param>
    /// <param name="confidence">None only for non-model input; tentative or confirmed for recognized content.</param>
    /// <param name="evidence">A nonempty examined content range for recognized results.</param>
    /// <param name="reason">Required nonblank explanation for unsupported content; optional otherwise.</param>
    /// <exception cref="ArgumentException">Recognition, confidence, evidence or reason contradicts the contract.</exception>
    public ModelProbeResult(ModelProbeKind kind, ModelProbeConfidence confidence = ModelProbeConfidence.None,
        ModelProbeEvidence? evidence = null, string? reason = null)
    {
        if (!Enum.IsDefined(kind) || !Enum.IsDefined(confidence))
        {
            throw new ArgumentException("The probe kind and confidence must be defined values.", nameof(kind));
        }

        if (kind == ModelProbeKind.NotAModel
                ? confidence != ModelProbeConfidence.None || evidence is not null
                : confidence == ModelProbeConfidence.None || evidence is null)
        {
            throw new ArgumentException("Recognized content requires confidence and nonempty content evidence.",
                nameof(evidence));
        }

        if (reason is not null || kind == ModelProbeKind.Unsupported)
        {
            ModelSourceGuard.Text(reason, nameof(reason), 4096);
        }

        Kind = kind;
        Confidence = confidence;
        Evidence = evidence;
        Reason = reason;
    }

    /// <summary>A reusable immutable result when bounded content supplies no recognition.</summary>
    public static ModelProbeResult NotAModel { get; } = new(ModelProbeKind.NotAModel);

    /// <summary>The content recognition outcome.</summary>
    public ModelProbeKind Kind { get; }

    /// <summary>The strength of recognition; it never breaks an ambiguity between readers.</summary>
    public ModelProbeConfidence Confidence { get; }

    /// <summary>The content evidence, absent only when no model was recognized.</summary>
    public ModelProbeEvidence? Evidence { get; }

    /// <summary>The fixed unsupported reason or optional diagnostic, preserved verbatim.</summary>
    public string? Reason { get; }
}
