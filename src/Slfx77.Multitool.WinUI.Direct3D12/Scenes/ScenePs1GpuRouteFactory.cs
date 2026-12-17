// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Creates PS1 GPU routes for the draw route factories of scene inputs and world presenters.</summary>
/// <remarks>
///     <para>
///         <see cref="Create" /> returns the <see cref="Func{T, TResult}" /> a
///         <c>NativeWorldScenePresenterOptions.DrawRouteFactory</c> takes; <see cref="ForDocument(ModelDocument)" />
///         returns the one a
///         <see cref="NativeSceneInput" /> takes. A document without PS1 GPU programs gets an empty route, which declares
///         no primitive, so every primitive draws on the stock path. A document with programs is drawn whole by the route
///         and declares the colour domain its programs need (<see cref="ColorDomain" />): the scene input declares it.
///         An application whose engine rewrites corners every frame passes a supplier of its
///         <see cref="INativeScenePs1CornerSource" />
///         (<see cref="ForDocument(ModelDocument, Func{INativeScenePs1CornerSource})" />), which the route factory
///         calls once per route, so each route owns its source; the inspection fill (O8) is a
///         <see cref="ScenePs1GpuRouteOptions" /> choice that is off by default.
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

    /// <summary>Creates a scene input route factory for one exact document whose corners a source rewrites each frame.</summary>
    /// <param name="document">The document the input carries.</param>
    /// <param name="corners">
    ///     Supplies each route its corner source, or null for none. The returned factory calls it once per route, on the
    ///     thread that runs the factory; the route reads that source's targets then, once, and calls its
    ///     <see cref="INativeScenePs1CornerSource.Write" /> on its own host's thread. A supplier that returns a new
    ///     source each time gives each route its own; one that returns a shared source makes it take Write calls from
    ///     every host that runs the factory (a live view and a <see cref="NativeSceneCapture" />) at the same time, so
    ///     that source must tolerate concurrent calls.
    /// </param>
    /// <returns>The deferred route factory.</returns>
    /// <exception cref="ArgumentNullException">The document is null.</exception>
    public static Func<INativeSceneDrawRoute> ForDocument(ModelDocument document,
        Func<INativeScenePs1CornerSource>? corners)
    {
        return ForDocument(document, corners, ScenePs1GpuRouteOptions.Default);
    }

    /// <summary>Creates a scene input route factory for one exact document, a corner source supplier and the options.</summary>
    /// <param name="document">The document the input carries.</param>
    /// <param name="corners">
    ///     Supplies each route its corner source, or null for none. The returned factory calls it once per route, on the
    ///     thread that runs the factory; the route reads that source's targets then, once, and calls its
    ///     <see cref="INativeScenePs1CornerSource.Write" /> on its own host's thread. A supplier that returns a new
    ///     source each time gives each route its own; one that returns a shared source makes it take Write calls from
    ///     every host that runs the factory (a live view and a <see cref="NativeSceneCapture" />) at the same time, so
    ///     that source must tolerate concurrent calls.
    /// </param>
    /// <param name="options">The application's choices.</param>
    /// <returns>The deferred route factory.</returns>
    /// <exception cref="ArgumentNullException">The document or the options are null.</exception>
    public static Func<INativeSceneDrawRoute> ForDocument(ModelDocument document,
        Func<INativeScenePs1CornerSource>? corners, ScenePs1GpuRouteOptions options)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(options);
        return () => CreateRoute(document, corners?.Invoke(), options);
    }

    /// <summary>Plans and creates one resource-free route with a corner source and the options.</summary>
    /// <param name="document">The exact document.</param>
    /// <param name="corners">
    ///     The route's corner source, or null for none. Its targets are read now, once, and must be the same every time
    ///     they are read; the route calls its <see cref="INativeScenePs1CornerSource.Write" /> on its own host's thread.
    ///     A caller whose own route factory passes one source to every route it creates (a live view and a
    ///     <see cref="NativeSceneCapture" /> may both run that factory) makes that source take Write calls from those
    ///     hosts' threads at the same time, so the source must tolerate concurrent calls.
    /// </param>
    /// <param name="options">The application's choices.</param>
    /// <returns>The route.</returns>
    /// <exception cref="ArgumentNullException">The document or the options are null.</exception>
    /// <exception cref="NotSupportedException">A refusal naming the material, primitive or corner target and the reason.</exception>
    public static ScenePs1GpuRoute CreateRoute(ModelDocument document, INativeScenePs1CornerSource? corners,
        ScenePs1GpuRouteOptions options)
    {
        return new ScenePs1GpuRoute(ScenePs1GpuRoutePlan.Create(document, corners, options));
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
