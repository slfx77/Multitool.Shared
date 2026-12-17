// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Borrows a source numeric channel while retaining its domain, placement and component identities.</summary>
/// <param name="SourceDomain">The original ordered track collection.</param>
/// <param name="SourceTrack">The original index in that collection.</param>
/// <param name="Node">The exact source node, or minus one for a material property target.</param>
/// <param name="Property">The native binding family.</param>
/// <param name="ComponentOffset">The first axis or morph target driven by this channel.</param>
/// <param name="Width">The complete numeric component width.</param>
/// <param name="Times">Borrowed immutable source seconds.</param>
/// <param name="Values">Borrowed key-major values and any source tangents.</param>
/// <param name="Interpolation">The source interpolation policy.</param>
/// <param name="State">The driven, constant or undriven declaration.</param>
/// <param name="StaticValue">Original constant or keyed fallback values.</param>
/// <param name="TbcParameters">Named source TBC parameters.</param>
/// <param name="TbcEndpoints">Explicit normalized source boundary tangents.</param>
/// <param name="SourcePolicy">Original priority and evidence, without arbitration.</param>
/// <param name="MatrixTrack">The original full matrix source, lowered without a TRS decomposition.</param>
/// <param name="PlaybackDurationSeconds">The closed destination playback window for matrices and controller clocks.</param>
/// <param name="Spline">The unchanged source controls, retained independently of derived native keys.</param>
/// <param name="TransformTrack">The original transform declaration for source-specific analytic conversion.</param>
/// <param name="ClipClock">The original upstream clock, evaluated before the controller clock.</param>
/// <param name="TrackClock">The original controller clock, retained separately from its derived native keys.</param>
/// <param name="Target">The exact material, texture-layer or visibility identity; null for ordinary node channels.</param>
/// <param name="SourceAnimation">Original clip owner for raw native sampling; not a derived or name-matched clip.</param>
internal sealed record BlendAnimationCurve(
    string SourceDomain,
    int SourceTrack,
    int Node,
    string Property,
    int ComponentOffset,
    int Width,
    IReadOnlyList<float> Times,
    IReadOnlyList<float> Values,
    SceneInterpolation Interpolation,
    SceneAnimationChannelState State,
    IReadOnlyList<float>? StaticValue,
    IReadOnlyList<SceneTbcParameters>? TbcParameters,
    SceneTbcEndpointTangents? TbcEndpoints,
    SceneAnimationTrackSourcePolicy? SourcePolicy,
    SceneMatrixTrack? MatrixTrack = null,
    float PlaybackDurationSeconds = 0,
    SceneBSplineCurve? Spline = null,
    SceneTransformTrack? TransformTrack = null,
    SceneAnimationClock? ClipClock = null,
    SceneAnimationClock? TrackClock = null,
    ScenePropertyTarget? Target = null,
    SceneAnimation? SourceAnimation = null);
