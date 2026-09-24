using Microsoft.Win32.SafeHandles;

namespace Slfx77.Multitool.Media.Processes;

/// <summary>Owns the noninherited, unnamed job handle whose final close ends its associated processes.</summary>
internal sealed class SafeJobObjectHandle : SafeHandleZeroOrMinusOneIsInvalid
{
    /// <summary>Creates the empty owner required by the native return-value marshaller.</summary>
    public SafeJobObjectHandle() : base(ownsHandle: true) { }

    /// <inheritdoc />
    protected override bool ReleaseHandle() => WindowsJobNativeMethods.CloseHandle(handle);
}
