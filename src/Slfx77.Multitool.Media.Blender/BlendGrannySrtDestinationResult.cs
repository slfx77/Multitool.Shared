// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Owns the exact emitted matrix buffers and separately scoped source and destination certificates.</summary>
/// <param name="Source">The retained analytic source conversion.</param>
/// <param name="Times">Private Float32 playback-second keys.</param>
/// <param name="Values">Private row-major values, sixteen per key, without native cubic handles.</param>
/// <param name="SegmentInterpolations">Outgoing LINEAR or STEP policies.</param>
/// <param name="SourceRuntimeLocalEnvelope">Complete source-runtime hull over the reached source window.</param>
/// <param name="RuntimeLocalEnvelope">Complete destination-runtime hull over the playback window.</param>
/// <param name="SourceAbsoluteError">Ordinary or selector-bridge source error, whichever is greater.</param>
/// <param name="ClockAbsoluteError">Clock, time-tier and existing retimed-handle error in component units.</param>
/// <param name="ChordAbsoluteError">Analytically bounded destination cubic-to-chord replacement error.</param>
/// <param name="EvaluationAbsoluteError">Float32 LINEAR arithmetic and subnormal-input/output error.</param>
/// <param name="SnapAbsoluteError">Value error from key-search snapping and native frame-time rounding.</param>
/// <param name="MaximumPlaybackTimeErrorSeconds">Combined native frame rounding and fuzzy key-search displacement.</param>
/// <param name="Magnitude">Global certified normalization magnitude, at least one.</param>
/// <param name="CompleteAbsoluteLocalError">Outward sum of all five independent absolute error charges.</param>
internal sealed record BlendGrannySrtDestinationResult(
    SceneGranny1SrtComponentConversionResult Source,
    IReadOnlyList<float> Times,
    IReadOnlyList<float> Values,
    IReadOnlyList<SceneInterpolation> SegmentInterpolations,
    SceneAffineMatrixEnvelope SourceRuntimeLocalEnvelope,
    SceneAffineMatrixEnvelope RuntimeLocalEnvelope,
    double SourceAbsoluteError,
    double ClockAbsoluteError,
    double ChordAbsoluteError,
    double EvaluationAbsoluteError,
    double SnapAbsoluteError,
    double MaximumPlaybackTimeErrorSeconds,
    double Magnitude,
    double CompleteAbsoluteLocalError);
