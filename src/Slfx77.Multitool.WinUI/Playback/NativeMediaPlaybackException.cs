namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Preserves a native player's failure category and original extended error for presentation and diagnostics.</summary>
public sealed class NativeMediaPlaybackException : InvalidOperationException
{
    /// <summary>Captures the actual native error without classifying ordinary decode failures as unavailable codecs.</summary>
    /// <param name="nativeErrorCode">The numeric MediaPlayerError, independent of localized text.</param>
    /// <param name="nativeError">The unchanged native extended error, when provided.</param>
    /// <param name="message">The current-language description of this failure.</param>
    public NativeMediaPlaybackException(int nativeErrorCode, Exception? nativeError, string message)
        : base(message, nativeError)
    {
        NativeErrorCode = nativeErrorCode;
        ExtendedErrorCode = nativeError?.HResult;
    }

    /// <summary>The original numeric Windows MediaPlayerError.</summary>
    public int NativeErrorCode { get; }

    /// <summary>The original extended HRESULT, or null when Windows did not supply one.</summary>
    public int? ExtendedErrorCode { get; }
}
