// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Delivers test progress synchronously so cancellation and observer failures have deterministic timing.</summary>
internal sealed class BlendTestProgress : IProgress<ModelWriteProgress>
{
    private readonly Action<ModelWriteProgress> _report;

    /// <summary>Retains the callback invoked on the reporting thread.</summary>
    /// <param name="report">The test's observer.</param>
    public BlendTestProgress(Action<ModelWriteProgress> report)
    {
        _report = report;
    }

    /// <summary>Invokes the observer without dispatching or suppressing its failure.</summary>
    /// <param name="value">The writer's progress update.</param>
    public void Report(ModelWriteProgress value)
    {
        _report(value);
    }
}
