using Slfx77.Multitool.Core.Models.Sources;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Temporarily retains one item's detailed rows until its streaming report entry is flushed.</summary>
/// <param name="Result">The compact terminal result.</param>
/// <param name="Coverage">The complete independent source classifications, or null before reading.</param>
/// <param name="Fidelity">The complete writer feature results, or null before admission.</param>
/// <param name="PrepareRetry">Pins the bounded reader's original source choices for a fresh, conservatively admitted attempt.</param>
internal sealed record ModelConversionDetail(
    ModelConversionItemResult Result,
    ModelSourceCoverage? Coverage = null,
    ModelFidelityReport? Fidelity = null,
    Action<ModelReadContext>? PrepareRetry = null);
