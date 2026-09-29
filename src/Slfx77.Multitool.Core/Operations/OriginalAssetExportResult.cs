using Slfx77.Multitool.Core.Assets;

namespace Slfx77.Multitool.Core.Operations;

/// <summary>Describes an original payload only after its final output was committed successfully.</summary>
/// <param name="Reference">The exact input identity.</param>
/// <param name="RelativePath">The normalized planned output path.</param>
/// <param name="OutputPath">The absolute committed destination.</param>
/// <param name="Length">The exact number of bytes written.</param>
/// <param name="Sha256">The lowercase SHA-256 digest of those original bytes.</param>
public sealed record OriginalAssetExportResult(
    AssetReference Reference,
    string RelativePath,
    string OutputPath,
    long Length,
    string Sha256);
