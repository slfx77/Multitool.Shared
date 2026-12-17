using Slfx77.Multitool.Core.Assets;

namespace Slfx77.Multitool.Core.Operations;

/// <summary>Supplies one original payload and an adapter's already planned relative destination.</summary>
/// <param name="Source">The borrowed source; the caller retains its browser lease until execution finishes.</param>
/// <param name="Reference">The exact source-relative identity, independent of its display name.</param>
/// <param name="ExpectedLength">The complete decoded byte length required before publication.</param>
/// <param name="RelativePath">An already planned relative output path; this operation does not rename collisions.</param>
/// <param name="OutputRoot">The output directory selected by the invoking workflow.</param>
/// <param name="Progress">Optional observations after successful block writes, before final publication.</param>
public sealed record OriginalAssetExportRequest(
    IAssetSource Source,
    AssetReference Reference,
    long ExpectedLength,
    string RelativePath,
    string OutputRoot,
    IProgress<OriginalAssetExportProgress>? Progress = null);
