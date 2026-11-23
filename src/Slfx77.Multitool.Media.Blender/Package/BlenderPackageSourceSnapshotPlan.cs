// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Inspection.Dump;

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>Factors repeated immutable payload identities while retaining an exact, bounded schema-v1 replay.</summary>
internal sealed class BlenderPackageSourceSnapshotPlan
{
    internal const string StructurePath = "source/model-document.structure.bin";
    internal const string PayloadPrefix = "source/model-document.payload-";
    internal const string Encoding = "image-payload-null-spans/1";
    private const int MaximumReferences = 16384;

    private BlenderPackageSourceSnapshotPlan(IReadOnlyList<BlenderPackageEntry> entries,
        IReadOnlyList<long> lengths, long logicalBytes)
    {
        Entries = entries;
        Lengths = lengths;
        LogicalBytes = logicalBytes;
    }

    internal IReadOnlyList<BlenderPackageEntry> Entries { get; }
    internal IReadOnlyList<long> Lengths { get; }
    internal long LogicalBytes { get; }
    internal long PhysicalBytes => Lengths.Sum();

    /// <summary>Counts actual converter bytes and identities without files, payload copies or reconstructed JSON.</summary>
    internal static BlenderPackageSourceSnapshotPlan Create(ModelDocument document, long maximumPhysicalBytes,
        CancellationToken token)
    {
        if (maximumPhysicalBytes is < 1 or > BlenderPackageSourceSnapshot.MaximumBytes)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumPhysicalBytes));
        }

        var payloads = new List<Payload>();
        var references = new List<Reference>();
        var identities = new Dictionary<SceneImagePayload, int>(ReferenceEqualityComparer.Instance);
        long payloadBytes = 0, logicalExtra = 0;
        using var structure = new HashingCounter(maximumPhysicalBytes, token);
        ModelDocumentJsonWriter.WriteWithImagePayloadPlaceholders(structure, document, (payload, offset) =>
        {
            if (references.Count == MaximumReferences)
            {
                throw new NotSupportedException("Original source snapshot exceeds 16384 payload references.");
            }

            if (!identities.TryGetValue(payload, out var index))
            {
                index = payloads.Count;
                using var value = new HashingCounter(BlenderPackageSourceSnapshot.MaximumBytes, token);
                ModelDocumentJsonWriter.WriteImagePayload(value, payload, token);
                var path = PayloadPrefix + index.ToString("D5", CultureInfo.InvariantCulture) + ".bin";
                payloads.Add(new Payload(payload, path, value.Length, value.FinishHash()));
                identities.Add(payload, index);
                payloadBytes = checked(payloadBytes + value.Length);
            }

            if (offset < 0 || (references.Count > 0 && offset < references[^1].Offset + 4))
            {
                throw new InvalidDataException("Source dump returned overlapping payload placeholders.");
            }

            references.Add(new Reference(offset, index));
            logicalExtra = checked(logicalExtra + payloads[index].ByteLength - 4);
            RequireLogical(checked(structure.Length + logicalExtra));
            RequirePhysical(checked(structure.Length + payloadBytes), maximumPhysicalBytes);
        }, token);
        var logicalBytes = checked(structure.Length + logicalExtra);
        RequireLogical(logicalBytes);
        RequirePhysical(checked(structure.Length + payloadBytes), maximumPhysicalBytes);
        var structureBytes = structure.Length;
        var structureHash = structure.FinishHash();
        Func<Stream, CancellationToken, ValueTask> indexWrite = (stream, ct) =>
        {
            WriteIndex(stream, logicalBytes, structureBytes, structureHash, payloads, references, ct);
            return ValueTask.CompletedTask;
        };
        using var indexCounter = new BlenderPackageCountingStream(BlenderPackageSourceSnapshot.MaximumJsonBytes, token);
        WriteIndex(indexCounter, logicalBytes, structureBytes, structureHash, payloads, references, token);
        RequirePhysical(checked(indexCounter.Length + structureBytes + payloadBytes), maximumPhysicalBytes);
        var entries = new List<BlenderPackageEntry>
        {
            new(BlenderPackageSourceSnapshot.EntryName, indexWrite, false),
            new(StructurePath, (stream, ct) =>
            {
                var ordinal = 0;
                ModelDocumentJsonWriter.WriteWithImagePayloadPlaceholders(stream, document, (payload, offset) =>
                {
                    if (ordinal >= references.Count || references[ordinal].Offset != offset ||
                        !ReferenceEquals(payloads[references[ordinal].PayloadIndex].Value, payload))
                    {
                        throw new InvalidDataException(
                            "Source snapshot payload identity or order changed after measurement.");
                    }

                    ordinal++;
                }, ct);
                if (ordinal != references.Count)
                {
                    throw new InvalidDataException("Source snapshot payload count changed after measurement.");
                }

                return ValueTask.CompletedTask;
            }, false)
        };
        var lengths = new List<long> { indexCounter.Length, structureBytes };
        foreach (var payload in payloads)
        {
            entries.Add(new BlenderPackageEntry(payload.Path, (stream, ct) =>
            {
                ModelDocumentJsonWriter.WriteImagePayload(stream, payload.Value, ct);
                return ValueTask.CompletedTask;
            }, false));
            lengths.Add(payload.ByteLength);
        }

        return new BlenderPackageSourceSnapshotPlan(entries.AsReadOnly(), lengths.AsReadOnly(), logicalBytes);
    }

    private static void RequireLogical(long length)
    {
        if (length > BlenderPackageSourceSnapshot.MaximumBytes)
        {
            throw new NotSupportedException(
                $"Original source snapshot logical replay exceeds the unchanged {BlenderPackageSourceSnapshot.MaximumBytes}-byte limit (at least {length} bytes).");
        }
    }

    private static void RequirePhysical(long length, long maximum)
    {
        if (length > maximum)
        {
            throw new NotSupportedException(
                $"Identity-factored source snapshot exceeds its remaining {maximum}-byte physical allowance (at least {length} bytes).");
        }
    }

    private static void WriteIndex(Stream stream, long logicalBytes, long structureBytes, string structureHash,
        IReadOnlyList<Payload> payloads, IReadOnlyList<Reference> references, CancellationToken token)
    {
        using var writer = new Utf8JsonWriter(stream);
        writer.WriteStartObject();
        writer.WriteNumber("schemaVersion", 2);
        writer.WriteString("encoding", Encoding);
        writer.WriteNumber("logicalSchemaVersion", 1);
        writer.WriteNumber("logicalByteLength", logicalBytes);
        writer.WritePropertyName("structure");
        WritePart(writer, StructurePath, structureBytes, structureHash);
        writer.WriteStartArray("payloads");
        foreach (var payload in payloads)
        {
            token.ThrowIfCancellationRequested();
            WritePart(writer, payload.Path, payload.ByteLength, payload.Sha256);
            writer.Flush();
        }

        writer.WriteEndArray();
        writer.WriteStartArray("references");
        foreach (var reference in references)
        {
            token.ThrowIfCancellationRequested();
            writer.WriteStartArray();
            writer.WriteNumberValue(reference.Offset);
            writer.WriteNumberValue(reference.PayloadIndex);
            writer.WriteEndArray();
            writer.Flush();
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
        writer.Flush();
    }

    private static void WritePart(Utf8JsonWriter writer, string path, long length, string hash)
    {
        writer.WriteStartObject();
        writer.WriteString("path", path);
        writer.WriteNumber("byteLength", length);
        writer.WriteString("sha256", hash);
        writer.WriteEndObject();
    }

    private sealed record Payload(SceneImagePayload Value, string Path, long ByteLength, string Sha256);

    private sealed record Reference(long Offset, int PayloadIndex);

    /// <summary>Hashes bounded emitted bytes, keeping only the digest state and exact count.</summary>
    private sealed class HashingCounter(long maximum, CancellationToken token) : Stream
    {
        private readonly IncrementalHash _hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        private long _length;
        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => _length;

        public override long Position
        {
            get => _length;
            set => throw new NotSupportedException();
        }

        internal string FinishHash()
        {
            return Convert.ToHexStringLower(_hash.GetHashAndReset());
        }

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            token.ThrowIfCancellationRequested();
            if (buffer.Length > maximum - _length)
            {
                throw new NotSupportedException($"Source snapshot fragment exceeds its {maximum}-byte allowance.");
            }

            _hash.AppendData(buffer);
            _length += buffer.Length;
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            Write(buffer.AsSpan(offset, count));
        }

        public override void Flush()
        {
            token.ThrowIfCancellationRequested();
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            throw new NotSupportedException();
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            throw new NotSupportedException();
        }

        public override void SetLength(long value)
        {
            throw new NotSupportedException();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _hash.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
