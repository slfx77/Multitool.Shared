using Slfx77.Multitool.Core.Inspection;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Copies inspection selection and geometric evidence without exposing a provider or borrowed pose.</summary>
/// <param name="Domain">Exact stable source/provider placement domain, or null before lazy preparation or after unbinding.</param>
/// <param name="SelectedTarget">Current exact placement target, or null when no target is selected.</param>
/// <param name="SelectedNodeIndex">
///     Original document node resolved through the provider, or null without a selected
///     target.
/// </param>
/// <param name="CurrentResult">
///     Owned scalar geometric evidence from the current query context, or null after invalidation
///     or without a hit.
/// </param>
/// <param name="HistoryCount">Number of retained prior selections in the bounded history.</param>
/// <remarks>
///     The domain may retain its immutable document, but this record acquires no source lease,
///     sample/native ownership or click authority. It exposes neither the mutable selection controller nor
///     position buffers. Saved copies are historical observations; constructing or copying a record does
///     not make its source, query evidence or selected target current.
/// </remarks>
public sealed record NativeSceneInspectionSnapshot(
    InspectionDomain? Domain,
    InspectionTarget? SelectedTarget,
    int? SelectedNodeIndex,
    InspectionResult? CurrentResult,
    int HistoryCount);
