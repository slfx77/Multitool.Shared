using Slfx77.Multitool.Core.Assets;

namespace Slfx77.Multitool.Core.Operations;

/// <summary>Reports bytes copied into a temporary output; progress does not imply successful publication.</summary>
/// <param name="Reference">The source identity whose bytes were copied.</param>
/// <param name="BytesWritten">The cumulative bytes successfully written.</param>
/// <param name="ExpectedLength">The complete expected payload length.</param>
public sealed record OriginalAssetExportProgress(AssetReference Reference, long BytesWritten, long ExpectedLength);
