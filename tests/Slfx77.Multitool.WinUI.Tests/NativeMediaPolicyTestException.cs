namespace Slfx77.Multitool.WinUI.Tests;

/// <summary>Supplies controlled HRESULTs without constructing exceptions reserved for runtime failures.</summary>
internal sealed class NativeMediaPolicyTestException : Exception
{
    /// <summary>Retains a fixture message and HRESULT while remaining an ordinary managed test exception.</summary>
    /// <param name="message">Diagnostic text whose identity the policy must preserve.</param>
    /// <param name="hresult">The exact native code being classified.</param>
    internal NativeMediaPolicyTestException(string message, int hresult) : base(message)
    {
        HResult = hresult;
    }
}
