namespace Slfx77.Multitool.Core.Documents;

/// <summary>Explicit byte encodings available for bounded raw-content inspection and search.</summary>
public enum AssetContentEncoding
{
    /// <summary>UTF-8, with malformed sequences reported by the display formatter.</summary>
    Utf8,

    /// <summary>Little-endian UTF-16 with source-relative code-unit alignment.</summary>
    Utf16LittleEndian,

    /// <summary>Big-endian UTF-16 with source-relative code-unit alignment.</summary>
    Utf16BigEndian,

    /// <summary>ISO-8859-1, mapping each original byte to its corresponding Unicode character.</summary>
    Latin1
}
