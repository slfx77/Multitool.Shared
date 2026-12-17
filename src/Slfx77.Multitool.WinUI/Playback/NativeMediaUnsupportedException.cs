using System.Diagnostics.CodeAnalysis;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Retains an unsupported Windows media admission so the owner can try another registered decoder.</summary>
/// <remarks>
///     This identifies an unavailable native interpretation, not whether another provider supports the input.
///     Decoder selection and retained input ownership remain the caller's responsibility.
/// </remarks>
[SuppressMessage("Design", "RCS1194:Implement exception constructors",
    Justification = "Only classification factories may create failures eligible for decoder fallback.")]
public sealed class NativeMediaUnsupportedException : NotSupportedException
{
    /// <summary>Captures the structured native failure without dropping the original error or its HRESULT.</summary>
    /// <param name="nativeErrorCode">The reported native error code, or zero for a profile-only refusal.</param>
    /// <param name="nativeError">The unchanged original native error, when present.</param>
    /// <param name="message">The diagnostic retained for presentation.</param>
    /// <param name="profileConstraint">An explicit profile refusal, separate from any native error.</param>
    private NativeMediaUnsupportedException(int nativeErrorCode, Exception? nativeError, string message,
        string? profileConstraint = null)
        : base(message, nativeError)
    {
        NativeErrorCode = nativeErrorCode;
        ExtendedErrorCode = nativeError?.HResult;
        ProfileConstraint = profileConstraint;
    }

    /// <summary>Gets the numeric Windows MediaPlayerError, independent of localized text.</summary>
    public int NativeErrorCode { get; }

    /// <summary>Gets the underlying Media Foundation HRESULT, or null when absent.</summary>
    public int? ExtendedErrorCode { get; }

    /// <summary>Gets a separately established Windows decoder profile constraint, or null for native failures.</summary>
    public string? ProfileConstraint { get; }

    /// <summary>Whether Windows explicitly reported MF_E_TOPO_CODEC_NOT_FOUND.</summary>
    public bool IsMissingCodec => ExtendedErrorCode == unchecked((int)0xC00D5212);

    /// <summary>Records an explicit decoder profile constraint without inventing a native status, error or missing codec.</summary>
    /// <param name="profileConstraint">The exact established profile refusal retained independently of native errors.</param>
    /// <param name="message">The diagnostic identifying the selected track and its constraint.</param>
    /// <returns>An unsupported admission carrying native error code zero and no extended error.</returns>
    /// <exception cref="ArgumentException">The explicit profile constraint is empty or whitespace.</exception>
    /// <remarks>The caller must preserve any original opening failure before applying this metadata-only refusal.</remarks>
    public static NativeMediaUnsupportedException FromProfileConstraint(string profileConstraint, string message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(profileConstraint);
        return new NativeMediaUnsupportedException(0, null, message, profileConstraint);
    }

    /// <summary>Records an established output-profile refusal without inventing native status or losing its original failure.</summary>
    /// <param name="profileConstraint">The exact established profile refusal, separate from missing decoder support.</param>
    /// <param name="message">The diagnostic for the refused output profile.</param>
    /// <param name="nativeError">
    ///     The unchanged contextual MF_E_INVALIDMEDIATYPE negotiation failure, or null for observed
    ///     metadata.
    /// </param>
    /// <returns>
    ///     A profile refusal with native error code zero and the original inner exception/HRESULT, or null for an
    ///     operational/unrelated failure.
    /// </returns>
    /// <exception cref="ArgumentException">The explicit profile constraint is empty or whitespace.</exception>
    public static NativeMediaUnsupportedException? FromProfileConstraint(string profileConstraint, string message,
        Exception? nativeError)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(profileConstraint);
        if (IsOperationalFailure(nativeError) ||
            (nativeError is not null && nativeError.HResult != unchecked((int)0xC00D36B4)))
        {
            return null;
        }

        return new NativeMediaUnsupportedException(0, nativeError, message, profileConstraint);
    }

    /// <summary>Classifies unsupported admission while leaving ordinary decode and operational failures unchanged.</summary>
    /// <param name="nativeErrorCode">Numeric MediaPlayerError; SourceNotSupported is 4.</param>
    /// <param name="nativeError">Original extended error and unchanged HRESULT.</param>
    /// <param name="message">The existing diagnostic retained for presentation.</param>
    /// <returns>An unsupported failure eligible for another decoder, or null when fallback is not justified.</returns>
    /// <remarks>
    ///     Constants are defined in Windows SDK mferror.h. DecodingError alone and MF_E_INVALIDMEDIATYPE
    ///     do not prove missing codec support. Failing Win32 operating-system HRESULTs, cancellation and memory
    ///     exhaustion do not retry, even when a broader native category reports unsupported media.
    /// </remarks>
    public static NativeMediaUnsupportedException? TryCreate(int nativeErrorCode, Exception? nativeError,
        string message)
    {
        if (IsOperationalFailure(nativeError))
        {
            return null;
        }

        var code = nativeError?.HResult;
        var unsupported =
            code is unchecked((int)0xC00D5212) or unchecked((int)0xC00D36C4) or unchecked((int)0xC00D3E98);
        if (!unsupported && (nativeErrorCode != 4 || code == unchecked((int)0xC00D36B4)))
        {
            return null;
        }

        return new NativeMediaUnsupportedException(nativeErrorCode, nativeError, message);
    }

    /// <summary>Classifies an explicit unsupported track status while retaining its original opening error.</summary>
    /// <param name="decoderStatus">MediaDecoderStatus.UnsupportedSubtype (1) or UnsupportedEncoderProperties (2).</param>
    /// <param name="nativeError">The track's original extended error, when available.</param>
    /// <param name="message">The existing diagnostic with the track identity and status.</param>
    /// <returns>An unsupported admission, or null when an operational error must propagate unchanged.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The status does not explicitly identify an unsupported decoder.</exception>
    public static NativeMediaUnsupportedException? FromTrackStatus(int decoderStatus, Exception? nativeError,
        string message)
    {
        if (decoderStatus is not 1 and not 2)
        {
            throw new ArgumentOutOfRangeException(nameof(decoderStatus));
        }

        if (IsOperationalFailure(nativeError))
        {
            return null;
        }

        return new NativeMediaUnsupportedException(4, nativeError, message);
    }

    /// <summary>Excludes original operational failures before considering a broader native capability signal.</summary>
    /// <param name="nativeError">The original supplied failure, without unwrapping its contextual causes.</param>
    /// <returns>True when its established type or HRESULT must prevent codec fallback.</returns>
    /// <remarks>
    ///     Windows SDK winerror.h defines failure by the sign bit and HRESULT_FACILITY with mask 0x1FFF.
    ///     A failed FACILITY_WIN32 (7) result describes an operating-system failure, not missing media support.
    /// </remarks>
    private static bool IsOperationalFailure(Exception? nativeError)
    {
        var code = nativeError?.HResult ?? 0;
        return nativeError is IOException or InvalidDataException or OperationCanceledException or
                   UnauthorizedAccessException or OutOfMemoryException ||
               code == unchecked((int)0x80004004) ||
               (code < 0 && ((code >> 16) & 0x1FFF) == 7);
    }
}
