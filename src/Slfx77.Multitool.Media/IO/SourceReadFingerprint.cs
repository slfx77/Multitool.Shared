using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace Slfx77.Multitool.Media.IO;

/// <summary>Hashes an ordered transcript of the exact primary and companion bytes supplied to decoders.</summary>
/// <remarks>
/// The caller serializes access. Each entry contains a little-endian UTF-8 identity length, the identity,
/// a little-endian 64-bit payload length, and the payload SHA-256. Repeated reads remain separate entries.
/// Payload buffers are never retained. Exceeding a transcript limit disables the fingerprint, not decoding.
/// This records observed reads; it does not freeze files or discover dependencies that were not read.
/// </remarks>
public sealed class SourceReadFingerprint : IDisposable
{
    /// <summary>The maximum number of reads admitted to one transcript.</summary>
    public const int MaximumReads = 4096;

    /// <summary>The maximum encoded UTF-8 byte length of one read identity.</summary>
    public const int MaximumIdentityBytes = 64 * 1024;

    private const int HashChunkBytes = 64 * 1024;
    private static readonly UTF8Encoding IdentityEncoding = new(false, true);
    private readonly CancellationToken _cancellationToken;
    private IncrementalHash? _transcript;
    private byte[]? _digest;
    private bool _unavailable;
    private bool _complete;
    private bool _disposed;

    /// <summary>Starts a versioned SHA-256 transcript with cancellation shared by its source reads.</summary>
    /// <param name="cancellationToken">Cancellation checked before and after reads and between hash chunks.</param>
    public SourceReadFingerprint(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _cancellationToken = cancellationToken;
        _transcript = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        _transcript.AppendData("Multitool.SourceReadFingerprint.v1\0"u8);
    }

    /// <summary>Gets the number of successfully recorded reads, never exceeding <see cref="MaximumReads"/>.</summary>
    public int Count { get; private set; }

    /// <summary>Records one exact byte sequence and its identity without retaining either input.</summary>
    /// <param name="identity">An ordinal source identity, such as the full path of the file read.</param>
    /// <param name="bytes">The same raw bytes that will be supplied to the decoder.</param>
    /// <exception cref="ArgumentNullException"><paramref name="identity"/> is null.</exception>
    /// <exception cref="InvalidOperationException">The transcript has already been completed.</exception>
    /// <exception cref="ObjectDisposedException">The transcript has been disposed.</exception>
    /// <exception cref="OperationCanceledException">The supplied cancellation token is canceled.</exception>
    /// <remarks>Oversized or invalid UTF-16 identities make completion unavailable rather than replacing characters.</remarks>
    public void Record(string identity, ReadOnlySpan<byte> bytes)
    {
        ThrowIfCancellationRequested();
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_complete) throw new InvalidOperationException("The source-read transcript has already been completed.");
        ArgumentNullException.ThrowIfNull(identity);
        if (_unavailable) return;
        if (Count == MaximumReads || identity.Length > MaximumIdentityBytes)
        {
            MakeUnavailable();
            return;
        }

        byte[] encodedIdentity;
        try
        {
            if (IdentityEncoding.GetByteCount(identity) > MaximumIdentityBytes)
            {
                MakeUnavailable();
                return;
            }
            encodedIdentity = IdentityEncoding.GetBytes(identity);
        }
        catch (EncoderFallbackException)
        {
            MakeUnavailable();
            return;
        }

        using var payload = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        for (var offset = 0; offset < bytes.Length;)
        {
            ThrowIfCancellationRequested();
            var length = Math.Min(HashChunkBytes, bytes.Length - offset);
            payload.AppendData(bytes.Slice(offset, length));
            offset += length;
        }
        Span<byte> payloadDigest = stackalloc byte[32];
        payload.GetHashAndReset(payloadDigest);
        ThrowIfCancellationRequested();

        Span<byte> lengthBytes = stackalloc byte[8];
        BinaryPrimitives.WriteUInt32LittleEndian(lengthBytes, (uint)encodedIdentity.Length);
        _transcript!.AppendData(lengthBytes[..4]);
        _transcript.AppendData(encodedIdentity);
        BinaryPrimitives.WriteUInt64LittleEndian(lengthBytes, (ulong)bytes.Length);
        _transcript.AppendData(lengthBytes);
        _transcript.AppendData(payloadDigest);
        Count++;
        ThrowIfCancellationRequested();
    }

    /// <summary>Closes the transcript and returns an independently owned SHA-256 digest, or null when unavailable.</summary>
    /// <returns>A fresh 32-byte digest on each call, or null if a read or identity limit was exceeded.</returns>
    /// <exception cref="ObjectDisposedException">The transcript has been disposed.</exception>
    /// <exception cref="OperationCanceledException">The supplied cancellation token is canceled.</exception>
    public byte[]? Complete()
    {
        ThrowIfCancellationRequested();
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!_complete)
        {
            _digest = _unavailable ? null : _transcript!.GetHashAndReset();
            _transcript?.Dispose();
            _transcript = null;
            _complete = true;
        }
        var result = _digest?.ToArray();
        ThrowIfCancellationRequested();
        return result;
    }

    /// <summary>Checks the token shared by hashing, file reads, and text decoding, including unavailable transcripts.</summary>
    /// <exception cref="OperationCanceledException">The supplied cancellation token is canceled.</exception>
    public void ThrowIfCancellationRequested() => _cancellationToken.ThrowIfCancellationRequested();

    /// <summary>Releases the incremental hash; repeated disposal is harmless.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _transcript?.Dispose();
        _transcript = null;
        _digest = null;
        _disposed = true;
    }

    /// <summary>Disables persistence after an unsupported transcript while keeping cancellation effective.</summary>
    private void MakeUnavailable()
    {
        _unavailable = true;
        _transcript?.Dispose();
        _transcript = null;
        ThrowIfCancellationRequested();
    }
}
