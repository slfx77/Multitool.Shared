using System.Runtime.InteropServices;

namespace Slfx77.Multitool.WinUI.Playback.MediaFoundation;

/// <summary>Balances COM initialization for one synchronous group of free-threaded Media Foundation calls.</summary>
internal sealed partial class MfComApartment : IDisposable
{
    private bool _initialized;

    /// <summary>Initializes the calling thread as MTA, or retains its already initialized apartment.</summary>
    internal MfComApartment()
    {
        var result = CoInitializeEx(0, 0);
        if (result == unchecked((int)0x80010106))
        {
            return;
        }

        Marshal.ThrowExceptionForHR(result);
        _initialized = true;
    }

    /// <summary>Balances only a successful initialization, on the same thread and before any await.</summary>
    public void Dispose()
    {
        if (!_initialized)
        {
            return;
        }

        _initialized = false;
        CoUninitialize();
    }

    /// <summary>Initializes COM using the Windows apartment API.</summary>
    [LibraryImport("ole32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int CoInitializeEx(nint reserved, uint flags);

    /// <summary>Balances successful COM initialization on the calling thread.</summary>
    [LibraryImport("ole32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial void CoUninitialize();
}
