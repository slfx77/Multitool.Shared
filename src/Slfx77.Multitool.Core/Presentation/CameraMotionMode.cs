namespace Slfx77.Multitool.Core.Presentation;

/// <summary>Input-independent navigation behavior; collision availability separately admits walking.</summary>
public enum CameraMotionMode
{
    /// <summary>Existing pivot-based orbit, pan and dolly commands own movement.</summary>
    Orbit,

    /// <summary>Look-directed flight with independent world-up movement and speed.</summary>
    Fly,

    /// <summary>Ground-plane movement, eye-height seating, gravity and jumping through an explicit provider.</summary>
    Walk
}
