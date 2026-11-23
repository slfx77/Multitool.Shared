// SPDX-License-Identifier: 0BSD

using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Owns same-time matrix reference derivatives and independent runtime errors for one written local.</summary>
/// <remarks>
///     The playback parameter is output seconds. The caller first admits the complete immutable written
///     node and channels under the factory's explicit profile (ordinary TRS, a static matrix or admitted matrix lanes).
///     The ordinary TRS factory retains the pinned .NET 10/SharpGLTF profile. This optional certificate neither
///     replaces that admission nor establishes correspondence with a source animation. Its three phases retain
///     one interpolation branch; unavailable evidence leaves the caller's original proof unchanged.
/// </remarks>
public sealed class SceneTrsLocalMotion
{
    private readonly Node[][] _phases;

    /// <summary>Retains three privately owned matrix certificates on one inclusive output-time interval.</summary>
    private SceneTrsLocalMotion(float first, float last, Node[][] phases)
    {
        StartSeconds = first;
        StopSeconds = last;
        _phases = phases;
    }

    /// <summary>The inclusive stored output-time start.</summary>
    public float StartSeconds { get; }

    /// <summary>The inclusive stored output-time end.</summary>
    public float StopSeconds { get; }

    /// <summary>Returns the complete interval, first endpoint or final endpoint without exposing mutable ownership.</summary>
    /// <param name="phase">Zero for the interval, one for its start, or two for its end.</param>
    /// <returns>Sixteen row-major reference and runtime-error lanes.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The phase is outside zero through two.</exception>
    internal ReadOnlySpan<Node> Phase(int phase)
    {
        if ((uint)phase >= 3)
        {
            throw new ArgumentOutOfRangeException(nameof(phase));
        }

        return _phases[phase];
    }

