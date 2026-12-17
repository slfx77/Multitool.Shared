namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Separates CPU preparation from successful native presentation.</summary>
public enum NativeSceneViewState
{
    /// <summary>No source is selected.</summary>
    Empty,

    /// <summary>A source is being acquired or prepared.</summary>
    Preparing,

    /// <summary>The source is prepared, but the current sample/camera has not yet presented.</summary>
    Prepared,

    /// <summary>The current source, complete sample and viewport generation have actually presented.</summary>
    Presented,

    /// <summary>The current source or native presentation failed.</summary>
    Faulted,

    /// <summary>Final shutdown has started; cleanup success is reported separately by DisposeAsync.</summary>
    Disposed
}
