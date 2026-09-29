namespace Slfx77.Multitool.Core.Models;

/// <summary>Declares an established non-minimized billboard roll rule; absent state remains unresolved.</summary>
public enum SceneBillboardRoll
{
    /// <summary>Uses camera right and up, including camera roll, when facing the camera plane.</summary>
    Camera,

    /// <summary>Retains the declared up direction rather than following camera roll.</summary>
    FixedUp,

    /// <summary>Projects the node's pre-facing up, including animation, onto the plane perpendicular to its facing aim.</summary>
    NodeUp,

    /// <summary>Turns the camera's right and up by the shortest arc from opposite camera-forward to the camera-position aim.</summary>
    CameraSwung
}
