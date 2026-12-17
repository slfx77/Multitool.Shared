namespace Slfx77.Multitool.Core.Models;

/// <summary>Declares which camera quantity supplies a billboard's target facing direction.</summary>
public enum SceneBillboardAim
{
    /// <summary>Uses the opposite camera-forward direction, independent of the billboard's position.</summary>
    CameraPlane,

    /// <summary>Uses the direction from the billboard's anchor to the camera's position.</summary>
    CameraPosition
}
