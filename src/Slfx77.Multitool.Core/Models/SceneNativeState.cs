namespace Slfx77.Multitool.Core.Models;

/// <summary>Owns source-specific state separately from portable appearance and existing extras.</summary>
/// <remarks>Writers use typed model fields for appearance, never dispatch on Kind to recover missing semantics.
/// The reader chooses whether full native detail warrants retaining raw bytes. No parser or live source is retained.</remarks>
public sealed class SceneNativeState
{
    /// <summary>The maximum object-shaped payload text retained by one native-state row.</summary>
    public const int MaximumPayloadCharacters = 1024 * 1024;
    /// <summary>The maximum optional raw block copied by one native-state row.</summary>
    public const int MaximumRawBytes = 64 * 1024 * 1024;
    private readonly byte[] _rawBytes;

    /// <summary>Copies one explicitly versioned source payload without interpreting or normalizing its native values.</summary>
    /// <param name="target">The exact document element represented by this row.</param>
    /// <param name="kind">A bounded application-namespaced invariant kind, such as bmt.nif.block.</param>
    /// <param name="version">The nonnegative schema revision of the native payload.</param>
    /// <param name="payloadJson">Object-shaped source state within the declared text limit.</param>
    /// <param name="sourceLocation">Optional original byte/block provenance.</param>
    /// <param name="rawBytes">Optional full native block copied into owned storage, within the declared byte limit.
    /// Null means not retained; an explicitly empty block remains distinguishable from absent full detail.</param>
    /// <exception cref="ArgumentException">A kind, version, payload or raw block violates its explicit domain.</exception>
    /// <exception cref="System.Text.Json.JsonException">The supplied state is malformed JSON.</exception>
    public SceneNativeState(SceneElementRef target, string kind, int version, string payloadJson,
        SceneSourceLocation? sourceLocation = null, ReadOnlyMemory<byte>? rawBytes = null)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentException.ThrowIfNullOrWhiteSpace(kind);
        ArgumentNullException.ThrowIfNull(payloadJson);
        if (kind.Length > 256 || !kind.Contains('.') || kind[0] == '.' || kind[^1] == '.' ||
            kind.Contains("..", StringComparison.Ordinal) ||
            kind.Any(character => !char.IsAsciiLetterOrDigit(character) && character is not '.' and not '_' and not '-'))
            throw new ArgumentException("Native state requires a bounded namespaced machine kind.", nameof(kind));
        ArgumentOutOfRangeException.ThrowIfNegative(version);
        if (payloadJson.Length > MaximumPayloadCharacters)
            throw new ArgumentOutOfRangeException(nameof(payloadJson), "The native-state JSON exceeds its text budget.");
        if (rawBytes is { Length: > MaximumRawBytes })
            throw new ArgumentOutOfRangeException(nameof(rawBytes), "The native-state block exceeds its byte budget.");
        Target = target;
        Kind = kind;
        Version = version;
        PayloadJson = SceneCollections.Extras(payloadJson)!;
        SourceLocation = sourceLocation;
        HasRawContent = rawBytes.HasValue;
        _rawBytes = rawBytes?.ToArray() ?? [];
    }

    /// <summary>The exact typed element reference.</summary>
    public SceneElementRef Target { get; }
    /// <summary>The invariant application-namespaced native kind, preserved without aliasing.</summary>
    public string Kind { get; }
    /// <summary>The native payload's declared schema version.</summary>
    public int Version { get; }
    /// <summary>The independent object-shaped payload, preserving raw JSON member values and ordering.</summary>
    public string PayloadJson { get; }
    /// <summary>The original source/block/byte provenance when known.</summary>
    public SceneSourceLocation? SourceLocation { get; }
    /// <summary>Whether full raw content was retained, including an explicitly empty original block.</summary>
    public bool HasRawContent { get; }
    /// <summary>The exact number of retained raw bytes; inspect HasRawContent to distinguish absent from empty content.</summary>
    public int RawByteLength => _rawBytes.Length;

    /// <summary>Returns independent raw bytes; mutations cannot change the document's retained source state.</summary>
    public byte[] CopyRawContent() => (byte[])_rawBytes.Clone();
}
