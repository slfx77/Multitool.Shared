// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Records actual stream retirement and permits recovery from a deliberately failed disposal.</summary>
internal sealed class ModelPackageTestStream(byte[] bytes, Action onDispose) : MemoryStream(bytes, false)
{
    /// <summary>The number of retirement attempts.</summary>
    internal int DisposeCalls { get; private set; }

    /// <summary>An optional ordinary failure before the stream closes.</summary>
    internal Exception? DisposeFailure { get; set; }

    /// <summary>Observes each attempt, preserving a failed stream for explicit caller recovery.</summary>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            DisposeCalls++;
            onDispose();
            if (DisposeFailure is { } failure)
            {
                throw failure;
            }
        }

        base.Dispose(disposing);
    }
}
