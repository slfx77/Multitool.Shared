// SPDX-License-Identifier: 0BSD

using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Models a still-active writer whose first retirement attempt fails without touching its prerequisites.</summary>
internal sealed class BlendWriterRetirementProbe : IAsyncDisposable
{
    /// <summary>The exact package captured from the real writer's preparation.</summary>
    public string? PackagePath { get; set; }

    /// <summary>The exact generated stage captured from the real writer's preparation.</summary>
    public string? StagedPath { get; set; }

    /// <summary>The number of attempted explicit retirements.</summary>
    public int Attempts { get; private set; }

    /// <summary>The initial failed cleanup, preserved separately from a processing failure.</summary>
    public IOException Failure { get; } = new("Writer is still active.");

    /// <summary>Confirms prerequisites are still present before refusing once and then completing.</summary>
    /// <returns>Completion only on the second attempt, without deleting caller-owned files.</returns>
    /// <exception cref="IOException">The first explicit retry simulates an active writer.</exception>
    public ValueTask DisposeAsync()
    {
        Assert.True(File.Exists(PackagePath));
        Assert.True(File.Exists(StagedPath) || Directory.Exists(StagedPath));
        Attempts++;
        return Attempts == 1 ? ValueTask.FromException(Failure) : ValueTask.CompletedTask;
    }
}
