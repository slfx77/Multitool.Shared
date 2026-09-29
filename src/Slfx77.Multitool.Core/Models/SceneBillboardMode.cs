namespace Slfx77.Multitool.Core.Models;

/// <summary>Normalized +Y-up, +Z-front camera-facing behavior; this is not the complete NIF billboard mode domain.</summary>
public enum SceneBillboardMode
{
    /// <summary>Retains the sampled source orientation.</summary>
    None,

    /// <summary>Replaces orientation with yaw about +Y toward the eye, retaining the node origin and axis scales.</summary>
    AxialY,

    /// <summary>Replaces orientation with camera right, up and negative forward, including camera roll.</summary>
    CameraPlane
}
