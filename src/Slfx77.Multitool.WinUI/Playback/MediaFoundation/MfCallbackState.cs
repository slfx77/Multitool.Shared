namespace Slfx77.Multitool.WinUI.Playback.MediaFoundation;

/// <summary>Unmanaged IUnknown storage whose final reference releases the managed callback handle.</summary>
internal unsafe struct MfCallbackState
{
    internal nint* Vtable;
    internal nint Handle;
    internal int References;
}
