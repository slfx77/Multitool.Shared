namespace Slfx77.Multitool.ControlGallery;

/// <summary>Retains synthetic adapter data whose paths and errors have no meaning to the shared presenter.</summary>
/// <param name="Path">The exact synthetic output path, including literal formatting characters.</param>
/// <param name="Error">An expected per-item failure, or null for a written output.</param>
internal sealed record TypedExportProbeResult(string Path, string? Error);
