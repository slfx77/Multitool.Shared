namespace Slfx77.Multitool.Core.Models;

/// <summary>An immutable encoded authored mip level with explicit dimensions.</summary>
public sealed class SceneImageMipLevel
{
    private readonly byte[] _content;

    /// <summary>Owns the PNG bytes without retaining the caller's mutable buffer.</summary>
    /// <param name="width">Positive authored width; chain validation checks its relationship to the preceding level.</param>
    /// <param name="height">Positive authored height.</param>
    /// <param name="pngBytes">Encoded straight-color PNG; decoder admission validates its complete contents.</param>
    /// <exception cref="ArgumentOutOfRangeException">A dimension is not positive.</exception>
    public SceneImageMipLevel(int width, int height, ReadOnlySpan<byte> pngBytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        Width = width;
        Height = height;
        _content = pngBytes.ToArray();
    }

    /// <summary>The authored width in pixels.</summary>
    public int Width { get; }

    /// <summary>The authored height in pixels.</summary>
    public int Height { get; }

    /// <summary>The encoded byte count, independent of decoded memory requirements.</summary>
    public int ByteLength => _content.Length;

    /// <summary>Borrows exact encoded bytes for bounded shared serialization without allocating a second image.</summary>
    internal ReadOnlySpan<byte> Content => _content;

    /// <summary>Returns an independently owned copy of this level's encoded bytes.</summary>
    public byte[] CopyContent()
    {
        return (byte[])_content.Clone();
    }

    /// <summary>Rejects a declared dimension that disagrees with the encoded PNG header.</summary>
    /// <exception cref="InvalidDataException">The header is invalid or dimensions differ.</exception>
    internal void ValidateHeader()
    {
        if (SceneImagePngHeader.Dimensions(_content) != (Width, Height))
        {
            throw new InvalidDataException("Authored mip dimensions disagree with their encoded PNG header.");
        }
    }
}
