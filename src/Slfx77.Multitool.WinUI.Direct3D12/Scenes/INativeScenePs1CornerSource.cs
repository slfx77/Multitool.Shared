// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>
///     An application's per-frame corner work for a PS1 GPU route: replacements of the corner colour, texel address and
///     clip position of the corners of the primitives it names.
/// </summary>
/// <remarks>
///     <para>
///         In the game these effects are CPU work that rewrites corner data every frame (colour pulses, texture
///         wibbles, sprite corners placed on screen, engine lighting), so the route takes them from the application
///         instead of evaluating them itself. Only placements of the primitives the source names are restaged; every
///         other primitive draws Shared's posed geometry and stored streams unchanged.
///     </para>
///     <para>
///         Each route reads <see cref="Targets" /> once, when the route factory runs and plans the route
///         (<c>ScenePs1GpuRouteFactory.CreateRoute</c>), and <see cref="Targets" /> must return the same targets every
///         time it is read. Each route calls <see cref="Write" /> on its own host's thread, for each placement of a
///         touched primitive in each recorded frame, with the presentation clock, the borrowed pose and the draw's
///         view.
///         <c>ScenePs1GpuRouteFactory.ForDocument</c> takes a supplier and calls it once per route, so a supplier that
///         returns a new source each time gives each route its own. A source the caller shares through a route factory
///         lambda of its own, which a live view and a <c>NativeSceneCapture</c> may both run, gets <see cref="Write" />
///         from those hosts' threads at the same time: such a source must tolerate concurrent calls, keeping no
///         evaluation state between them or locking it.
///     </para>
///     <para>
///         <see cref="ScenePs1CornerFrame.World" /> times <see cref="ScenePs1CornerFrame.ViewProjection" /> places the
///         authored corners of a rigid placement only. A skinned or morphed placement takes its posed data (world
///         positions, skin palette, morph weights, the drawn clip) from <see cref="ScenePs1CornerFrame.Pose" />.
///     </para>
///     <para>
///         A placement drawn twice in one recording with the same view (the colour pass, then inspection) is written
///         once. The written values reach the vertex stage bit for bit (<see cref="ScenePs1Corner" />), so a source
///         that evaluates an engine's arithmetic exactly makes the route draw it exactly. A replaced value that is not
///         finite faults the draw.
///     </para>
/// </remarks>
public interface INativeScenePs1CornerSource
{
    /// <summary>
    ///     Gets the primitives the source touches, each once, with the channels it replaces; read once per route and
    ///     the same every time.
    /// </summary>
    IReadOnlyList<ScenePs1CornerTarget> Targets { get; }

    /// <summary>Writes one placement's replacements for the frame being recorded, on the route's host thread.</summary>
    /// <param name="frame">The placement, its clock, pose and view, and the cleared corners to write.</param>
    /// <returns>
    ///     True to draw the placement; false to leave it out of the frame's picture and inspection (a sprite corner
    ///     needs a view its rule holds for, for example).
    /// </returns>
    bool Write(in ScenePs1CornerFrame frame);
}
