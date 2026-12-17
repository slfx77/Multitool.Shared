// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Slfx77.Multitool.Core.Models.Inspection.Dump;

/// <summary>Associates one generated-metadata write with cancellation and bounded output segments.</summary>
internal sealed class ModelDumpJsonSession : IDisposable
{
    private const int FlushBytes = 64 * 1024;
    private const int SegmentSize = 4096;
    private static readonly ConditionalWeakTable<JsonSerializerOptions, ModelDumpJsonSession> Sessions = new();
    private readonly CancellationToken _cancellationToken;
    private readonly Action? _drain;
    private readonly Action<SceneImagePayload, long>? _payloadPlaceholder;

    /// <summary>Creates private serializer metadata and converter state for one independent write.</summary>
    internal ModelDumpJsonSession(CancellationToken cancellationToken,
        Action<SceneImagePayload, long>? payloadPlaceholder = null, Action? drain = null)
    {
        _cancellationToken = cancellationToken;
        _payloadPlaceholder = payloadPlaceholder;
        _drain = drain;
        // Parameterless contexts use bare runtime options, not the generated attribute defaults.
        // Copy those defaults so every write retains its converter set and private session identity.
        Context = new ModelDumpJsonContext(new JsonSerializerOptions(ModelDumpJsonContext.Default.Options));
        Sessions.Add(Context.Options, this);
    }

    /// <summary>The generated type graph; unknown types never fall back to reflection discovery.</summary>
    internal ModelDumpJsonContext Context { get; }

    /// <summary>Removes this write's converter association after all generated serialization has stopped.</summary>
    public void Dispose()
    {
        Sessions.Remove(Context.Options);
    }

    /// <summary>Finds the active write associated with generated converter options, or fails closed.</summary>
    internal static ModelDumpJsonSession Get(JsonSerializerOptions options)
    {
        return Sessions.TryGetValue(options, out var session)
            ? session
            : throw new InvalidOperationException("Model dump converters require an active model dump write.");
    }

    /// <summary>Checks cancellation and drains approximately 64 KiB of pending bytes without replacing the destination.</summary>
    internal void Check(Utf8JsonWriter writer)
    {
        _cancellationToken.ThrowIfCancellationRequested();
        if (writer.BytesPending >= FlushBytes)
        {
            writer.Flush();
        }
    }

    /// <summary>Substitutes only a known null token, preserving all JSON writer context and exact surrounding punctuation.</summary>
    internal bool WriteImagePayloadPlaceholder(Utf8JsonWriter writer, SceneImagePayload payload)
    {
        if (_payloadPlaceholder is null)
        {
            return false;
        }

        _cancellationToken.ThrowIfCancellationRequested();
        writer.WriteNullValue();
        writer.Flush();
        _drain!();
        _payloadPlaceholder(payload, checked(writer.BytesCommitted - 4));
        return true;
    }

    /// <summary>Writes one explicitly generated type while retaining its original generic contract.</summary>
    internal void WriteValue<T>(Utf8JsonWriter writer, T value)
    {
        Check(writer);
        var metadata = Context.GetTypeInfo(typeof(T)) as JsonTypeInfo<T> ??
                       throw new NotSupportedException(
                           $"No exact model dump contract exists for {typeof(T).FullName}.");
        JsonSerializer.Serialize(writer, value, metadata);
        Check(writer);
    }

    /// <summary>Writes a named typed property through generated metadata and explicit converters.</summary>
    internal void WriteProperty<T>(Utf8JsonWriter writer, string name, T value)
    {
        writer.WritePropertyName(name);
        WriteValue(writer, value);
    }

    /// <summary>Writes a named exact string without allocating its complete encoded representation.</summary>
    internal void WriteStringProperty(Utf8JsonWriter writer, string name, string? value)
    {
        writer.WritePropertyName(name);
        WriteString(writer, value);
    }

    /// <summary>Writes a nullable UTF-16 value, preserving malformed code units through an explicit binary form.</summary>
    internal void WriteString(Utf8JsonWriter writer, string? value)
    {
        Check(writer);
        if (value is null)
        {
            writer.WriteNullValue();
            return;
        }

        if (!HasValidUtf16(value))
        {
            WriteUtf16(writer, value);
            return;
        }

        if (value.Length == 0)
        {
            writer.WriteStringValue(string.Empty);
            return;
        }

        for (var offset = 0; offset < value.Length;)
        {
            Check(writer);
            var count = Math.Min(SegmentSize, value.Length - offset);
            if (offset + count < value.Length && char.IsHighSurrogate(value[offset + count - 1]))
            {
                count--;
            }

            writer.WriteStringValueSegment(value.AsSpan(offset, count), offset + count == value.Length);
            offset += count;
        }

        Check(writer);
    }

    /// <summary>Checks the exact code-unit sequence with periodic cancellation before UTF-8 encoding.</summary>
    private bool HasValidUtf16(string value)
    {
        for (var index = 0; index < value.Length; index++)
        {
            if (index % SegmentSize == 0)
            {
                _cancellationToken.ThrowIfCancellationRequested();
            }

            var current = value[index];
            if (char.IsHighSurrogate(current))
            {
                if (++index == value.Length || !char.IsLowSurrogate(value[index]))
                {
                    return false;
                }
            }
            else if (char.IsLowSurrogate(current))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Writes malformed UTF-16 as exact little-endian code units using a fixed stack buffer.</summary>
    private void WriteUtf16(Utf8JsonWriter writer, string value)
    {
        writer.WriteStartObject();
        writer.WriteString("encoding", "utf16le");
        writer.WritePropertyName("codeUnits");
        Span<byte> bytes = stackalloc byte[SegmentSize * 2];
        for (var offset = 0; offset < value.Length;)
        {
            Check(writer);
            var count = Math.Min(SegmentSize, value.Length - offset);
            for (var index = 0; index < count; index++)
            {
                BinaryPrimitives.WriteUInt16LittleEndian(bytes.Slice(index * 2, 2), value[offset + index]);
            }

            writer.WriteBase64StringSegment(bytes[..(count * 2)], offset + count == value.Length);
            offset += count;
        }

        writer.WriteEndObject();
        Check(writer);
    }

    /// <summary>Writes all exact bytes as one segmented base64 string, including explicit empty content.</summary>
    internal void WriteBytes(Utf8JsonWriter writer, ReadOnlySpan<byte> content)
    {
        Check(writer);
        if (content.IsEmpty)
        {
            writer.WriteStringValue(string.Empty);
            return;
        }

        for (var offset = 0; offset < content.Length;)
        {
            Check(writer);
            var count = Math.Min(SegmentSize, content.Length - offset);
            writer.WriteBase64StringSegment(content.Slice(offset, count), offset + count == content.Length);
            offset += count;
        }

        Check(writer);
    }
}
