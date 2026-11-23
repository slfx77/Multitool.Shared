// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Owns a target-free numeric curve with one through four independent components.</summary>
/// <remarks>
///     Clocks, targets and source policy belong to the containing track. Width four has ordinary numeric
///     semantics: components are never normalized, hemisphere-adjusted or interpreted as a quaternion. Signed source
///     times are retained structurally; a document track must supply or inherit an explicit clock to use them.
/// </remarks>
public sealed class SceneCurve
{
    /// <summary>Copies and validates an exact numeric curve without synthesizing keys or replacing source payloads.</summary>
    /// <param name="componentCount">The complete numeric vector width, from one through four.</param>
    /// <param name="times">Strictly increasing finite source seconds; empty for constants and B-splines.</param>
    /// <param name="values">Key-major values; Hermite and CubicSpline keys contain incoming, value and outgoing triples.</param>
    /// <param name="interpolation">The numeric interpolation policy, including explicit source TBC or B-spline payloads.</param>
    /// <param name="state">Keyed or Constant; an undriven declaration belongs to a track, not a sampled curve.</param>
    /// <param name="staticValue">The exact constant vector or optional keyed fallback; keyed sampling never substitutes it.</param>
    /// <param name="spline">An immutable, exact-width source B-spline, with empty ordinary key arrays.</param>
    /// <param name="tbcParameters">Original named parameters in key order, for TBC only.</param>
    /// <param name="tbcEndpoints">Explicit normalized boundary tangents for every multi-key TBC curve.</param>
    /// <exception cref="ArgumentOutOfRangeException">The component count is outside one through four.</exception>
    /// <exception cref="ArgumentNullException">A required key sequence is null.</exception>
    /// <exception cref="ArgumentException">A source collection contains a null object entry.</exception>
    /// <exception cref="InvalidDataException">The state, interpolation or numeric payload is inconsistent.</exception>
    public SceneCurve(int componentCount, IEnumerable<float> times, IEnumerable<float> values,
        SceneInterpolation interpolation = SceneInterpolation.Linear,
        SceneAnimationChannelState state = SceneAnimationChannelState.Keyed, IEnumerable<float>? staticValue = null,
        SceneBSplineCurve? spline = null, IEnumerable<SceneTbcParameters>? tbcParameters = null,
        SceneTbcEndpointTangents? tbcEndpoints = null)
    {
        if (componentCount is < 1 or > 4)
        {
            throw new ArgumentOutOfRangeException(nameof(componentCount));
        }

        ComponentCount = componentCount;
        Times = SceneCollections.Copy(times);
        Values = SceneCollections.Copy(values);
        Interpolation = interpolation;
        State = state;
        StaticValue = staticValue is null ? null : SceneCollections.Copy(staticValue);
        Spline = spline;
        TbcParameters = tbcParameters is null ? null : SceneCollections.Copy(tbcParameters);
        TbcEndpoints = tbcEndpoints;
        SceneCurveValidation.Validate(this, true, CancellationToken.None);
    }

    /// <summary>The complete number of independently sampled numeric components.</summary>
    public int ComponentCount { get; }

    /// <summary>Whether the curve samples its original keys or holds its exact static vector.</summary>
    public SceneAnimationChannelState State { get; }

    /// <summary>The owned, unchanged source key times, including signed source origins.</summary>
    public IReadOnlyList<float> Times { get; }

    /// <summary>The owned key-major values and any declared incoming and outgoing source tangents.</summary>
    public IReadOnlyList<float> Values { get; }

    /// <summary>The numeric interpolation policy; no quaternion behavior is inferred from the width.</summary>
    public SceneInterpolation Interpolation { get; }

    /// <summary>The complete constant vector or original keyed fallback, without implicit normalization.</summary>
    public IReadOnlyList<float>? StaticValue { get; }

    /// <summary>The original immutable B-spline controls, without expanded synthetic keys.</summary>
    public SceneBSplineCurve? Spline { get; }

    /// <summary>The original named TBC parameters in exact key order.</summary>
    public IReadOnlyList<SceneTbcParameters>? TbcParameters { get; }

    /// <summary>The explicit first outgoing and last incoming normalized-segment TBC tangents.</summary>
    public SceneTbcEndpointTangents? TbcEndpoints { get; }

    /// <summary>Samples the existing numeric interpolation implementation and publishes one completed component vector.</summary>
    /// <param name="seconds">Finite signed source time; keyed curves hold their nearest endpoint outside the interval.</param>
    /// <param name="destination">At least ComponentCount slots; trailing slots remain unchanged.</param>
    /// <param name="cancellationToken">Cancels before evaluation and before publishing the completed sample.</param>
    /// <exception cref="ArgumentOutOfRangeException">The sample time is nonfinite.</exception>
    /// <exception cref="ArgumentException">The destination is shorter than the component domain.</exception>
    /// <exception cref="OperationCanceledException">Sampling was canceled; the destination remains unchanged.</exception>
    /// <exception cref="ArithmeticException">
    ///     Interpolation cannot produce a finite component; the destination remains
    ///     unchanged.
    /// </exception>
    /// <remarks>
    ///     Ordinary and TBC sampling costs O(log keys + components) time and O(1) scratch; B-spline sampling uses
    ///     its bounded degree-dependent evaluator. Samples never change source arrays or depend on earlier calls.
    /// </remarks>
    public void Sample(float seconds, Span<float> destination, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!float.IsFinite(seconds))
        {
            throw new ArgumentOutOfRangeException(nameof(seconds));
        }

        if (destination.Length < ComponentCount)
        {
            throw new ArgumentException("The destination is shorter than the curve component domain.",
                nameof(destination));
        }

        Span<float> storage = stackalloc float[4];
        var sample = storage[..ComponentCount];
        if (State == SceneAnimationChannelState.Constant)
        {
            for (var component = 0; component < ComponentCount; component++)
            {
                sample[component] = StaticValue![component];
            }
        }
        else if (Spline is { } spline)
        {
            spline.Sample(seconds, sample, cancellationToken);
        }
        else if (Interpolation == SceneInterpolation.Tbc)
        {
            ScenePoseChannel.SampleTbc(Times, Values, TbcParameters!, TbcEndpoints, seconds, sample, cancellationToken);
        }
        else
        {
            ScenePoseChannel.Sample(Times, Values, Interpolation, seconds, sample, cancellationToken);
        }

        cancellationToken.ThrowIfCancellationRequested();
        sample.CopyTo(destination);
    }
}
