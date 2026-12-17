namespace Slfx77.Multitool.Core.Models;

/// <summary>Names the projected face winding selected by retained stencil-property draw state.</summary>
/// <remarks>
///     These are semantic values rather than source enum identifiers. An adapter must account for
///     source basis and viewport conventions before using them as backend front-face or culling flags.
/// </remarks>
public enum SceneStencilDrawMode
{
    /// <summary>Draw faces with counterclockwise projected winding.</summary>
    CounterClockwise,

    /// <summary>Draw faces with clockwise projected winding.</summary>
    Clockwise,

    /// <summary>Draw both face windings.</summary>
    Both
}
