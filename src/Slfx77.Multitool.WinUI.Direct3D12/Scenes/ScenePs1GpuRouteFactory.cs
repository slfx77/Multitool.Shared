// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Creates PS1 GPU routes for the draw route factories of scene inputs and world presenters.</summary>
/// <remarks>
///     <para>
///         <see cref="Create" /> returns the <see cref="Func{T, TResult}" /> a
///         <c>NativeWorldScenePresenterOptions.DrawRouteFactory</c> takes; <see cref="ForDocument" /> returns the one a
///         <see cref="NativeSceneInput" /> takes. A document without PS1 GPU programs gets an empty route, which declares
///         no primitive, so every primitive draws on the stock path. A document with programs is drawn whole by the route
///         and declares the colour domain its programs need (<see cref="ColorDomain" />): the scene input declares it.
///     </para>
///     <para>
///         Each call plans the document on the CPU (<see cref="ScenePs1GpuRoutePlan" />, which also builds the ordering
///         records); a refusal throws <see cref="NotSupportedException" /> naming the material or primitive and the
///         reason, and there is no silent fallback.
///     </para>
/// </remarks>
public static class ScenePs1GpuRouteFactory
{
    /// <summary>Creates a world presenter route factory.</summary>
    /// <returns>The factory.</returns>
    public static Func<ModelDocument, INativeSceneDrawRoute> Create()
    {
        return CreateRoute;
    }

    /// <summary>Creates a scene input route factory for one exact document.</summary>
    /// <param name="document">The document the input carries.</param>
    /// <returns>The deferred route factory.</returns>
    /// <exception cref="ArgumentNullException">The document is null.</exception>
    public static Func<INativeSceneDrawRoute> ForDocument(ModelDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        return () => CreateRoute(document);
    }

    /// <summary>Plans and creates one resource-free route.</summary>
    /// <param name="document">The exact document.</param>
    /// <returns>The route.</returns>
    /// <exception cref="ArgumentNullException">The document is null.</exception>
    /// <exception cref="NotSupportedException">A refusal naming the material or primitive and the reason.</exception>
    public static ScenePs1GpuRoute CreateRoute(ModelDocument document)
    {
        return new ScenePs1GpuRoute(ScenePs1GpuRoutePlan.Create(document));
    }

    /// <summary>The colour domain a document's scene input declares for its PS1 GPU route.</summary>
    /// <param name="document">The document.</param>
    /// <returns>
    ///     <see cref="NativeSceneColorDomain.DisplaySrgbOpaque" /> when its programs are display-encoded, otherwise
    ///     <see cref="NativeSceneColorDomain.LinearLightSrgb" />, the default (a document without programs included).
    /// </returns>
    /// <exception cref="ArgumentNullException">The document is null.</exception>
    public static NativeSceneColorDomain ColorDomain(ModelDocument document)
    {
        return ScenePs1GpuRoutePlan.ColorDomainOf(document);
    }
}
