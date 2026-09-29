namespace Slfx77.Multitool.WinUI.Rendering;

/// <summary>A backend-owned native surface whose lifetime is controlled by the viewport.</summary>
public interface INativeViewportSurface : IDisposable
{
    /// <summary>Gets the allocated pixel width.</summary>
    uint PixelWidth { get; }

    /// <summary>Gets the allocated pixel height.</summary>
    uint PixelHeight { get; }

    /// <summary>Resizes after the graphics owner has established GPU retirement safety.</summary>
    /// <param name="width">Positive pixel width.</param>
    /// <param name="height">Positive pixel height.</param>
    void Resize(uint width, uint height);
}
