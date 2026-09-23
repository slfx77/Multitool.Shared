namespace Slfx77.Multitool.Core.Media;

/// <summary>Retains ordered media prerequisites such as a prepared file followed by its source snapshot lease.</summary>
/// <remarks>A failed release retains that owner and all later prerequisites for an explicit retry.</remarks>
public sealed class MediaInputOwner : IAsyncDisposable
{
    private readonly Lock _gate = new();
    private readonly IAsyncDisposable[] _owners;
    private int _next;
    private Task? _retirement;

    /// <summary>Takes ownership after copying and validating the complete dependency order.</summary>
    /// <param name="owners">Resources released from first to last; an empty array represents a documented borrowed input.</param>
    public MediaInputOwner(params IAsyncDisposable[] owners)
    {
        ArgumentNullException.ThrowIfNull(owners);
        foreach (var owner in owners) ArgumentNullException.ThrowIfNull(owner);
        _owners = [.. owners];
    }

    /// <summary>Shares an active release attempt, retrying only unfinished prerequisites after a failed attempt.</summary>
    /// <returns>Completion once every retained prerequisite has been released in order.</returns>
    public ValueTask DisposeAsync()
    {
        lock (_gate)
        {
            if (_retirement is null || _retirement.IsFaulted || _retirement.IsCanceled) _retirement = ReleaseAsync();
            return new ValueTask(_retirement);
        }
    }

    /// <summary>Publishes the attempt before callbacks and remembers each successfully released resource.</summary>
    private async Task ReleaseAsync()
    {
        await Task.Yield();
        while (_next < _owners.Length)
        {
            await _owners[_next].DisposeAsync().ConfigureAwait(false);
            _next++;
        }
    }
}
