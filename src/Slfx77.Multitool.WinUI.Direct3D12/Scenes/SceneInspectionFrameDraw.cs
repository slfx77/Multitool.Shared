// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Records the inspection draw of one original draw instance into the whole-frame inspection target.</summary>
/// <typeparam name="TState">The renderer state, passed without a per-frame closure.</typeparam>
/// <param name="context">The active recording scope of the full-size integer target.</param>
/// <param name="state">The renderer state.</param>
/// <param name="instanceIndex">The original pose draw-instance index.</param>
/// <returns>True when the draw changed bindings that must be restored before the next draw.</returns>
internal delegate bool SceneInspectionFrameDraw<in TState>(in Direct3D12FrameContext context, TState state,
    int instanceIndex);
