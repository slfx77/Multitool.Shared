namespace Slfx77.Multitool.Core.Models.Sources;

/// <summary>Records one reader disposition for an independently declared exact source element.</summary>
public sealed class ModelSourceClassification
{
    /// <summary>Records an element's one classification and any required loss explanation.</summary>
    /// <param name="elementIdentity">Exact census identity, at most 4096 characters.</param>
    /// <param name="kind">Typed, native-only or dropped; it cannot substitute for a missing census element.</param>
    /// <param name="reason">Required for native-only and dropped elements; at most 4096 characters, retained verbatim.</param>
    /// <exception cref="ArgumentException">An identity, enum or required reason is invalid.</exception>
    public ModelSourceClassification(string elementIdentity, ModelSourceCoverageKind kind, string? reason = null)
    {
        ModelSourceGuard.Text(elementIdentity, nameof(elementIdentity), 4096);
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind));
        }

        if (reason is not null || kind != ModelSourceCoverageKind.Typed)
        {
            ModelSourceGuard.Text(reason, nameof(reason), 4096);
        }

        ElementIdentity = elementIdentity;
        Kind = kind;
        Reason = reason;
    }

    /// <summary>The original census identity, compared ordinally without normalization.</summary>
    public string ElementIdentity { get; }

    /// <summary>The one disposition assigned to this source element.</summary>
    public ModelSourceCoverageKind Kind { get; }

    /// <summary>The source-specific explanation; required whenever typed semantics are absent.</summary>
    public string? Reason { get; }
}
