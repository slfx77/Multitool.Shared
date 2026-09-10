namespace Slfx77.Multitool.Core.Models;

/// <summary>An owned encoded PNG image; no decoder or source stream is retained.</summary>
public sealed class SceneImage
{
    private readonly byte[] _content;

    /// <summary>Copies an encoded PNG and retains its source label and optional metadata.</summary>
    public SceneImage(string name, ReadOnlySpan<byte> pngBytes, string? extrasJson = null)
    {
        ArgumentNullException.ThrowIfNull(name);
        Name = name;
        _content = pngBytes.ToArray();
        ExtrasJson = SceneCollections.Extras(extrasJson);
    }

    /// <summary>The image label; it is not a deduplication key.</summary>
    public string Name { get; }
    /// <summary>The encoded byte count.</summary>
    public int ByteLength => _content.Length;
    /// <summary>Scoped source metadata as immutable JSON.</summary>
    public string? ExtrasJson { get; }
    /// <summary>Returns a new owned copy of the encoded bytes.</summary>
    public byte[] CopyContent() => (byte[])_content.Clone();

    /// <summary>Checks the encoded format without allocating a second image copy.</summary>
    internal bool HasPngSignature()
    {
        ReadOnlySpan<byte> signature = [137, 80, 78, 71, 13, 10, 26, 10];
        return _content.AsSpan().StartsWith(signature);
    }
}
