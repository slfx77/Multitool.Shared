using Slfx77.Multitool.Core.Operations;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Reports synchronously so tests can cancel or create a competing output at a precise copy boundary.</summary>
/// <param name="report">The observable fixture action after a completed block write.</param>
internal sealed class OriginalExportTestProgress(Action<OriginalAssetExportProgress> report)
    : IProgress<OriginalAssetExportProgress>
{
    /// <summary>Invokes the fixture action in the same operation call stack.</summary>
    /// <param name="value">The completed temporary-write observation supplied by the operation.</param>
    public void Report(OriginalAssetExportProgress value)
    {
        report(value);
    }
}
