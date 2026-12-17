// SPDX-License-Identifier: 0BSD

using Vortice.D3DCompiler;
using Vortice.Direct3D;

namespace Slfx77.Multitool.WinUI.Direct3D12.Shaders;

/// <summary>Keeps successfully compiled bytecode in process memory, so an identical later request skips the compiler.</summary>
/// <remarks>
///     <para>
///         Nothing is written to disk. A request is identical to a kept entry when its <see cref="ShaderBytecodeKey" />
///         is equal and every include the entry's compilation loaded loads again, through the request's provider, with
///         the same canonical name and the same text. The compiler reads nothing else, so it would produce the same
///         bytes, and the entry's bytes are returned instead. A request without a provider matches only an entry whose
///         compilation loaded no include.
///     </para>
///     <para>
///         Up to <see cref="VariantsPerKey" /> include variants are kept per key, and the least recently used entries are
///         evicted while the kept bytecode exceeds the capacity. A failed compilation is never kept. Every answer is a
///         new array, so no caller can change the kept bytes.
///     </para>
///     <para>
///         Safe from any thread. The lock covers only the tables, never a compilation or a provider call, so two racing
///         requests for one key may both compile; each returns correct bytes and one copy is kept.
///     </para>
/// </remarks>
internal sealed class ShaderBytecodeCache
{
    /// <summary>The kept bytecode allowed before the least recently used entries are evicted: 64 MiB.</summary>
    internal const long DefaultCapacityBytes = 64L * 1024 * 1024;

    /// <summary>The include variants kept for one key; another variant evicts the oldest.</summary>
    internal const int VariantsPerKey = 8;

    private readonly long _capacityBytes;
    private readonly ShaderBytecodeCompilation _compile;
    private readonly Dictionary<ShaderBytecodeKey, List<Entry>> _entries = [];
    private readonly Lock _gate = new();
    private readonly LinkedList<Entry> _recency = new();
    private long _compilations;
    private long _hits;
    private long _retainedBytes;

