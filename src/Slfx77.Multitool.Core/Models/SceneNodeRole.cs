namespace Slfx77.Multitool.Core.Models;

/// <summary>Declares a node's source purpose without inferring visibility or identity from its label.</summary>
public enum SceneNodeRole
{
    /// <summary>An ordinary hierarchy transform with no additional presentation behavior.</summary>
    Transform,

    /// <summary>A source joint; skin references still identify the exact joint index.</summary>
    Joint,

    /// <summary>A source helper whose presentation requires an explicit consumer policy.</summary>
    Helper,

    /// <summary>A source marker retained independently of whether it has geometry.</summary>
    Marker,

    /// <summary>A collision node whose geometry must not silently become ordinary visible geometry.</summary>
    Collision,

    /// <summary>A source node explicitly excluded from drawing; its hierarchy remains intact.</summary>
    NoDraw
}
