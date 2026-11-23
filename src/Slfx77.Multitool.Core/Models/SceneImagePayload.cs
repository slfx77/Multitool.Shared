// SPDX-License-Identifier: 0BSD

using System.Security.Cryptography;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Owns exact encoded image bytes independently of a parser, source handle, or mutable caller buffer.</summary>
/// <remarks>Container labels and empty payloads are preserved without format admission or conversion.</remarks>
public sealed class SceneImagePayload
{
    /// <summary>The default maximum retained payload size, in bytes.</summary>
    public const int DefaultMaximumBytes = 512 * 1024 * 1024;

    private readonly byte[] _content;

    /// <summary>Checks the requested byte budget, copies the original bytes once, and hashes the owned copy.</summary>
    /// <param name="container">The nonblank source container label, preserved exactly.</param>
    /// <param name="content">The encoded source bytes, including an explicitly empty payload.</param>
    /// <param name="maximumBytes">A positive caller-selected limit checked before copying or hashing the content.</param>
    /// <exception cref="ArgumentException">The container label is null, empty, or whitespace.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The limit is not positive or the content exceeds it.</exception>
    public SceneImagePayload(string container, ReadOnlySpan<byte> content, int maximumBytes = DefaultMaximumBytes)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(container);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumBytes);
        if (content.Length > maximumBytes)
        {
            throw new ArgumentOutOfRangeException(nameof(content), "The image payload exceeds its byte budget.");
        }

        Container = container;
        _content = content.ToArray();
        Sha256 = Convert.ToHexStringLower(SHA256.HashData(_content));
    }

    /// <summary>The original container label without normalization.</summary>
    public string Container { get; }

    /// <summary>The exact number of retained encoded bytes.</summary>
    public int ByteLength => _content.Length;

    /// <summary>Provides a borrowed read-only view of the exact encoded bytes without allocating a copy.</summary>
    /// <remarks>The view retains no parser or stream and must not be used to mutate the owned storage.</remarks>
    public ReadOnlySpan<byte> Content => _content;

    /// <summary>The lowercase SHA-256 digest of the retained bytes, independent of the container label.</summary>
    public string Sha256 { get; }

    /// <summary>Returns an independent copy of the encoded bytes without exposing owned storage.</summary>
    /// <returns>The exact retained content in a caller-owned array.</returns>
    public byte[] CopyContent()
    {
        return (byte[])_content.Clone();
    }

    /// <summary>Writes the owned bytes without cloning them or closing the caller's destination.</summary>
    /// <param name="destination">The borrowed writable stream, which remains owned by the caller.</param>
    /// <param name="cancellationToken">Cancels before I/O or during the destination's asynchronous write.</param>
    /// <returns>Completion of the destination write, preserving its failure or cancellation.</returns>
    /// <exception cref="ArgumentNullException">The destination is null.</exception>
    /// <exception cref="OperationCanceledException">The supplied cancellation token was canceled.</exception>
    /// <remarks>Destination write errors propagate unchanged. No flush, rewind, or disposal is performed.</remarks>
    public ValueTask WriteToAsync(Stream destination, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(destination);
        cancellationToken.ThrowIfCancellationRequested();
        return destination.WriteAsync(_content.AsMemory(), cancellationToken);
    }
}
