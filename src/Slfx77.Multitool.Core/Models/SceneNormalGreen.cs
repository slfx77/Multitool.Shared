namespace Slfx77.Multitool.Core.Models;

/// <summary>Identifies how a normal texture encodes positive tangent-space Y in its green channel.</summary>
public enum SceneNormalGreen
{
    /// <summary>Increasing encoded green represents increasing tangent-space Y.</summary>
    Up,

    /// <summary>Decreasing encoded green represents increasing tangent-space Y.</summary>
    Down
}
