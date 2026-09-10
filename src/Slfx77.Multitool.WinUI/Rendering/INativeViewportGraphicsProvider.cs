namespace Slfx77.Multitool.WinUI.Rendering;

/// <summary>Explicitly supplied graphics factory; implementations preserve device-wide recorder ownership.</summary>
public interface INativeViewportGraphicsProvider
{
    /// <summary>Acquires a lease on the calling UI thread. The provider itself remains borrowed.</summary>
    /// <returns>The viewport-owned lease.</returns>
    INativeViewportGraphicsLease Acquire();
}
