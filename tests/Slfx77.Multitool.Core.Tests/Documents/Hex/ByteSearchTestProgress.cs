// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Tests.Documents.Hex;

/// <summary>Reports synchronously on the scan's thread, so a test sees every value in order or cancels at one.</summary>
/// <param name="report">The test's action for each reported offset.</param>
internal sealed class ByteSearchTestProgress(Action<long> report) : IProgress<long>
{
    /// <summary>Runs the test's action in the scan's call stack.</summary>
    /// <param name="value">The source offset the scan has read up to.</param>
    public void Report(long value)
    {
        report(value);
    }
}
