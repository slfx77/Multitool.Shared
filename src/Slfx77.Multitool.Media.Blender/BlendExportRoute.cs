// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender;

/// <summary>The construction one Blender write uses, chosen once when the document is planned.</summary>
/// <remarks>
///     The write follows the planned route and never substitutes another. A route that cannot be constructed at write
///     time fails the item; it is not silently replaced, so the plan and the written file always describe the same
///     construction. See <see cref="BlendExportRouteSelection" /> for how the route is chosen.
/// </remarks>
internal enum BlendExportRoute
{
    /// <summary>
    ///     No native layout: ordinary objects, armatures and actions, admitted at planning; an animated file whose
    ///     clips can be measured has its saved file sampled before it is published
    ///     (<see cref="BlendOrdinarySampling" />).
    /// </summary>
    Ordinary,

    /// <summary>
    ///     Granny 2 skins written as one editable pose-bone action per rig and clip on measured armatures; the saved
    ///     file is sampled before it is published.
    /// </summary>
    DirectActions,

    /// <summary>
    ///     The native layout written as matrix controllers that drive armature bones through constraints, one object
    ///     action per animated node and clip; the saved file is sampled before it is published.
    /// </summary>
    MatrixControllers
}
