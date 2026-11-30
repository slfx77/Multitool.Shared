// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Records application shaders within the existing scene host's guarded native preparation and draw callbacks.</summary>
/// <remarks>
///     Methods run synchronously on the native owner thread. Contexts and their handles are borrowed only for the
///     current callback; implementations must not submit work, retain contexts or release Shared resources. Color and
///     inspection must render the same posed geometry and coverage. This profile does not admit shader displacement;
///     CPU bounds, collision and candidate filtering continue to use Shared's published pose. Shared's shader constants
///     never reach a route's program: a route honors the material's declared blend cutoff
///     (<c>SceneMaterial.BlendAlphaCutoff</c>), mask edge (<c>SceneMaterial.MaskEdge</c>) and back-face lighting
///     (<c>SceneRenderState.BackFaceLighting</c>) in its own shaders, reading them from the material, in color and
///     inspection alike.
/// </remarks>
public interface IDirect3D12NativeSceneDrawRoute : INativeSceneDrawRoute
{
    /// <summary>Creates owned resources after Shared has retained this uninitialized owner.</summary>
    /// <param name="context">Invocation-scoped preparation access to the retained native device.</param>
    /// <param name="sampleCount">Actual scene color/depth sample count selected by the host.</param>
    /// <remarks>Own every native child before fallible initialization; partial failure remains reachable for retirement.</remarks>
    void Initialize(in Direct3D12PreparationContext context, uint sampleCount);

    /// <summary>Records one admitted source primitive's actual color pass without submitting or presenting.</summary>
    /// <param name="context">Exact instance, pass, sampled state and borrowed frame/geometry bindings.</param>
    /// <remarks>A failure faults the attempt; Shared does not replay this draw through its stock shader.</remarks>
    void RecordColor(in NativeSceneDrawContext context);

    /// <summary>Records matching original-instance and triangle identity with the color draw's geometry and coverage.</summary>
    /// <param name="context">Exact inspection pass, source identity, sampled state and borrowed native bindings.</param>
    /// <remarks>Respect the host's integer inspection output contract, face restriction and translated query viewport.</remarks>
    void RecordInspection(in NativeSceneDrawContext context);
}
