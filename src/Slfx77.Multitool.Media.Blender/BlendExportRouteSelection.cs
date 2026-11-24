// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Chooses a document's Blender route at planning and states it as a planned fidelity row.</summary>
/// <remarks>
///     <para>
///         The choice is pure: a document without a native layout takes the ordinary route; a native document whose
///         source the direct importer accepts (<see cref="BlendDirectRigSet.SupportsSource" />) takes the direct
///         editable-action route; every other native document takes the matrix-controller route.
///     </para>
///     <para>
///         The direct route still measures its armature rests in Blender and builds its channels at write time, and
///         that construction can refuse a source the pure check accepted. Such a refusal fails the write with a
///         message naming the planned route; the matrix-controller route is never substituted, so planning and
///         writing always report the same route.
///     </para>
/// </remarks>
internal static class BlendExportRouteSelection
{
    /// <summary>The feature identity of the planned route row on the document element.</summary>
    internal const string Feature = "export/blender-route";

    /// <summary>The reason code of the direct editable-action route row.</summary>
    internal const string DirectReason = "blend-route-direct-actions";

    /// <summary>The reason code of the matrix-controller route row.</summary>
    internal const string MatrixReason = "blend-route-matrix-controllers";

    /// <summary>Chooses the route for a planned document.</summary>
    /// <param name="document">The exact source the plan retains.</param>
    /// <param name="nativeLayout">The plan's native layout, or null for the ordinary route.</param>
    /// <param name="token">Cancels the source check.</param>
    /// <returns>The route the write follows.</returns>
    internal static BlendExportRoute Select(ModelDocument document, BlendNativeHierarchyLayout? nativeLayout,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (nativeLayout is null)
        {
            return BlendExportRoute.Ordinary;
        }

        return BlendDirectRigSet.SupportsSource(document, token)
            ? BlendExportRoute.DirectActions
            : BlendExportRoute.MatrixControllers;
    }

    /// <summary>Builds the planned row that names a native route; the write keeps it unchanged.</summary>
    /// <param name="route">A native route.</param>
    /// <returns>A Metadata row on the document element.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The route is the ordinary route, which has no row.</exception>
    internal static ModelFidelityRow Row(BlendExportRoute route)
    {
        return route switch
        {
            BlendExportRoute.DirectActions => new ModelFidelityRow(new SceneElementRef(SceneElementKind.Document),
                Feature, ModelFidelityOutcome.Metadata, DirectReason,
                "The skins are written as editable pose-bone actions, one per rig and clip, on armatures whose rests " +
                "Blender measures during the write. If that construction refuses the source, the write fails; the " +
                "matrix-controller route is not used instead. Every clip of the saved file is sampled before it is " +
                "published."),
            BlendExportRoute.MatrixControllers => new ModelFidelityRow(new SceneElementRef(SceneElementKind.Document),
                Feature, ModelFidelityOutcome.Metadata, MatrixReason,
                "The native layout is written as matrix controllers that drive armature bones through constraints, " +
                "with one object action per animated node and clip. These are not editable bone actions. The saved " +
                "file has every clip sampled before it is published."),
            _ => throw new ArgumentOutOfRangeException(nameof(route), route, "The ordinary route has no route row.")
        };
    }
}
