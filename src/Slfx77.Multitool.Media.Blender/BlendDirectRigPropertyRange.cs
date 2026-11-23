// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Retains the exact prepared candidate and closed source-time window owning a raw property enclosure.</summary>
/// <remarks>A null clip denotes the unanimated copied rest properties and has a zero-width time domain at zero.</remarks>
internal sealed record BlendDirectRigPropertyRange(BlendDirectRigEvaluator Owner, int? SourceClip, int Joint,
    string Property, float StartSeconds, float StopSeconds, BlendDirectRigCurveRange Range);
