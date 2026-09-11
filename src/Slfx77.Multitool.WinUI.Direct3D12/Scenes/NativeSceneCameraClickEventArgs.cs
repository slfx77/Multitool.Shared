using System.Numerics;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>One accepted stationary release paired with its actual acknowledged native camera and sample.</summary>
/// <remarks>This immutable observation does not acquire source ownership. An asynchronous inspector must
/// retain its own exact source lease and reject superseded request/sample/camera results.</remarks>
public sealed class NativeSceneCameraClickEventArgs : EventArgs
{
    /// <summary>Retains a validated in-panel release and one current complete acknowledgement.</summary>
    /// <param name="position">Finite normalized right/down coordinates within the panel.</param>
    /// <param name="snapshot">Actual current presented snapshot, including its camera.</param>
    internal NativeSceneCameraClickEventArgs(Vector2 position, NativeSceneViewSnapshot snapshot)
    {
        Position = position;
        Snapshot = snapshot;
    }

    /// <summary>Gets normalized right/down panel coordinates; no half-pixel offset is inferred.</summary>
    public Vector2 Position { get; }
    /// <summary>Gets the exact acknowledged request/sample/camera packet; generation zero can be valid.</summary>
    public NativeSceneViewSnapshot Snapshot { get; }
}
