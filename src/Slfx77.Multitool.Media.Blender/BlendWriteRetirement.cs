// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Retires the exact generated Blender stage and package directory after its process owner drains.</summary>
/// <param name="stagedPath">The generated stage, or null when staging never began.</param>
/// <param name="temporaryDirectory">The generated package directory, or null when packaging never began.</param>
/// <remarks>Only the creating writer supplies these paths; no source or requested destination is accepted.</remarks>
internal sealed class BlendWriteRetirement(string? stagedPath, string? temporaryDirectory) : IAsyncDisposable
{
    /// <summary>Deletes generated prerequisites in order; an unsuccessful deletion remains retryable.</summary>
    /// <returns>Completion after both generated paths are absent.</returns>
    /// <exception cref="IOException">A generated path remains in use or cannot be deleted.</exception>
    /// <exception cref="UnauthorizedAccessException">Deletion of a generated path is denied.</exception>
    public ValueTask DisposeAsync()
    {
        if (stagedPath is not null)
        {
            if (Directory.Exists(stagedPath))
            {
                // This is the writer's exact absolute generated stage. Do not follow a helper-created link.
                var fullStage = Path.GetFullPath(stagedPath);
                var attributes = File.GetAttributes(fullStage);
                Directory.Delete(fullStage, (attributes & FileAttributes.ReparsePoint) == 0);
            }
            else
            {
                File.Delete(stagedPath);
            }
        }

        if (temporaryDirectory is not null && Directory.Exists(temporaryDirectory))
        {
            Directory.Delete(temporaryDirectory, true);
        }

        return ValueTask.CompletedTask;
    }
}
