namespace Slfx77.Multitool.Core.Models;

/// <summary>Declares an established non-minimized billboard roll rule; absent state remains unresolved.</summary>
public enum SceneBillboardRoll
{
    /// <summary>Uses camera right and up, including camera roll, when facing the camera plane.</summary>
    Camera,
    /// <summary>Retains the declared up direction rather than following camera roll.</summary>
    FixedUp
}
