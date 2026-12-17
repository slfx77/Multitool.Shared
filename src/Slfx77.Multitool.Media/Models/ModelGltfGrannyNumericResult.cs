// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Retains derived standard keys and independent value, clock and source-boundary certificates.</summary>
/// <param name="Track">Clock-free standard GLB playback, without modifying the source payload.</param>
/// <param name="Precision">The value domain, allowance and earlier polynomial-storage error.</param>
/// <param name="ValueError">Aggregate source storage, clock and bridge-fitting error in that domain.</param>
/// <param name="ValueLimit">The established value allowance, including an admitted visual clock tier.</param>
/// <param name="ClockErrorUlp">Output key-time placement error, independently bounded by two ULP.</param>
/// <param name="TimeTier">Any separately admitted affine approximation of Float32 source-clock arithmetic.</param>
/// <param name="BoundaryShiftSeconds">Inclusive STEP transition displacement in source seconds.</param>
/// <param name="BridgeSeconds">Largest adjacent-Float32 source jump or uncertified quadratic chord interval in seconds.</param>
internal sealed record ModelGltfGrannyNumericResult(
    SceneTransformTrack Track,
    SceneClockPrecision Precision,
    double ValueError,
    double ValueLimit,
    double ClockErrorUlp,
    SceneClockTimeTier TimeTier,
    double BoundaryShiftSeconds,
    double BridgeSeconds);
