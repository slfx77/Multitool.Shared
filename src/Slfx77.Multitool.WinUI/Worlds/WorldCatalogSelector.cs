// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.WinUI.Browsing;

namespace Slfx77.Multitool.WinUI.Worlds;

/// <summary>Retains the catalog's selector and its one final native retirement result.</summary>
/// <remarks>A failed selector retirement stays failed; its underlying control cannot guarantee retry after native failure.</remarks>
internal sealed class WorldCatalogSelector : IAsyncDisposable
{
    private Task? _retirement;

    internal BrowserViewSelector View { get; } = new();

    /// <summary>Publishes the completion before native callbacks can reenter final close.</summary>
    public ValueTask DisposeAsync()
    {
        if (_retirement is not null)
        {
            return new ValueTask(_retirement);
        }

        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _retirement = completion.Task;
        _ = CompleteRetirementAsync(completion);
        return new ValueTask(_retirement);
    }

    /// <summary>Consumes the selector's asynchronous result once without dropping its owner or failure.</summary>
    private async Task CompleteRetirementAsync(TaskCompletionSource completion)
    {
        try
        {
            await View.DisposeAsync();
            completion.TrySetResult();
        }
        catch (Exception failure)
        {
            completion.TrySetException(failure);
        }
    }
}