    /// <summary>Retains an already admitted, time-independent actual local image with zero derivatives.</summary>
    /// <param name="actualStaticRuntime">The complete executed static affine image, including earlier arithmetic.</param>
    /// <param name="first">Finite nonnegative output start.</param>
    /// <param name="last">Finite output end at least the start.</param>
    /// <param name="cancellationToken">Cancels validation and publication.</param>
    /// <returns>An opaque constant owner; no additional rounding or output transform is introduced.</returns>
    /// <exception cref="ArgumentNullException">The runtime image is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The time interval is invalid.</exception>
    /// <exception cref="OperationCanceledException">Cancellation was requested.</exception>
    /// <remarks>
    ///     An uncertain static image denotes one constant value throughout the interval, not a moving
    ///     independent value. Callers must not pass a time-varying envelope to this factory.
    /// </remarks>
    public static SceneTrsLocalMotion CreateConstant(SceneAffineMatrixEnvelope actualStaticRuntime,
        float first, float last, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(actualStaticRuntime);
        ValidateWindow(first, last);
        var values = new Node[16];
        for (var lane = 0; lane < values.Length; lane++)
        {
            values[lane] = new Node(actualStaticRuntime.Components[lane], SceneClockInterval.Exact(0),
                SceneClockInterval.Exact(0), 0);
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new SceneTrsLocalMotion(first, last, [values, values, values]);
    }

    /// <summary>Retains the smooth reference of one admitted matrix-lane chord, with its independent execution losses.</summary>
    /// <param name="left">Sixteen stored matrix lanes at the chord's first key.</param>
    /// <param name="right">Sixteen stored matrix lanes at its last key.</param>
    /// <param name="keyFirst">The finite first stored key.</param>
    /// <param name="keyLast">The strictly later stored key.</param>
    /// <param name="first">The inclusive output-window start inside that chord.</param>
    /// <param name="last">The inclusive output-window end inside that chord.</param>
    /// <param name="executionErrors">Sixteen independently proved arithmetic and lookup-displacement bounds.</param>
    /// <param name="cancellationToken">Cancels validation and publication.</param>
    /// <returns>Opaque full/start/end matrix motion, without interpreting the lanes as TRS.</returns>
    /// <remarks>
    ///     The caller proves the actual matrix-lane profile and branch coverage, including fuzzy lookup and
    ///     time conversion. Errors cover those operations separately; no derivative is taken through a store or lookup.
    ///     All sixteen lanes are retained. This factory makes no source/target correspondence claim.
    /// </remarks>
    public static SceneTrsLocalMotion CreateLinearMatrix(IReadOnlyList<float> left, IReadOnlyList<float> right,
        float keyFirst, float keyLast, float first, float last, IReadOnlyList<double> executionErrors,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        ArgumentNullException.ThrowIfNull(executionErrors);
        cancellationToken.ThrowIfCancellationRequested();
        ValidateWindow(first, last);
        if (!float.IsFinite(keyFirst) || !float.IsFinite(keyLast) || keyFirst < 0 || keyLast <= keyFirst ||
            first < keyFirst || last > keyLast || left.Count != 16 || right.Count != 16 || executionErrors.Count != 16)
        {
            throw new ArgumentException("Matrix motion requires sixteen lanes on one complete increasing chord.");
        }

        var phases = new Node[3][];
        var duration = SceneClockInterval.Exact(keyLast) - SceneClockInterval.Exact(keyFirst);
        for (var phase = 0; phase < phases.Length; phase++)
        {
            phases[phase] = new Node[16];
            var start = phase == 2 ? last : first;
            var stop = phase == 1 ? first : last;
            var time = SceneClockInterval.FromBounds(start, stop) - SceneClockInterval.Exact(keyFirst);
            for (var lane = 0; lane < 16; lane++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!float.IsFinite(left[lane]) || !float.IsFinite(right[lane]) ||
                    !double.IsFinite(executionErrors[lane]) || executionErrors[lane] < 0)
                {
                    throw new ArgumentException("Matrix motion lanes and their losses must be finite.");
                }

                var slope = left[lane].Equals(right[lane])
                    ? SceneClockInterval.Exact(0)
                    : (SceneClockInterval.Exact(right[lane]) - SceneClockInterval.Exact(left[lane])) / duration;
                var value = slope.Magnitude().Equals(0d)
                    ? SceneClockInterval.Exact(left[lane])
                    : SceneClockInterval.Exact(left[lane]) + slope * time;
                phases[phase][lane] = new Node(value, slope, SceneClockInterval.Exact(0), executionErrors[lane]);
                phases[phase][lane].RequireFinite();
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new SceneTrsLocalMotion(first, last, phases);
    }

    /// <summary>Attempts a complete derivative certificate on a previously admitted written LINEAR or STEP branch.</summary>
    /// <param name="node">The exact ordinary written node with its admitted authored TRS rest.</param>
    /// <param name="tracks">Zero through three immutable, completely validated written channels for this node.</param>
    /// <param name="first">Finite nonnegative stored output start.</param>
    /// <param name="last">Finite output end at least the start.</param>
    /// <param name="cancellationToken">Cancels branch selection, arithmetic and publication.</param>
    /// <returns>Full/start/end evidence, or null for an unsupported branch or optional arithmetic enclosure.</returns>
    /// <exception cref="ArgumentNullException">The node or track collection is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The output-time interval is invalid.</exception>
    /// <exception cref="OperationCanceledException">Cancellation is never converted to unavailable evidence.</exception>
    /// <remarks>
    ///     Complete key ordering, payload and finite runtime-domain admission remain the prepared writer
    ///     owner's prerequisite. Each query searches at most three immutable tracks in O(log K) time and uses
    ///     constant storage. Key crossings, including a final endpoint owned by the next branch, return null.
    ///     Float32 time division, Lerp/SLERP, quaternion sanitation and matrix arithmetic retain separate losses;
    ///     derivatives describe their smooth reference, never the discontinuous rounded execution.
    /// </remarks>
    public static SceneTrsLocalMotion? TryCreate(SceneNode node, IReadOnlyList<SceneTransformTrack> tracks,
        float first, float last, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(tracks);
        ValidateWindow(first, last);
        try
        {
            if (node.LocalTrs is not { } rest || node.WorldComposition != SceneWorldComposition.Standard ||
                node.Granny2Transform is not null || node.RigidSkinBinding is not null ||
                node.Billboard is not null || node.Presentation is not null || tracks.Count > 3)
            {
                return null;
            }

            var selected = new SceneTransformTrack?[3];
            var branches = new int[3];
            foreach (var track in tracks)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var property = track.Property switch
                {
                    SceneTransformProperty.Translation => 0,
                    SceneTransformProperty.Rotation => 1,
                    SceneTransformProperty.Scale => 2,
                    _ => -1
                };
                if (property < 0 || selected[property] is not null ||
                    !SceneTrsLocalTaylor.TrySelect(track, first, last, out var branch))
                {
                    return null;
                }

                selected[property] = track;
                branches[property] = branch;
            }

            var phases = new Node[3][];
            phases[0] = SceneTrsLocalTaylor.Enclose(rest, selected, branches, first, last, cancellationToken);
            phases[1] = SceneTrsLocalTaylor.Enclose(rest, selected, branches, first, first, cancellationToken);
            phases[2] = SceneTrsLocalTaylor.Enclose(rest, selected, branches, last, last, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            return new SceneTrsLocalMotion(first, last, phases);
        }
        catch (NotSupportedException)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return null;
        }
        catch (ArithmeticException)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return null;
        }
    }

    /// <summary>Checks the common inclusive output-time domain before attempting optional arithmetic.</summary>
    private static void ValidateWindow(float first, float last)
    {
        if (!float.IsFinite(first) || first < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(first));
        }

        if (!float.IsFinite(last) || last < first)
        {
            throw new ArgumentOutOfRangeException(nameof(last));
        }
    }
}
