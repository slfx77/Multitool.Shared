namespace Slfx77.Multitool.Core.Models;

/// <summary>Declares the coordinate frame of a billboard's locked rotation axis.</summary>
public enum SceneBillboardAxisFrame
{
    /// <summary>Replaces the pre-facing orientation, aligning node up to the fixed document direction and turning about it.</summary>
    Document,

    /// <summary>
    ///     Turns the pre-facing orientation about a node-local axis whose world direction follows that orientation and
    ///     its animation.
    /// </summary>
    Node
}
