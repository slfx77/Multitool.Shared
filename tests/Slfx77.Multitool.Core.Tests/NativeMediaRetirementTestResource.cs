namespace Slfx77.Multitool.Core.Tests;

/// <summary>Exposes an observed release stage with a controllable completion or failure.</summary>
internal sealed class NativeMediaRetirementTestResource(Func<ValueTask>? release = null) : IAsyncDisposable
{
    /// <summary>The observed release attempts.</summary>
    internal int DisposeCalls { get; private set; }

    /// <summary>Records an actual release request before invoking the controlled stage.</summary>
    public ValueTask DisposeAsync()
    {
        DisposeCalls++;
        return release?.Invoke() ?? ValueTask.CompletedTask;
    }
}
