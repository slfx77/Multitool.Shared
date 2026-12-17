namespace Slfx77.Multitool.Media.Tests;

/// <summary>Records retryable input retirement with an optional test-authored failure.</summary>
internal sealed class DecodedMediaProviderTestLifetime : IAsyncDisposable
{
    private readonly Action<int>? _retire;

    /// <summary>Creates one tracked input owner.</summary>
    /// <param name="retire">Optional per-attempt callback.</param>
    internal DecodedMediaProviderTestLifetime(Action<int>? retire = null)
    {
        _retire = retire;
    }

    /// <summary>The number of attempted releases, including failed attempts.</summary>
    internal int Attempts { get; private set; }

    /// <summary>Runs the next explicit release attempt.</summary>
    /// <returns>A completed release if the callback succeeds.</returns>
    public ValueTask DisposeAsync()
    {
        Attempts++;
        _retire?.Invoke(Attempts);
        return ValueTask.CompletedTask;
    }
}
