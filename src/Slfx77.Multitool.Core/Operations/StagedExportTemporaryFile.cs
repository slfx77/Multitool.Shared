// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Operations;

/// <summary>Retries deletion of one exact exporter-created temporary without inspecting or deleting its parent.</summary>
internal sealed class StagedExportTemporaryFile : IAsyncDisposable
{
    private readonly Action<string> _delete;
    private readonly Lock _gate = new();
    private string? _temporary;

    /// <summary>Takes only a temporary already created by the staging implementation.</summary>
    /// <param name="temporary">The unchanged absolute path selected and created by that exact export.</param>
    /// <param name="delete">The same operation-local deletion seam, or null for the actual filesystem.</param>
    internal StagedExportTemporaryFile(string temporary, Action<string>? delete = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(temporary);
        _temporary = temporary;
        _delete = delete ?? File.Delete;
    }

    /// <summary>Deletes the exact temporary once; a failed deletion remains available for explicit retry.</summary>
    /// <returns>Completion after the synchronous filesystem deletion, without scheduling or cancellation changes.</returns>
    public ValueTask DisposeAsync()
    {
        lock (_gate)
        {
            if (_temporary is not null)
            {
                _delete(_temporary);
                _temporary = null;
            }
        }

        return ValueTask.CompletedTask;
    }
}
