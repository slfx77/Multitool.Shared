using System.Runtime.InteropServices;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>A client-area origin in physical screen pixels.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct NativeGalleryPoint
{
    /// <summary>Horizontal coordinate, converted in place by <see cref="NativeGalleryWindow.ClientToScreen"/>.</summary>
    internal int X;

    /// <summary>Vertical coordinate, converted in place by <see cref="NativeGalleryWindow.ClientToScreen"/>.</summary>
    internal int Y;
}

/// <summary>Converts window client coordinates for development geometry reporting only.</summary>
internal static partial class NativeGalleryWindow
{
    /// <summary>Converts a client-relative point to physical screen pixels.</summary>
    /// <param name="window">Owned gallery window handle.</param>
    /// <param name="point">Client point, replaced with its screen equivalent.</param>
    /// <returns>Whether the conversion succeeded.</returns>
    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool ClientToScreen(nint window, ref NativeGalleryPoint point);
}
