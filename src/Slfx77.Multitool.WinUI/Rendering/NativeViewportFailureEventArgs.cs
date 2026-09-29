namespace Slfx77.Multitool.WinUI.Rendering;

/// <summary>A current native viewport failure reported on the owning UI thread.</summary>
/// <param name="operation">The failed lifecycle operation.</param>
/// <param name="exception">The observed native or backend exception.</param>
public sealed class NativeViewportFailureEventArgs(string operation, Exception exception) : EventArgs
{
    /// <summary>Gets the failed operation.</summary>
    public string Operation { get; } = operation;

    /// <summary>Gets the observed exception.</summary>
    public Exception Exception { get; } = exception;
}
