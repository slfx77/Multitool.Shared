// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using SharpGLTF.Schema2;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Shares exact timestamp bytes during one owned graph's animation construction.</summary>
/// <remarks>Accessors and samplers remain distinct. The scope owns its index; the graph owns the encoded bytes.</remarks>
internal sealed class SceneGltfAnimationInputs : IDisposable
{
    private readonly ModelRoot _model;
    private readonly Func<IReadOnlyList<float>, BufferView>? _previous;
    private readonly CancellationToken _token;
    private readonly Dictionary<ulong, List<BufferView>> _views = [];

    /// <summary>Installs a graph-local factory until this construction scope is disposed.</summary>
    /// <param name="model">The exclusively owned mutable output graph.</param>
    /// <param name="token">Cancels timestamp hashing, equality checks and copying.</param>
    internal SceneGltfAnimationInputs(ModelRoot model, CancellationToken token)
    {
        _model = model;
        _token = token;
        _previous = model.AnimationInputBufferFactory;
        model.AnimationInputBufferFactory = GetOrAdd;
    }

    /// <summary>Restores the previous factory and releases the lookup index while graph-owned bytes remain valid.</summary>
    public void Dispose()
    {
        _model.AnimationInputBufferFactory = _previous;
        _views.Clear();
    }

    /// <summary>Creates one unstrided owned timestamp view per bit-identical sequence, without merging accessors.</summary>
    /// <param name="times">The channel's already ordered timestamps; no caller storage is retained.</param>
    /// <returns>A graph-owned view containing exactly these little-endian Float32 bits.</returns>
    private BufferView GetOrAdd(IReadOnlyList<float> times)
    {
        _token.ThrowIfCancellationRequested();
        var byteCount = checked(times.Count * sizeof(float));
        var hash = Hash(times);
        if (_views.TryGetValue(hash, out var candidates))
        {
            for (var candidateIndex = 0; candidateIndex < candidates.Count; candidateIndex++)
            {
                var candidate = candidates[candidateIndex];
                if (Equal(times, candidate.Content.AsSpan()))
                {
                    return candidate;
                }
            }
        }

        var bytes = new byte[byteCount];
        for (var index = 0; index < times.Count; index++)
        {
            if ((index & 1023) == 0)
            {
                _token.ThrowIfCancellationRequested();
            }

            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(index * sizeof(float)),
                BitConverter.SingleToInt32Bits(times[index]));
        }

        _token.ThrowIfCancellationRequested();
        var view = _model.UseBufferView(bytes);
        if (candidates is null)
        {
            candidates = [];
            _views.Add(hash, candidates);
        }

        candidates.Add(view);
        return view;
    }

    /// <summary>Computes a lookup hint from the count and complete stored bits; equality remains authoritative.</summary>
    /// <param name="times">Stable timestamps for this synchronous factory call.</param>
    /// <returns>A bucket identifier that does not establish equality on its own.</returns>
    private ulong Hash(IReadOnlyList<float> times)
    {
        var hash = unchecked((14695981039346656037UL ^ (uint)times.Count) * 1099511628211UL);
        for (var index = 0; index < times.Count; index++)
        {
            if ((index & 1023) == 0)
            {
                _token.ThrowIfCancellationRequested();
            }

            hash = unchecked((hash ^ (uint)BitConverter.SingleToInt32Bits(times[index])) * 1099511628211UL);
        }

        _token.ThrowIfCancellationRequested();
        return hash;
    }

    /// <summary>Checks every stored bit, preserving signed zero and adjacent Float32 timestamps.</summary>
    /// <param name="times">Requested channel timestamps.</param>
    /// <param name="bytes">An already owned candidate's complete encoded view.</param>
    /// <returns>Whether both sequences are exactly identical.</returns>
    private bool Equal(IReadOnlyList<float> times, ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length != checked(times.Count * sizeof(float)))
        {
            return false;
        }

        for (var index = 0; index < times.Count; index++)
        {
            if ((index & 1023) == 0)
            {
                _token.ThrowIfCancellationRequested();
            }

            if (BitConverter.SingleToInt32Bits(times[index]) !=
                BinaryPrimitives.ReadInt32LittleEndian(bytes[(index * sizeof(float))..]))
            {
                return false;
            }
        }

        _token.ThrowIfCancellationRequested();
        return true;
    }
}
