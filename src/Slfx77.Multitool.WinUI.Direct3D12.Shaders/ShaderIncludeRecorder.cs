// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Direct3D12.Shaders;

/// <summary>Passes one compile request's include loads to the caller's provider and records what the compilation loaded.</summary>
/// <remarks>
///     Each distinct pair of include name and including source reaches the provider at most once per request. The
///     provider contract already keeps sources stable during a compilation, so a repeated load is answered with the
///     source returned before. The same loads serve checking kept bytecode and the compilation that follows a mismatch.
///     One instance serves one request on the calling thread; the native compiler calls back on that thread.
/// </remarks>
internal sealed class ShaderIncludeRecorder : IShaderSourceProvider
{
    private readonly Dictionary<(string Name, string? IncludingSource), LoadedInclude> _loaded = [];
    private readonly IShaderSourceProvider _provider;
    private readonly List<ShaderIncludeRecord> _records = [];

    /// <summary>Wraps the caller's borrowed provider for one compile request.</summary>
    /// <param name="provider">The caller's provider; it is never disposed here.</param>
    /// <exception cref="ArgumentNullException">The provider is null.</exception>
    internal ShaderIncludeRecorder(IShaderSourceProvider provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        _provider = provider;
    }

    /// <summary>Gets whether every include the compilation asked for loaded a usable source, so its result may be kept.</summary>
    internal bool IsComplete { get; private set; } = true;

    /// <summary>Gets the includes the compilation loaded, in the order it asked for them.</summary>
    internal ShaderIncludeRecord[] Records => [.. _records];

    /// <summary>Answers one include request of the native compiler and records it.</summary>
    /// <param name="name">The exact include directive operand.</param>
    /// <param name="includingSource">The canonical name of the including source.</param>
    /// <returns>The provider's source, unchanged.</returns>
    public ShaderSource Load(string name, string? includingSource)
    {
        LoadedInclude loaded;
        try
        {
            loaded = LoadOnce(name, includingSource);
        }
        catch
        {
            IsComplete = false;
            throw;
        }

        if (loaded.Text is { } text)
        {
            _records.Add(new ShaderIncludeRecord(name, includingSource, loaded.Source.Name, text));
        }
        else
        {
            IsComplete = false;
        }

        return loaded.Source;
    }

    /// <summary>Loads a recorded include again and compares its canonical name and text with the record.</summary>
    /// <param name="include">An include an earlier compilation loaded.</param>
    /// <returns>True when the provider returns the same canonical name and the same text; false otherwise or on failure.</returns>
    /// <remarks>
    ///     A provider failure is only a mismatch here: the compilation that follows asks again and reports it as an
    ///     uncached compilation would.
    /// </remarks>
    internal bool Reloads(ShaderIncludeRecord include)
    {
        try
        {
            var loaded = LoadOnce(include.Name, include.IncludingSource);
            return loaded.Text == include.Text &&
                   string.Equals(loaded.Source.Name, include.LoadedName, StringComparison.Ordinal);
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>Asks the provider once for each distinct request and remembers the answer for this request.</summary>
    /// <param name="name">The exact include directive operand.</param>
    /// <param name="includingSource">The canonical name of the including source.</param>
    /// <returns>The source and, when it is usable, the digest of its text.</returns>
    private LoadedInclude LoadOnce(string name, string? includingSource)
    {
        if (_loaded.TryGetValue((name, includingSource), out var loaded))
        {
            return loaded;
        }

        var source = _provider.Load(name, includingSource);
        loaded = new LoadedInclude(source, IsUsable(source) ? ShaderTextDigest.Compute(source.Text) : null);
        _loaded.Add((name, includingSource), loaded);
        return loaded;
    }

    /// <summary>Applies the include resolver's own admission, so an unusable source is never recorded as loaded.</summary>
    /// <param name="source">The provider's answer.</param>
    /// <returns>True when the source has a canonical name and text.</returns>
    private static bool IsUsable(ShaderSource? source)
    {
        return source is not null && !string.IsNullOrWhiteSpace(source.Name) && source.Text is not null;
    }

    /// <summary>One provider answer and the digest of its text, or null when the source is unusable.</summary>
    /// <param name="Source">The provider's answer.</param>
    /// <param name="Text">The digest of the text, or null.</param>
    private readonly record struct LoadedInclude(ShaderSource Source, ShaderTextDigest? Text);
}