    /// <summary>Creates an empty cache over one compilation function.</summary>
    /// <param name="compile">The compilation run on a miss; the native compiler in production, a stand-in in tests.</param>
    /// <param name="capacityBytes">The kept bytecode allowed before eviction.</param>
    /// <exception cref="ArgumentNullException">The compilation function is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The capacity is not positive.</exception>
    internal ShaderBytecodeCache(ShaderBytecodeCompilation compile, long capacityBytes = DefaultCapacityBytes)
    {
        ArgumentNullException.ThrowIfNull(compile);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacityBytes);
        _compile = compile;
        _capacityBytes = capacityBytes;
    }

    /// <summary>Gets the counts so far and what is kept now.</summary>
    internal ShaderBytecodeCacheStatistics Statistics
    {
        get
        {
            lock (_gate)
            {
                return new ShaderBytecodeCacheStatistics(Interlocked.Read(ref _compilations),
                    Interlocked.Read(ref _hits), _recency.Count, _retainedBytes);
            }
        }
    }

    /// <summary>Returns a copy of kept bytecode for an identical earlier request, or compiles and keeps the result.</summary>
    /// <param name="source">The validated root text and its canonical name.</param>
    /// <param name="entryPoint">The exact entry point.</param>
    /// <param name="profile">The exact compiler profile.</param>
    /// <param name="includes">The caller's include provider, or null to disallow includes.</param>
    /// <param name="macros">The definitions in caller order.</param>
    /// <param name="flags">The exact compile flags.</param>
    /// <param name="cancellationToken">Passed to a compilation; a hit returns without one.</param>
    /// <returns>Bytecode owned by the caller.</returns>
    /// <remarks>Compilation failures propagate unchanged and leave nothing kept.</remarks>
    internal byte[] GetOrCompile(ShaderSource source, string entryPoint, string profile,
        IShaderSourceProvider? includes, ShaderMacro[] macros, ShaderFlags flags, CancellationToken cancellationToken)
    {
        var key = ShaderBytecodeKey.Create(source, entryPoint, profile, macros, flags);
        var recorder = includes is null ? null : new ShaderIncludeRecorder(includes);
        foreach (var candidate in Snapshot(key))
        {
            if (candidate.Matches(recorder))
            {
                Touch(candidate);
                Interlocked.Increment(ref _hits);
                return candidate.Bytecode.AsSpan().ToArray();
            }
        }

        var bytecode = _compile(source, entryPoint, profile, recorder, macros, flags, cancellationToken);
        Interlocked.Increment(ref _compilations);
        if (recorder is null || recorder.IsComplete)
        {
            Keep(new Entry(key, recorder?.Records ?? [], bytecode.AsSpan().ToArray()));
        }

        return bytecode;
    }

    /// <summary>Copies the variants kept for a key, so they can be checked against the provider outside the lock.</summary>
    /// <param name="key">The request identity.</param>
    /// <returns>The kept variants, oldest first, or none.</returns>
    private Entry[] Snapshot(ShaderBytecodeKey key)
    {
        lock (_gate)
        {
            return _entries.TryGetValue(key, out var variants) ? [.. variants] : [];
        }
    }

    /// <summary>Marks an entry as the most recently used, unless it was evicted meanwhile.</summary>
    /// <param name="entry">The entry that answered a request.</param>
    private void Touch(Entry entry)
    {
        lock (_gate)
        {
            if (entry.Node.List is not null)
            {
                _recency.Remove(entry.Node);
                _recency.AddLast(entry.Node);
            }
        }
    }

    /// <summary>Keeps a new entry, then evicts until the per-key and total bounds hold.</summary>
    /// <param name="entry">An entry built from a successful compilation.</param>
    private void Keep(Entry entry)
    {
        if (entry.Bytecode.Length > _capacityBytes)
        {
            return;
        }

        lock (_gate)
        {
            if (_entries.TryGetValue(entry.Key, out var variants))
            {
                foreach (var existing in variants)
                {
                    if (existing.HasIncludes(entry.Includes))
                    {
                        // A racing compilation of the same request already kept these bytes.
                        return;
                    }
                }

                if (variants.Count >= VariantsPerKey)
                {
                    Evict(variants[0]);
                }
            }

            if (!_entries.TryGetValue(entry.Key, out variants))
            {
                variants = [];
                _entries.Add(entry.Key, variants);
            }

            variants.Add(entry);
            _recency.AddLast(entry.Node);
            _retainedBytes += entry.Bytecode.Length;
            while (_retainedBytes > _capacityBytes && _recency.First is { } least)
            {
                Evict(least.Value);
            }
        }
    }

    /// <summary>Removes one entry from the recency list and its key's variants; the caller holds the lock.</summary>
    /// <param name="entry">A kept entry.</param>
    private void Evict(Entry entry)
    {
        _recency.Remove(entry.Node);
        _retainedBytes -= entry.Bytecode.Length;
        var variants = _entries[entry.Key];
        variants.Remove(entry);
        if (variants.Count == 0)
        {
            _entries.Remove(entry.Key);
        }
    }

    /// <summary>One kept compilation: its request identity, the includes it loaded and a private copy of its bytecode.</summary>
    private sealed class Entry
    {
        /// <summary>Retains a private copy of a successful compilation.</summary>
        /// <param name="key">The request identity.</param>
        /// <param name="includes">The includes the compilation loaded, in order.</param>
        /// <param name="bytecode">A copy no caller can reach.</param>
        internal Entry(ShaderBytecodeKey key, ShaderIncludeRecord[] includes, byte[] bytecode)
        {
            Key = key;
            Includes = includes;
            Bytecode = bytecode;
            Node = new LinkedListNode<Entry>(this);
        }

        /// <summary>Gets the request identity.</summary>
        internal ShaderBytecodeKey Key { get; }

        /// <summary>Gets the includes the compilation loaded, in order.</summary>
        internal ShaderIncludeRecord[] Includes { get; }

        /// <summary>Gets the kept bytecode, never handed out directly.</summary>
        internal byte[] Bytecode { get; }

        /// <summary>Gets this entry's place in the recency list.</summary>
        internal LinkedListNode<Entry> Node { get; }

        /// <summary>Checks every recorded include against the request's provider.</summary>
        /// <param name="recorder">The request's include loads, or null when the request has no provider.</param>
        /// <returns>True when the compilation would read exactly what this entry's compilation read.</returns>
        internal bool Matches(ShaderIncludeRecorder? recorder)
        {
            if (Includes.Length == 0)
            {
                return true;
            }

            if (recorder is null)
            {
                return false;
            }

            foreach (var include in Includes)
            {
                if (!recorder.Reloads(include))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Compares the recorded includes of two compilations of one key.</summary>
        /// <param name="includes">The other compilation's includes.</param>
        /// <returns>True when both loaded the same includes in the same order.</returns>
        internal bool HasIncludes(ShaderIncludeRecord[] includes)
        {
            return Includes.AsSpan().SequenceEqual(includes);
        }
    }
}
