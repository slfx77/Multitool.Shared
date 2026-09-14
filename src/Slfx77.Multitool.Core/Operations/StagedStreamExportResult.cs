namespace Slfx77.Multitool.Core.Operations;

/// <summary>Describes a complete stream payload after its staged file has been published.</summary>
/// <param name="BytesWritten">The validated number of bytes in the committed output.</param>
/// <param name="Sha256">The lowercase SHA-256 digest when requested, otherwise null.</param>
public sealed record StagedStreamExportResult(long BytesWritten, string? Sha256);
