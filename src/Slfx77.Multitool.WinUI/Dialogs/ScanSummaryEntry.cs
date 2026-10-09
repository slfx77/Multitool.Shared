using WinRT;

namespace Slfx77.Multitool.WinUI.Dialogs;

/// <summary>Preserves one unsupported source name and its application-supplied scan reason.</summary>
/// <remarks>These values are source metadata and are never translated by the shared dialog.</remarks>
[GeneratedWinRTExposedType]
public sealed record ScanSummaryEntry
{
    /// <summary>Creates an immutable entry without probing or reopening its source.</summary>
    /// <param name="fileName">The original display name supplied by the scanner.</param>
    /// <param name="reason">The scanner's existing format-specific reason.</param>
    /// <exception cref="ArgumentNullException">A metadata value is null.</exception>
    public ScanSummaryEntry(string fileName, string reason)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        ArgumentNullException.ThrowIfNull(reason);
        FileName = fileName;
        Reason = reason;
    }

    /// <summary>Gets the original source display name, including any supplied archive path.</summary>
    public string FileName { get; }

    /// <summary>Gets the application-supplied reason without rewriting its identifiers or terminology.</summary>
    public string Reason { get; }

    /// <summary>Gets both complete source values for native tooltips and assistive descriptions.</summary>
    public string Metadata => $"{FileName}\n{Reason}";
}
