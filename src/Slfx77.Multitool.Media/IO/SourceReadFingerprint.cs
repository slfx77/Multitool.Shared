using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace Slfx77.Multitool.Media.IO;

/// <summary>Hashes an ordered transcript of the exact primary and companion bytes supplied to decoders.</summary>
/// <remarks>
///     The caller serializes access. Each entry contains a little-endian UTF-8 identity length, the identity,
///     a little-endian 64-bit payload length, and the payload SHA-256. Repeated reads remain separate entries.
///     Payload buffers are never retained. Exceeding a transcript limit disables the fingerprint, not decoding.
///     This records observed reads; it does not freeze files or discover dependencies that were not read.
///     Stream observations use a separate framing domain and enter the transcript when disposed. Serialize all
///     operations, including asynchronous reads and disposal. Nested observations follow disposal order, with
///     ordinary records interleaved at their call sites; read segmentation can produce conservative cache misses.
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
    private bool _complete;
    private byte[]? _digest;
    private bool _disposed;
    private int _openObservations;
    private IncrementalHash? _transcript;
    private bool _unavailable;

    /// <summary>Starts a versioned SHA-256 transcript with cancellation shared by its source reads.</summary>
    /// <param name="cancellationToken">Cancellation checked before and after reads and between hash chunks.</param>
    public SourceReadFingerprint(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _cancellationToken = cancellationToken;
        _transcript = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        _transcript.AppendData("Multitool.SourceReadFingerprint.v1\0"u8);
    }

    /// <summary>Gets the number of successfully recorded reads, never exceeding <see cref="MaximumReads" />.</summary>
    public int Count { get; private set; }

    /// <summary>Releases the incremental hash; repeated disposal is harmless.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _transcript?.Dispose();
        _transcript = null;
        _digest = null;
        _disposed = true;
    }

    /// <summary>Records one exact byte sequence and its identity without retaining either input.</summary>
    /// <param name="identity">An ordinal source identity, such as the full path of the file read.</param>
    /// <param name="bytes">The same raw bytes that will be supplied to the decoder.</param>
    /// <exception cref="ArgumentNullException"><paramref name="identity" /> is null.</exception>
    /// <exception cref="InvalidOperationException">The transcript has already been completed.</exception>
    /// <exception cref="ObjectDisposedException">The transcript has been disposed.</exception>
    /// <exception cref="OperationCanceledException">The supplied cancellation token is canceled.</exception>
    /// <remarks>Oversized or invalid UTF-16 identities make completion unavailable rather than replacing characters.</remarks>
    public void Record(string identity, ReadOnlySpan<byte> bytes)
    {
        var encodedIdentity = EncodeRecordIdentity(identity);
        if (encodedIdentity is null)
        {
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
        AppendRecord(encodedIdentity, bytes.Length, payloadDigest);
    }

    /// <summary>Records an internally observed complete payload without retaining its encoded bytes.</summary>
    /// <param name="identity">The same ordinal identity used by an ordinary byte record.</param>
    /// <param name="length">The complete number of raw bytes included in the supplied digest.</param>
    /// <param name="payloadDigest">The SHA-256 of those raw bytes, including encoding markers and invalid sequences.</param>
    /// <exception cref="ArgumentOutOfRangeException">The length is negative.</exception>
    /// <exception cref="ArgumentException">The digest is not exactly 32 bytes.</exception>
    /// <remarks>
    ///     The caller publishes only after a successful complete read. This uses the ordinary record domain,
    ///     not the separate decoder-observation domain, and applies identical identity and entry admission.
    /// </remarks>
    internal void RecordDigest(string identity, long length, ReadOnlySpan<byte> payloadDigest)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        if (payloadDigest.Length != 32)
        {
            throw new ArgumentException("A payload digest must be SHA-256.", nameof(payloadDigest));
        }

        var encodedIdentity = EncodeRecordIdentity(identity);
        if (encodedIdentity is not null)
        {
            AppendRecord(encodedIdentity, length, payloadDigest);
        }
    }

    /// <summary>Applies the ordinary record lifetime, entry and strict identity checks before publication.</summary>
    /// <param name="identity">The caller's ordinal identity, without path normalization or character replacement.</param>
    /// <returns>Owned UTF-8 identity bytes, or null when the transcript is unavailable.</returns>
    /// <exception cref="InvalidOperationException">The transcript has already been completed.</exception>
    /// <exception cref="ObjectDisposedException">The transcript has been disposed.</exception>
    private byte[]? EncodeRecordIdentity(string identity)
    {
        ThrowIfCancellationRequested();
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_complete)
        {
            throw new InvalidOperationException("The source-read transcript has already been completed.");
        }

        ArgumentNullException.ThrowIfNull(identity);
        if (_unavailable)
        {
            return null;
        }

        if (Count + _openObservations >= MaximumReads || identity.Length > MaximumIdentityBytes)
        {
            MakeUnavailable();
            return null;
        }

        try
        {
            if (IdentityEncoding.GetByteCount(identity) > MaximumIdentityBytes)
            {
                MakeUnavailable();
                return null;
            }

            return IdentityEncoding.GetBytes(identity);
        }
        catch (EncoderFallbackException)
        {
            MakeUnavailable();
            return null;
        }
    }

    /// <summary>Appends one fully admitted payload using the unchanged version-one byte-record framing.</summary>
    /// <param name="encodedIdentity">Strict UTF-8 bytes admitted for this serialized operation.</param>
    /// <param name="length">The complete nonnegative raw payload length.</param>
    /// <param name="payloadDigest">The complete 32-byte SHA-256 payload digest.</param>
    private void AppendRecord(byte[] encodedIdentity, long length, ReadOnlySpan<byte> payloadDigest)
    {
        ThrowIfCancellationRequested();

        Span<byte> lengthBytes = stackalloc byte[8];
        BinaryPrimitives.WriteUInt32LittleEndian(lengthBytes, (uint)encodedIdentity.Length);
        _transcript!.AppendData(lengthBytes[..4]);
        _transcript.AppendData(encodedIdentity);
        BinaryPrimitives.WriteUInt64LittleEndian(lengthBytes, (ulong)length);
        _transcript.AppendData(lengthBytes);
        _transcript.AppendData(payloadDigest);
        Count++;
        ThrowIfCancellationRequested();
    }

    /// <summary>Observes decoder reads directly without copying or rereading the source payload.</summary>
    /// <param name="identity">The ordinal identity of the retained source or bounded source range.</param>
    /// <param name="stream">A readable, seekable input whose cursor is exclusively used through the result.</param>
    /// <param name="leaveOpen">True keeps the input caller-owned; false closes it even if observer creation fails.</param>
    /// <returns>A read-only stream that contributes one entry when disposed, including empty and EOF reads.</returns>
    /// <exception cref="ArgumentException">The input is not readable and seekable.</exception>
    /// <exception cref="ArgumentNullException">The identity or input is null.</exception>
    /// <exception cref="InvalidOperationException">The transcript was completed.</exception>
    /// <exception cref="ObjectDisposedException">The transcript was disposed.</exception>
    /// <exception cref="OperationCanceledException">The transcript token is canceled.</exception>
    /// <remarks>
    ///     The digest includes initial length and position and the offsets, counts, and exact bytes returned by
    ///     successful reads. It excludes unread bytes and does not promise an immutable external file snapshot.
    ///     Read, seek, or input-disposal failures disable persistence. Dispose all observers before completing.
    ///     Disposing this transcript does not dispose its observers; later observer reads fail, and the caller
    ///     must still dispose each observer to close owned inputs. Await pending reads before either disposal.
    /// </remarks>
    public Stream ObserveReads(string identity, Stream stream, bool leaveOpen = false)
    {
        return ObserveReadsCore(identity, stream, null, leaveOpen);
    }

    /// <summary>Observes seekable or forward-only decoder input without buffering or rereading its payload.</summary>
    /// <param name="identity">Exact source occurrence or retained source-range identity.</param>
    /// <param name="stream">Readable input exclusively consumed through the returned observer.</param>
    /// <param name="knownLength">Captured sequence extent; forward-only input must begin at logical offset zero.</param>
    /// <param name="leaveOpen">True keeps the input caller-owned; false closes it even when admission fails.</param>
    /// <returns>
    ///     An owning read observer; forward-only sources remain nonseekable and report logical position and captured
    ///     length.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">The captured length is negative.</exception>
    /// <exception cref="IOException">A seekable source disagrees with the captured length.</exception>
    /// <remarks>
    ///     Seekable input retains the established transcript encoding. Forward-only observations use a
    ///     distinct framing domain, captured extent and incremented offsets, without querying source length or position.
    ///     Consumed bytes beyond the extent and observed premature EOF invalidate the transcript and fail the read.
    ///     Unread tails are permitted: this fingerprints the decoder's actual read decisions, not an entire file.
    /// </remarks>
    public Stream ObserveReads(string identity, Stream stream, long knownLength, bool leaveOpen = false)
    {
        return ObserveReadsCore(identity, stream, knownLength, leaveOpen);
    }

    /// <summary>Applies shared entry, identity and ownership admission before creating either stream observation mode.</summary>
    /// <param name="identity">The source occurrence encoded into the completed parent entry.</param>
    /// <param name="stream">Exclusively borrowed readable input.</param>
    /// <param name="knownLength">Optional captured extent enabling bounded forward-only observation.</param>
    /// <param name="leaveOpen">Whether the caller retains disposal ownership.</param>
    /// <returns>An observer reserving one parent transcript entry until its disposal.</returns>
    private SourceReadObservationStream ObserveReadsCore(string identity, Stream stream, long? knownLength,
        bool leaveOpen)
    {
        ArgumentNullException.ThrowIfNull(stream);
        try
        {
            ThrowIfCancellationRequested();
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_complete)
            {
                throw new InvalidOperationException("The source-read transcript has already been completed.");
            }

            ArgumentNullException.ThrowIfNull(identity);
            if (knownLength is { } extent)
            {
                ArgumentOutOfRangeException.ThrowIfNegative(extent, nameof(knownLength));
            }

            if (!stream.CanRead || (!stream.CanSeek && knownLength is null))
            {
                throw new ArgumentException("Observed sources must be readable and seekable.", nameof(stream));
            }

            var encodedIdentity = EncodeObservationIdentity(identity);
            var observer = new SourceReadObservationStream(this, stream, encodedIdentity, leaveOpen, knownLength,
                _cancellationToken);
            _openObservations++;
            return observer;
        }
        catch
        {
            DisableObservation();
            if (!leaveOpen)
            {
                try
                {
                    stream.Dispose();
                }
                catch
                {
                    /* Preserve the failure that prevented observation. */
                }
            }

            throw;
        }
    }

    /// <summary>Admits a bounded identity without changing the established span-record encoding.</summary>
    /// <param name="identity">The validated non-null stream identity.</param>
    /// <returns>Strict UTF-8 bytes, or null when the transcript can no longer be persisted.</returns>
    private byte[]? EncodeObservationIdentity(string identity)
    {
        if (_unavailable)
        {
            return null;
        }

        if (Count + _openObservations >= MaximumReads || identity.Length > MaximumIdentityBytes)
        {
            DisableObservation();
            return null;
        }

        try
        {
            if (IdentityEncoding.GetByteCount(identity) <= MaximumIdentityBytes)
            {
                return IdentityEncoding.GetBytes(identity);
            }
        }
        catch (EncoderFallbackException)
        {
            /* Invalid identities must never alias replacement characters. */
        }

        DisableObservation();
        return null;
    }

    /// <summary>Rejects observer reads after parent disposal and keeps parent cancellation effective.</summary>
    internal void CheckObservationLifetime()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ThrowIfCancellationRequested();
    }

    /// <summary>Disables a failed observation without masking its original IO or cancellation exception.</summary>
    internal void DisableObservation()
    {
        if (_complete || _disposed)
        {
            return;
        }

        _unavailable = true;
        _digest = null;
        _transcript?.Dispose();
        _transcript = null;
    }

    /// <summary>Releases an observer admission and records its completed digest in disposal order.</summary>
    /// <param name="identity">Admitted identity bytes, or null when persistence was disabled.</param>
    /// <param name="digest">Completed stream transcript, or null when a read or disposal failed.</param>
    internal void FinishObservation(byte[]? identity, byte[]? digest)
    {
        _openObservations--;
        if (_disposed || _unavailable)
        {
            return;
        }

        if (identity is null || digest is null || _cancellationToken.IsCancellationRequested)
        {
            DisableObservation();
            return;
        }

        Span<byte> marker = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(marker, uint.MaxValue);
        _transcript!.AppendData(marker);
        BinaryPrimitives.WriteUInt32LittleEndian(marker, (uint)identity.Length);
        _transcript.AppendData(marker);
        _transcript.AppendData(identity);
        _transcript.AppendData(digest);
        Count++;
    }

    /// <summary>Closes the transcript and returns an independently owned SHA-256 digest, or null when unavailable.</summary>
    /// <returns>A fresh 32-byte digest on each call, or null if a read or identity limit was exceeded.</returns>
    /// <exception cref="ObjectDisposedException">The transcript has been disposed.</exception>
    /// <exception cref="OperationCanceledException">The supplied cancellation token is canceled.</exception>
    /// <exception cref="InvalidOperationException">An observed stream remains open.</exception>
    public byte[]? Complete()
    {
        ThrowIfCancellationRequested();
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_openObservations != 0)
        {
            throw new InvalidOperationException(
                "Dispose observed streams before completing the source-read transcript.");
        }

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
    public void ThrowIfCancellationRequested()
    {
        _cancellationToken.ThrowIfCancellationRequested();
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
