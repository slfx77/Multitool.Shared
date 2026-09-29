namespace Slfx77.Multitool.WinUI.Rendering;

/// <summary>An owned lease on a supplied device/recorder graph, including its surface factory.</summary>
public interface INativeViewportGraphicsLease : IDisposable
{
    /// <summary>Creates the backend surface bound to this lease's native panel.</summary>
    /// <param name="width">Positive pixel width.</param>
    /// <param name="height">Positive pixel height.</param>
    /// <returns>The exclusively owned surface.</returns>
    INativeViewportSurface CreateSurface(uint width, uint height);

    /// <summary>Establishes GPU completion or device termination without releasing live resources.</summary>
    /// <remarks>A thrown wait is not retirement proof. Uncertain results retain the ownership graph.</remarks>
    /// <param name="failure">Optional diagnostic, including a failed wait followed by device termination.</param>
    /// <returns>The established retirement boundary.</returns>
    NativeViewportRetirement EstablishRetirement(out Exception? failure);
}
