// SPDX-License-Identifier: 0BSD

using System.Security.Cryptography;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Shares exact encoded image storage within one graph without merging image or sampler identities.</summary>
/// <remarks>
///     The graph owns the returned arrays; neither this pool nor its callers may mutate them. Hashes only select
///     candidates: complete byte equality is required before reuse. Storage is at most the admitted image payloads
///     plus one small index entry per unique payload, and no state survives independently of the graph build.
/// </remarks>
internal sealed class SceneGltfImagePayloads
{
    private const int ChunkBytes = 64 * 1024;
    private readonly Dictionary<string, List<byte[]>> _payloads = new(StringComparer.Ordinal);

    /// <summary>Copies an immutable legacy image only when its exact encoded payload is not already owned.</summary>
    /// <param name="source">The source image, which retains its independent name and metadata.</param>
    /// <param name="cancellationToken">Cancels bounded hashing and comparison before storage is published.</param>
    /// <returns>An owned canonical payload; source memory is never exposed to the mutable output graph.</returns>
    internal byte[] CopyOrReuse(SceneImage source, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        // Preserve the original rejection of source-form images requiring explicit lowering.
        if (source.Source is not null)
        {
            return source.CopyContent();
        }

        return GetOrAdd(source.LegacyContent, null, cancellationToken);
    }

    /// <summary>Transfers an already encoded owned payload without allocating a second copy.</summary>
    /// <param name="content">An array whose caller relinquishes all writes.</param>
    /// <param name="cancellationToken">Cancels bounded hashing and comparison before storage is published.</param>
    /// <returns>The supplied payload or an already owned byte-identical payload.</returns>
    internal byte[] ReuseOwned(byte[] content, CancellationToken cancellationToken)
    {
        return GetOrAdd(content, content, cancellationToken);
    }

    /// <summary>Uses a hash bucket only as a lookup aid and retains complete equality as the sharing proof.</summary>
    /// <param name="content">Stable encoded bytes to compare.</param>
    /// <param name="owned">Their exact owned array, or null when a copy is required on a miss.</param>
    /// <param name="cancellationToken">Cancels each bounded hashing and comparison step.</param>
    /// <returns>One canonical array for these exact bytes within this build.</returns>
    private byte[] GetOrAdd(ReadOnlySpan<byte> content, byte[]? owned, CancellationToken cancellationToken)
    {
        var key = Hash(content, cancellationToken);
        if (_payloads.TryGetValue(key, out var candidates))
        {
            foreach (var candidate in candidates)
            {
                if (Equal(content, candidate, cancellationToken))
                {
                    return candidate;
                }
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        var result = owned ?? content.ToArray();
        cancellationToken.ThrowIfCancellationRequested();
        if (candidates is null)
        {
            candidates = [];
            _payloads.Add(key, candidates);
        }

        candidates.Add(result);
        return result;
    }

    /// <summary>Hashes encoded bytes in bounded chunks without allocating an encoded copy.</summary>
    /// <param name="content">Stable bytes, independent of labels or rendering interpretation.</param>
    /// <param name="cancellationToken">Cancels before each bounded hash update and before returning the key.</param>
    /// <returns>A bucket key, never sufficient by itself to establish equality.</returns>
    private static string Hash(ReadOnlySpan<byte> content, CancellationToken cancellationToken)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        while (!content.IsEmpty)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var count = Math.Min(ChunkBytes, content.Length);
            hash.AppendData(content[..count]);
            content = content[count..];
        }

        cancellationToken.ThrowIfCancellationRequested();
        return Convert.ToHexString(hash.GetHashAndReset());
    }

    /// <summary>Compares complete encoded content while observing cancellation between bounded chunks.</summary>
    /// <param name="left">The requested encoded bytes.</param>
    /// <param name="right">One already owned candidate.</param>
    /// <param name="cancellationToken">Cancels bounded comparisons, including a complete matching result.</param>
    /// <returns>Whether the complete byte sequences agree exactly.</returns>
    private static bool Equal(ReadOnlySpan<byte> left, ReadOnlySpan<byte> right,
        CancellationToken cancellationToken)
    {
        if (left.Length != right.Length)
        {
            return false;
        }

        while (!left.IsEmpty)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var count = Math.Min(ChunkBytes, left.Length);
            if (!left[..count].SequenceEqual(right[..count]))
            {
                return false;
            }

            left = left[count..];
            right = right[count..];
        }

        cancellationToken.ThrowIfCancellationRequested();
        return true;
    }
}
