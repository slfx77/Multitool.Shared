namespace Slfx77.Multitool.Media.Audio;

/// <summary>Explicit tightly packed sample containers understood by the portable PCM reader.</summary>
/// <remarks>Channel order, container parsing, compressed codecs and valid-bit metadata remain adapter responsibilities.</remarks>
public enum PcmSampleEncoding
{
    /// <summary>Unsigned eight-bit PCM, with silence at 128.</summary>
    Unsigned8,

    /// <summary>Signed little-endian sixteen-bit PCM.</summary>
    Signed16LittleEndian,

    /// <summary>Signed little-endian twenty-four-bit PCM in three bytes.</summary>
    Signed24LittleEndian,

    /// <summary>Signed little-endian thirty-two-bit PCM.</summary>
    Signed32LittleEndian,

    /// <summary>Little-endian IEEE binary32 samples, preserving exceptional and out-of-range values.</summary>
    Float32LittleEndian,

    /// <summary>Little-endian IEEE binary64 samples converted to the normalized contract's float precision.</summary>
    Float64LittleEndian
}
