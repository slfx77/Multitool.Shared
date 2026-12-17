using System.Collections.Concurrent;
using Slfx77.Multitool.WinUI.Direct3D12.Shaders;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Records borrowed source-provider calls independently of compiler callback and stream ownership.</summary>
internal sealed class ShaderCompilerSourceProvider : IShaderSourceProvider, IDisposable
{
    private readonly ConcurrentQueue<(string Name, string? Parent)> _calls = new();
    private readonly Func<string, string?, ShaderSource> _resolve;
    private int _disposeCount;

    /// <summary>Retains the fixture's exact resolution policy without adding filesystem lookup.</summary>
    /// <param name="resolve">Resolves a requested name and canonical parent, or throws the fixture's failure.</param>
    internal ShaderCompilerSourceProvider(Func<string, string?, ShaderSource> resolve)
    {
        _resolve = resolve;
    }

    /// <summary>Gets a stable copy of the observed requests in callback order.</summary>
    internal (string Name, string? Parent)[] Calls => _calls.ToArray();

    /// <summary>Gets how often ownership was released; compilation must leave this zero.</summary>
    internal int DisposeCount => Volatile.Read(ref _disposeCount);

    /// <summary>Records explicit caller disposal without taking ownership of fixture data.</summary>
    public void Dispose()
    {
        Interlocked.Increment(ref _disposeCount);
    }

    /// <summary>Records one request before applying the fixture's source-resolution policy.</summary>
    /// <param name="name">The root alias or literal include operand.</param>
    /// <param name="includingSource">The canonical parent, or null for root resolution.</param>
    /// <returns>The fixture's immutable source.</returns>
    public ShaderSource Load(string name, string? includingSource)
    {
        ObjectDisposedException.ThrowIf(DisposeCount != 0, this);
        _calls.Enqueue((name, includingSource));
        return _resolve(name, includingSource);
    }
}
