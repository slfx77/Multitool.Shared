namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Retains an unsupported Windows media admission so the owner can try another registered decoder.</summary>
/// <remarks>This identifies an unavailable native interpretation, not whether another provider supports the input.
/// Decoder selection and retained input ownership remain the caller's responsibility.</remarks>
public sealed class NativeMediaUnsupportedException : NotSupportedException
{
    /// <summary>Captures the structured native failure without dropping the original error or its HRESULT.</summary>
    private NativeMediaUnsupportedException(int nativeErrorCode, Exception? nativeError, string message)
        : base(message, nativeError)
    {
        NativeErrorCode = nativeErrorCode;
        ExtendedErrorCode = nativeError?.HResult;
    }

    /// <summary>Gets the numeric Windows MediaPlayerError, independent of localized text.</summary>
    public int NativeErrorCode { get; }
    /// <summary>Gets the underlying Media Foundation HRESULT, or null when absent.</summary>
    public int? ExtendedErrorCode { get; }
    /// <summary>Whether Windows explicitly reported MF_E_TOPO_CODEC_NOT_FOUND.</summary>
    public bool IsMissingCodec => ExtendedErrorCode == unchecked((int)0xC00D5212);

    /// <summary>Classifies unsupported admission while leaving ordinary decode and operational failures unchanged.</summary>
    /// <param name="nativeErrorCode">Numeric MediaPlayerError; SourceNotSupported is 4.</param>
    /// <param name="nativeError">Original extended error and unchanged HRESULT.</param>
    /// <param name="message">The existing diagnostic retained for presentation.</param>
    /// <returns>An unsupported failure eligible for another decoder, or null when fallback is not justified.</returns>
    /// <remarks>Constants are defined in Windows SDK mferror.h. DecodingError alone and MF_E_INVALIDMEDIATYPE
    /// do not prove missing codec support. Missing paths, access denial, cancellation and memory exhaustion do not retry.</remarks>
    public static NativeMediaUnsupportedException? TryCreate(int nativeErrorCode, Exception? nativeError, string message)
    {
        var code = nativeError?.HResult;
        if (code is unchecked((int)0x80070002) or unchecked((int)0x80070003) or
            unchecked((int)0x80070005) or unchecked((int)0x80004004) or unchecked((int)0x8007000E)) return null;
        var unsupported = code is unchecked((int)0xC00D5212) or unchecked((int)0xC00D36C4) or unchecked((int)0xC00D3E98);
        if (!unsupported && (nativeErrorCode != 4 || code == unchecked((int)0xC00D36B4))) return null;
        return new NativeMediaUnsupportedException(nativeErrorCode, nativeError, message);
    }
}
