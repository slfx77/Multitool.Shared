// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Creates palette light routes for the existing draw route factories of scene inputs and world presenters.</summary>
/// <remarks>
///     <para>
///         <see cref="Create" /> returns the <see cref="Func{T, TResult}" /> a
///         <c>NativeWorldScenePresenterOptions.DrawRouteFactory</c> takes; <see cref="ForDocument" /> returns the one a
///         <see cref="NativeSceneInput" /> takes. A presenter that serves several sources keeps one factory, so a consumer
///         registers it for every source: a document without programs gets an empty route, which declares no primitive,
///         so every primitive draws on the stock path. Its admission is the routed one, though: a routed input retains
///         source geometry and materials (<c>SceneSampleEvaluator.CreateRetainingSourceGeometry</c>), chosen before the
///         route exists, so a document without programs is not admitted as it would be with no factory; measure that
///         memory on the largest documents before registering it unconditionally.
///     </para>
///     <para>
///         Each call plans the document (CPU only, no native work: <see cref="ScenePaletteLightRoutePlan" />) and builds
///         its arena from the environment's prepared data; a refusal throws <see cref="NotSupportedException" /> naming
///         the material and the reason, and there is no silent fallback. The environment resolver is called on the
///         native owner thread and must be thread-safe and fast (a lookup of environments the consumer built off-thread).
///     </para>
/// </remarks>
public static class ScenePaletteLightRouteFactory
{
    /// <summary>Creates a world presenter route factory.</summary>
    /// <param name="resolve">Resolves an environment id, or returns null.</param>
    /// <returns>The factory.</returns>
    /// <exception cref="ArgumentNullException">The resolver is null.</exception>
    public static Func<ModelDocument, INativeSceneDrawRoute> Create(Func<string, ScenePaletteLightEnvironment?> resolve)
    {
        ArgumentNullException.ThrowIfNull(resolve);
        return document => CreateRoute(document, resolve);
    }

    /// <summary>Creates a scene input route factory for one exact document.</summary>
    /// <param name="document">The document the input carries.</param>
    /// <param name="resolve">Resolves an environment id, or returns null.</param>
    /// <returns>The factory.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public static Func<INativeSceneDrawRoute> ForDocument(ModelDocument document,
        Func<string, ScenePaletteLightEnvironment?> resolve)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(resolve);
        return () => CreateRoute(document, resolve);
    }

    /// <summary>Plans and creates one resource-free route.</summary>
    /// <param name="document">The exact document.</param>
    /// <param name="resolve">The resolver.</param>
    /// <returns>The route.</returns>
    /// <exception cref="NotSupportedException">A refusal naming the material and the reason.</exception>
    public static ScenePaletteLightRoute CreateRoute(ModelDocument document,
        Func<string, ScenePaletteLightEnvironment?> resolve)
    {
        var plan = ScenePaletteLightRoutePlan.Create(document, resolve);
        var data = plan.Environment is { } environment
            ? ScenePaletteLightGpuData.Build(document, environment, plan.Materials,
                plan.Primitives.Select(static route => (route.MeshIndex, route.PrimitiveIndex)).ToArray(),
                plan.Placements)
            : null;
        return new ScenePaletteLightRoute(plan, data);
    }
}
