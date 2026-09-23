namespace Slfx77.Multitool.ControlGallery;

/// <summary>Carries an explicitly synthetic HRESULT for the opt-in native fallback fixture.</summary>
internal sealed class NativeMediaProbeFailure : Exception
{
    /// <summary>Records test input without constructing an exception reserved for runtime failures.</summary>
    /// <param name="message">The explicit injection description.</param><param name="code">The native error code under test.</param>
    internal NativeMediaProbeFailure(string message, int code) : base(message) => HResult = code;
}
