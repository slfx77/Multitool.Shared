// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Endpoint = Slfx77.Multitool.Core.Models.Export.SceneGranny1SrtComponentEndpoint;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Adaptively lowers a complete qualified Granny local SRT graph using analytic derivative and rounding bounds.</summary>
/// <remarks>
///     This receives Float32 window endpoints in the source-time domain after any separately handled clock.
///     Stable-selector intervals use the
///     continuous reference and runtime error of SceneGranny1SrtCertificate; linear interpolation contributes at most
///     max|f''| times interval width squared divided by eight. Endpoint keys are stored from point enclosures, never
///     fitted
///     to sampled poses. Adjacent Float32 selector crossings use STEP with separate finite time and value bounds: an
///     unrounded time between those endpoints can store only to either endpoint. This is not a smooth reference claim.
///     No destination interpolation/clock arithmetic, parent composition, layer blending, vertex motion or factorization
///     error is included. The certificate already includes the source caller's Float32 time store against its unrounded
///     reference seconds; that error is not charged a second time. <see cref="LowerWindow" /> refuses a window it
///     cannot prove; writers call <see cref="LowerForExport" />, which uses this certificate when it completes within a
///     small bounded effort and otherwise lowers the window by measured deviation
///     (<see cref="SceneGranny1SrtSampledLowering" />), so a file is never refused for an interval the certificate
///     cannot meet. The caller's own Float32 time store alone can exceed the 1e-6 budget on a fast lane: at 6.67 s a
///     lane moving 3.4 per second is charged 8e-7 for half a Float32 step, before any arithmetic or storage.
/// </remarks>
public static class SceneGranny1SrtComponentConversion
{
    /// <summary>The fixed maximum original keys per source domain and maximum total derived keys.</summary>
    public const int MaximumKeys = SceneMatrixComponentConversion.MaximumKeys;

    /// <summary>The conservative peak source, retained, transient and published working allowance.</summary>
    public const long MaximumWorkingBytes = SceneMatrixComponentConversion.MaximumWorkingBytes;

    /// <summary>The unchanged normalized runtime plus storage plus smooth-approximation limit.</summary>
    public const double MaximumNormalizedComponentError =
        SceneMatrixComponentConversion.MaximumNormalizedComponentError;

    /// <summary>The most interval certificates an export lowering spends before it lowers the window by sampling.</summary>
    public const int MaximumCertifiedAttempts = 4_096;

    /// <summary>The most certified keys an export lowering keeps before it lowers the window by sampling.</summary>
    public const int MaximumCertifiedKeys = 1_024;

    /// <summary>Lowers the complete finite playback interval from zero without mapping clocks.</summary>
    /// <param name="source">The immutable source and prepared mapping.</param>
    /// <param name="durationSeconds">The finite nonnegative playback end.</param>
    /// <param name="cancellationToken">Cancels certification, refinement and publication.</param>
    /// <returns>Owned component keys and complete separate error evidence.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Duration is negative or nonfinite.</exception>
    public static SceneGranny1SrtComponentConversionResult Lower(SceneGranny1SrtCurve source, float durationSeconds,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(source);
        if (!float.IsFinite(durationSeconds) || durationSeconds < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(durationSeconds));
        }

        return LowerWindow(source, 0, durationSeconds, cancellationToken);
    }

    /// <summary>Certifies a signed closed source-time window without modifying or truncating any original controls.</summary>
    /// <param name="source">The retained full local SRT expression and source policies.</param>
    /// <param name="startSeconds">Finite inclusive Float32 source start.</param>
    /// <param name="stopSeconds">Finite inclusive Float32 source stop, at least the start.</param>
    /// <param name="cancellationToken">Cancels bounded work before any partial result becomes visible.</param>
    /// <returns>Immutable row-major LINEAR keys with explicitly marked STEP selector bridges and separate bounds.</returns>
    /// <exception cref="ArgumentNullException">Source is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The source window is nonfinite or reversed.</exception>
    /// <exception cref="NotSupportedException">
    ///     The source, proof, value precision, key count or storage budget is
    ///     inadmissible.
    /// </exception>
    /// <exception cref="OperationCanceledException">Conversion was canceled.</exception>
    /// <remarks>
    ///     At most 65,536 point certificates and twice that many interval attempts are performed.
    ///     Each certificate uses logarithmic source lookup and fixed-size expression work; auxiliary memory is bounded.
    ///     Cancellation after initialization retains available conversion counters and the last rejected interval in
    ///     the original exception's Data under GrannySrt-prefixed keys; no partial converted curve is published.
    /// </remarks>
    public static SceneGranny1SrtComponentConversionResult LowerWindow(SceneGranny1SrtCurve source,
        float startSeconds, float stopSeconds, CancellationToken cancellationToken = default)
    {
        var boundaries = Prepare(source, startSeconds, stopSeconds, cancellationToken);
        return Certify(source, startSeconds, boundaries, MaximumKeys, 2 * MaximumKeys, false, cancellationToken);
    }

    /// <summary>
    ///     Lowers a window for a writer: the certificate when it completes within <see cref="MaximumCertifiedKeys" />
    ///     keys and <see cref="MaximumCertifiedAttempts" /> interval attempts, otherwise measured LINEAR keys.
    /// </summary>
    /// <param name="source">The retained full local SRT expression and source policies.</param>
    /// <param name="startSeconds">Finite inclusive Float32 source start.</param>
    /// <param name="stopSeconds">Finite inclusive Float32 source stop, at least the start.</param>
    /// <param name="cancellationToken">Cancels both attempts before any result is published.</param>
    /// <returns>
    ///     A certified result, or a sampled one (<see cref="SceneGranny1SrtComponentConversionResult.IsCertified" />
    ///     false) that quotes the certificate's refusal; never a refusal for an interval the certificate cannot meet.
    /// </returns>
    /// <exception cref="ArgumentNullException">Source is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The source window is nonfinite or reversed.</exception>
    /// <exception cref="NotSupportedException">
    ///     The input is outside the bounded domain (more than 65,536 controls or boundaries, or the 128 MiB reservation),
    ///     or the qualified runtime cannot sample it (a zero knot divisor or a nonfinite result).
    /// </exception>
    /// <exception cref="OperationCanceledException">Conversion was canceled.</exception>
    /// <remarks>
    ///     The measured lowering runs first; it is cheap (a few runtime samples per key). Its key count is a lower
    ///     estimate of the certificate's: a certified interval must fit its chord bound in what the runtime and storage
    ///     charges leave of the same 1e-6, a measured one only its sampled chord. When the measured keys already exceed
    ///     <see cref="MaximumCertifiedKeys" />, the certificate is not attempted. Otherwise it is attempted and also stops
    ///     at the first rejected interval whose runtime and storage charges alone reach the budget, since no narrower
    ///     interval can then meet it. A certificate interval costs about two milliseconds, so on the Jimmy and Cindy
    ///     idles only the 20 and 25 tracks with at most 1,024 measured keys pay for an attempt, and only 3 of each are
    ///     not near-constant.
    /// </remarks>
    public static SceneGranny1SrtComponentConversionResult LowerForExport(SceneGranny1SrtCurve source,
        float startSeconds, float stopSeconds, CancellationToken cancellationToken = default)
    {
        var boundaries = Prepare(source, startSeconds, stopSeconds, cancellationToken);
        var measured = SceneGranny1SrtSampledLowering.Lower(source, startSeconds, stopSeconds,
            "The certificate has not been attempted yet.", cancellationToken);
        if (measured.Times.Count > MaximumCertifiedKeys)
        {
            return SceneGranny1SrtSampledLowering.Relabel(measured, string.Create(CultureInfo.InvariantCulture,
                $"The measured lowering needs {measured.Times.Count:N0} keys, more than the certificate's export allowance of {MaximumCertifiedKeys:N0} keys, so the certificate was not attempted."));
        }

        try
        {
            return Certify(source, startSeconds, boundaries, MaximumCertifiedKeys, MaximumCertifiedAttempts, true,
                cancellationToken);
        }
        catch (NotSupportedException refusal)
        {
            return SceneGranny1SrtSampledLowering.Relabel(measured, refusal.Message);
        }
    }

    /// <summary>Validates the window and refuses out-of-domain input before either lowering starts.</summary>
    /// <returns>The certificate's sorted boundaries.</returns>
    private static float[] Prepare(SceneGranny1SrtCurve source, float startSeconds, float stopSeconds,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(source);
        if (!float.IsFinite(startSeconds))
        {
            throw new ArgumentOutOfRangeException(nameof(startSeconds));
        }

        if (!float.IsFinite(stopSeconds) || stopSeconds < startSeconds)
        {
            throw new ArgumentOutOfRangeException(nameof(stopSeconds));
        }

        Reserve(source);
        return SceneGranny1SrtCertificate.Boundaries(source, startSeconds, stopSeconds, cancellationToken);
    }

    /// <summary>Runs the adaptive certificate under the given key and attempt allowances.</summary>
    /// <param name="source">The retained source.</param>
    /// <param name="startSeconds">The window start, the first boundary.</param>
    /// <param name="boundaries">The certificate's sorted boundaries.</param>
    /// <param name="maximumKeys">The most keys admitted.</param>
    /// <param name="maximumAttempts">The most interval attempts.</param>
    /// <param name="stopWhenHopeless">Whether to stop at an interval no narrower interval can make admissible.</param>
    /// <param name="cancellationToken">Cancels the certificate; counters are attached to the exception.</param>
    /// <returns>The certified result.</returns>
    /// <exception cref="NotSupportedException">The certificate cannot be completed within its allowances.</exception>
    private static SceneGranny1SrtComponentConversionResult Certify(SceneGranny1SrtCurve source, float startSeconds,
        float[] boundaries, int maximumKeys, int maximumAttempts, bool stopWhenHopeless,
        CancellationToken cancellationToken)
    {
        var first = Point(source, startSeconds, cancellationToken);
        var keys = new List<Endpoint> { first };
        var segments = new List<SceneGranny1SrtComponentSegment>();
        var work = new Stack<(Endpoint Start, Endpoint Stop)>();
        var createdKeys = 1;
        var attempts = 0;
        var boundary = 0;
        var activeStart = startSeconds;
        var activeStop = startSeconds;
        SceneGranny1SrtComponentSegment? lastRejected = null;
        try
        {
            for (boundary = 1; boundary < boundaries.Length; boundary++)
            {
                activeStart = keys[^1].Time;
                activeStop = boundaries[boundary];
                AdmitKey(ref createdKeys, maximumKeys);
                var end = Point(source, boundaries[boundary], cancellationToken);
                work.Push((keys[^1], end));
                while (work.TryPop(out var interval))
                {
                    activeStart = interval.Start.Time;
                    activeStop = interval.Stop.Time;
                    cancellationToken.ThrowIfCancellationRequested();
                    if (++attempts > maximumAttempts)
                    {
                        throw new NotSupportedException(
                            "Granny SRT conversion exceeded its bounded certificate work allowance.");
                    }

                    SceneGranny1SrtComponentSegment? accepted;
                    SceneGranny1SrtComponentSegment? rejected = null;
                    if (CrossesSelector(source, interval.Start.Time, interval.Stop.Time))
                    {
                        accepted = Bridge(interval.Start, interval.Stop);
                    }
                    else
                    {
                        accepted = Smooth(source, interval.Start, interval.Stop, out rejected, cancellationToken);
                    }

                    if (rejected is { } rejectedProof)
                    {
                        lastRejected = rejectedProof;
                    }

                    if (accepted is { } segment)
                    {
                        keys.Add(interval.Stop);
                        segments.Add(segment);
                        continue;
                    }

                    var middleTime = (float)(((double)interval.Start.Time + interval.Stop.Time) * .5);
                    if (!(middleTime > interval.Start.Time && middleTime < interval.Stop.Time))
                    {
                        if (rejected is { } evidence)
                        {
                            throw new NotSupportedException(string.Create(CultureInfo.InvariantCulture,
                                $"A Granny SRT interval cannot meet the component budget at Float32 time resolution. Source interval=[{interval.Start.Time:R}, {interval.Stop.Time:R}]; runtime absolute={evidence.MaximumAbsoluteRuntimeError:R}, normalized={evidence.MaximumNormalizedRuntimeError:R}; storage absolute={evidence.MaximumAbsoluteStorageError:R}, normalized={evidence.MaximumNormalizedStorageError:R}; approximation absolute={evidence.MaximumAbsoluteApproximationError:R}, normalized={evidence.MaximumNormalizedApproximationError:R}; normalized total={evidence.MaximumNormalizedComponentError:R}, limit={MaximumNormalizedComponentError:R}."));
                        }

                        throw new NotSupportedException(string.Create(CultureInfo.InvariantCulture,
                            $"A Granny SRT interval cannot meet the component budget at Float32 time resolution. Source interval=[{interval.Start.Time:R}, {interval.Stop.Time:R}] has no finite complete interval certificate."));
                    }

                    if (stopWhenHopeless && rejected is { } hopeless && IsHopeless(hopeless))
                    {
                        throw new NotSupportedException(string.Create(CultureInfo.InvariantCulture,
                            $"A Granny SRT interval's runtime and storage charges alone reach the component budget, so no narrower interval can meet it. Source interval=[{interval.Start.Time:R}, {interval.Stop.Time:R}]; runtime normalized={hopeless.MaximumNormalizedRuntimeError:R}, storage normalized={hopeless.MaximumNormalizedStorageError:R}, limit={MaximumNormalizedComponentError:R}."));
                    }

                    AdmitKey(ref createdKeys, maximumKeys);
                    var middle = Point(source, middleTime, cancellationToken);
                    work.Push((middle, interval.Stop));
                    work.Push((interval.Start, middle));
                }
            }

            var times = new float[keys.Count];
            var values = new float[checked(keys.Count * 16)];
            var magnitude = 1d;
            for (var key = 0; key < keys.Count; key++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                times[key] = keys[key].Time;
                keys[key].Values.CopyTo(values, key * 16);
                foreach (var value in keys[key].Values)
                {
                    magnitude = Math.Max(magnitude, Math.Abs((double)value));
                }
            }

            var result = new SceneGranny1SrtComponentConversionResult(source, times, values, segments.ToArray(),
                first.Error, magnitude);
            cancellationToken.ThrowIfCancellationRequested();
            return result;
        }
        catch (OperationCanceledException failure)
        {
            // Allocate diagnostic metadata only after cancellation. Preserve the same exception, token and stack;
            // admitted keys include an in-progress point, whereas accepted keys form the completed prefix.
            failure.Data["GrannySrt.Attempts"] = attempts;
            failure.Data["GrannySrt.AdmittedKeys"] = createdKeys;
            failure.Data["GrannySrt.AcceptedKeys"] = keys.Count;
            failure.Data["GrannySrt.AcceptedSegments"] = segments.Count;
            failure.Data["GrannySrt.PendingIntervals"] = work.Count;
            failure.Data["GrannySrt.BoundaryIndex"] = boundary;
            failure.Data["GrannySrt.BoundaryCount"] = boundaries.Length;
            failure.Data["GrannySrt.ActiveStartSeconds"] = activeStart;
            failure.Data["GrannySrt.ActiveStopSeconds"] = activeStop;
            failure.Data["GrannySrt.LastAcceptedSeconds"] = keys[^1].Time;
            if (lastRejected is { } rejected)
            {
                failure.Data["GrannySrt.RejectedStartSeconds"] = rejected.StartSeconds;
                failure.Data["GrannySrt.RejectedStopSeconds"] = rejected.StopSeconds;
                failure.Data["GrannySrt.RejectedRuntimeAbsolute"] = rejected.MaximumAbsoluteRuntimeError;
                failure.Data["GrannySrt.RejectedRuntimeNormalized"] = rejected.MaximumNormalizedRuntimeError;
                failure.Data["GrannySrt.RejectedStorageAbsolute"] = rejected.MaximumAbsoluteStorageError;
                failure.Data["GrannySrt.RejectedStorageNormalized"] = rejected.MaximumNormalizedStorageError;
                failure.Data["GrannySrt.RejectedApproximationAbsolute"] = rejected.MaximumAbsoluteApproximationError;
                failure.Data["GrannySrt.RejectedApproximationNormalized"] =
                    rejected.MaximumNormalizedApproximationError;
                failure.Data["GrannySrt.RejectedTotalNormalized"] = rejected.MaximumNormalizedComponentError;
            }

            throw;
        }
    }

    /// <summary>
    ///     Whether a rejected interval's width-independent charges already reach the budget, so that cutting it cannot
    ///     help: the runtime bound includes the caller's Float32 time cell, which does not shrink with the interval.
    /// </summary>
    /// <param name="rejected">The rejected interval's evidence.</param>
    /// <returns>True when runtime plus storage, each normalized, is at least the limit.</returns>
    private static bool IsHopeless(SceneGranny1SrtComponentSegment rejected)
    {
        return (Bound.Exact(rejected.MaximumNormalizedRuntimeError) +
                Bound.Exact(rejected.MaximumNormalizedStorageError)).Low >= MaximumNormalizedComponentError;
    }

    /// <summary>Charges all untrimmed source domains and worst-case buffers before output-sized allocation.</summary>
    /// <param name="source">Immutable inputs whose controls remain owned alongside the result.</param>
    private static void Reserve(SceneGranny1SrtCurve source)
    {
        var sourceBytes = ReserveCurve(source.Translation) + ReserveCurve(source.Rotation);
        foreach (var row in source.ScaleRows)
        {
            sourceBytes += ReserveCurve(row);
        }

        // Per derived key: endpoint and four arrays, both growing-list capacities, pending stack,
        // certificate/point scratch, final key/value copies, and both retained/published segment copies.
        var peak = checked(sourceBytes + 1536L * MaximumKeys + 64 * 1024 +
                           SceneGranny1SrtCertificateTrace.MaximumScratchBytes);
        if (peak > MaximumWorkingBytes)
        {
            throw new NotSupportedException("Granny SRT conversion exceeds its 128 MiB working allowance.");
        }
    }

    /// <summary>Includes the entire original domain even when most keys lie outside the requested window.</summary>
    /// <param name="curve">An optional original numeric source.</param>
    /// <returns>Conservative original knots, controls and collection overhead in bytes.</returns>
    private static long ReserveCurve(SceneGrannyCurve? curve)
    {
        if (curve is null)
        {
            return 0;
        }

        if (curve.ControlPointCount > MaximumKeys)
        {
            throw new NotSupportedException("Granny SRT conversion exceeds 65,536 original keys in a source domain.");
        }

        return checked(256L + curve.ControlPointCount * (sizeof(float) * (1L + curve.ComponentCount)));
    }

    /// <summary>Admits a new original boundary or adaptive key before allocating its point certificate.</summary>
    /// <param name="count">The total endpoints already created, including deferred subdivision endpoints.</param>
    /// <param name="maximum">The key allowance of this attempt.</param>
    /// <exception cref="NotSupportedException">The next endpoint exceeds the key allowance.</exception>
    private static void AdmitKey(ref int count, int maximum)
    {
        if (count >= maximum)
        {
            throw new NotSupportedException(string.Create(CultureInfo.InvariantCulture,
                $"Granny SRT conversion exceeds {maximum:N0} derived keys."));
        }

        count++;
    }

    /// <summary>Stores a point's analytic reference and bounds the exact effect of that Float32 endpoint storage.</summary>
    /// <param name="source">The unchanged qualified source.</param>
    /// <param name="seconds">An admitted Float32 key time.</param>
    /// <param name="token">Cancels the point proof before publication.</param>
    /// <returns>An owned endpoint admitted against the unchanged component budget.</returns>
    private static Endpoint Point(SceneGranny1SrtCurve source, float seconds, CancellationToken token)
    {
        var proof = SceneGranny1SrtCertificate.Enclose(source, seconds, seconds, token);
        var result = new Endpoint(seconds);
        var runtime = 0d;
        var normalizedRuntime = 0d;
        var storage = 0d;
        var normalizedStorage = 0d;
        var total = 0d;
        var normalizedTotal = 0d;
        for (var lane = 0; lane < 16; lane++)
        {
            var component = proof.Components[lane];
            var stored = (float)component.Value.Center();
            if (!float.IsFinite(stored))
            {
                throw new NotSupportedException("A Granny SRT endpoint cannot be stored finitely.");
            }

            var scale = Math.Max(1, component.Value.Magnitude());
            var error = (Bound.Exact(stored) - component.Value).Magnitude();
            result.Values[lane] = stored;
            result.Storage[lane] = error;
            result.Runtime[lane] = component.MaximumRuntimeError;
            result.Scale[lane] = scale;
            runtime = Math.Max(runtime, component.MaximumRuntimeError);
            normalizedRuntime = Math.Max(normalizedRuntime, Ratio(component.MaximumRuntimeError, scale));
            storage = Math.Max(storage, error);
            normalizedStorage = Math.Max(normalizedStorage, Ratio(error, scale));
            var laneTotal = Sum(component.MaximumRuntimeError, error, 0);
            total = Math.Max(total, laneTotal);
            normalizedTotal = Math.Max(normalizedTotal, Ratio(laneTotal, scale));
        }

        result.Error = new SceneGranny1SrtComponentSegment(seconds, seconds, runtime, normalizedRuntime, storage,
            normalizedStorage, 0, 0,
            total, normalizedTotal,
            referenceMagnitude: result.Scale.Max());
        if (result.Error.MaximumNormalizedComponentError > MaximumNormalizedComponentError)
        {
            throw new NotSupportedException(string.Create(CultureInfo.InvariantCulture,
                $"A Granny SRT endpoint's runtime and storage certificate exceeds the unchanged component budget. Source seconds={seconds:R}; runtime absolute={runtime:R}, normalized={normalizedRuntime:R}; storage absolute={storage:R}, normalized={normalizedStorage:R}; normalized total={result.Error.MaximumNormalizedComponentError:R}, limit={MaximumNormalizedComponentError:R}."));
        }

        token.ThrowIfCancellationRequested();
        return result;
    }

    /// <summary>Applies the analytic second-derivative chord bound, returning null only when refinement is still required.</summary>
    /// <param name="source">The complete retained source.</param>
    /// <param name="start">The owned left endpoint and point errors.</param>
    /// <param name="stop">The owned right endpoint.</param>
    /// <param name="rejected">The already computed inadmissible totals, if available, for terminal diagnostics only.</param>
    /// <param name="token">Cancels analytic interval certification.</param>
    /// <returns>An admitted smooth interval, or null for an unbounded or overly imprecise enclosure.</returns>
    private static SceneGranny1SrtComponentSegment? Smooth(SceneGranny1SrtCurve source, Endpoint start, Endpoint stop,
        out SceneGranny1SrtComponentSegment? rejected, CancellationToken token)
    {
        rejected = null;
        SceneGranny1SrtCertificateInterval proof;
        try
        {
            proof = SceneGranny1SrtCertificate.Enclose(source, start.Time, stop.Time, token);
        }
        catch (NotSupportedException)
        {
            return null;
        }

        var width = Bound.Exact(stop.Time) - Bound.Exact(start.Time);
        // Enclose has proved unchanged selectors. Since start < stop, this comparison proves exact Float32
        // adjacency without an epsilon. Every continuous caller time then stores to one of these two endpoints.
        var adjacent = MathF.BitIncrement(start.Time) >= stop.Time;
        var runtime = 0d;
        var normalizedRuntime = 0d;
        var storage = 0d;
        var normalizedStorage = 0d;
        var approximation = 0d;
        var normalizedApproximation = 0d;
        var total = 0d;
        var normalizedTotal = 0d;
        var referenceMagnitude = 1d;
        for (var lane = 0; lane < 16; lane++)
        {
            var component = proof.Components[lane];
            var scale = Math.Max(1, component.Value.Magnitude());
            referenceMagnitude = Math.Max(referenceMagnitude, scale);
            var chord = (Bound.Exact(component.SecondDerivative.Magnitude()) * width.Square() / Bound.Exact(8)).High;
            var keyError = Math.Max(start.Storage[lane], stop.Storage[lane]);
            var runtimeError = component.MaximumRuntimeError;
            if (adjacent)
            {
                // Let q(t) be the caller's nearest Float32 endpoint and f the unchanged smooth reference.
                // |runtime(q(t)) - f(t)| <= max(endpoint runtime errors) + sup|f'| * |q(t) - t|,
                // with |q(t) - t| <= width/2, including ties. This covers the complete rounding cells,
                // not only their endpoints, and includes the time-store charge exactly once.
                var endpointRuntime = Math.Max(start.Runtime[lane], stop.Runtime[lane]);
                var cellRuntime = (Bound.Exact(endpointRuntime) +
                                   Bound.Exact(component.FirstDerivative.Magnitude()) * width * Bound.Exact(.5)).High;
                runtimeError = Math.Min(runtimeError, cellRuntime);
            }

            runtime = Math.Max(runtime, runtimeError);
            normalizedRuntime = Math.Max(normalizedRuntime, Ratio(runtimeError, scale));
            storage = Math.Max(storage, keyError);
            normalizedStorage = Math.Max(normalizedStorage, Ratio(keyError, scale));
            approximation = Math.Max(approximation, chord);
            normalizedApproximation = Math.Max(normalizedApproximation, Ratio(chord, scale));
            var laneTotal = Sum(runtimeError, keyError, chord);
            total = Math.Max(total, laneTotal);
            normalizedTotal = Math.Max(normalizedTotal, Ratio(laneTotal, scale));
        }

        var segment = new SceneGranny1SrtComponentSegment(start.Time, stop.Time, runtime, normalizedRuntime,
            storage, normalizedStorage, approximation, normalizedApproximation, total, normalizedTotal,
            referenceMagnitude: referenceMagnitude);
        if (double.IsFinite(segment.MaximumAbsoluteComponentError) &&
            segment.MaximumNormalizedComponentError <= MaximumNormalizedComponentError)
        {
            return segment;
        }

        rejected = segment;
        return null;
    }

    /// <summary>Discloses both time displacement and finite value error where only two Float32 source inputs exist.</summary>
    /// <param name="start">The key retained through the half-open bridge.</param>
    /// <param name="stop">Its adjacent successor, selected exactly at the destination stop.</param>
    /// <returns>A STEP policy with endpoint precision and separate complete bridge value/time bounds.</returns>
    /// <exception cref="NotSupportedException">
    ///     The interval is not adjacent, its bound is nonfinite, or endpoint precision
    ///     fails.
    /// </exception>
    private static SceneGranny1SrtComponentSegment Bridge(Endpoint start, Endpoint stop)
    {
        if (!(MathF.BitIncrement(start.Time) >= stop.Time))
        {
            throw new NotSupportedException("A Granny SRT selector crossing is not an adjacent Float32 bridge.");
        }

        var bridge = 0d;
        var normalizedBridge = 0d;
        for (var lane = 0; lane < 16; lane++)
        {
            var firstError = (Bound.Exact(start.Storage[lane]) + Bound.Exact(start.Runtime[lane])).High;
            var lastError = (Bound.Exact(stop.Storage[lane]) + Bound.Exact(stop.Runtime[lane])).High;
            var delta = (Bound.Exact(start.Values[lane]) - Bound.Exact(stop.Values[lane])).Magnitude();
            var error = Math.Max(firstError, (Bound.Exact(delta) + Bound.Exact(lastError)).High);
            bridge = Math.Max(bridge, error);
            normalizedBridge = Math.Max(normalizedBridge, Ratio(error, Math.Max(start.Scale[lane], stop.Scale[lane])));
        }

        var displacement = (Bound.Exact(stop.Time) - Bound.Exact(start.Time)).High;
        if (!double.IsFinite(bridge) || !double.IsFinite(normalizedBridge) || !double.IsFinite(displacement))
        {
            throw new NotSupportedException("A Granny SRT selector bridge has no finite component and time bounds.");
        }

        var result = new SceneGranny1SrtComponentSegment(start.Time, stop.Time,
            Math.Max(start.Error.MaximumAbsoluteRuntimeError, stop.Error.MaximumAbsoluteRuntimeError),
            Math.Max(start.Error.MaximumNormalizedRuntimeError, stop.Error.MaximumNormalizedRuntimeError),
            Math.Max(start.Error.MaximumAbsoluteStorageError, stop.Error.MaximumAbsoluteStorageError),
            Math.Max(start.Error.MaximumNormalizedStorageError, stop.Error.MaximumNormalizedStorageError), 0, 0,
            Math.Max(start.Error.MaximumAbsoluteComponentError, stop.Error.MaximumAbsoluteComponentError),
            Math.Max(start.Error.MaximumNormalizedComponentError, stop.Error.MaximumNormalizedComponentError),
            bridge, normalizedBridge, displacement,
            Math.Max(start.Error.ReferenceMagnitude, stop.Error.ReferenceMagnitude));
        if (result.MaximumNormalizedComponentError > MaximumNormalizedComponentError)
        {
            throw new NotSupportedException(
                "A Granny SRT bridge's endpoint certificates exceed the unchanged component budget.");
        }

        return result;
    }

    /// <summary>Checks actual inclusive selector identities, not float adjacency or assumed source continuity.</summary>
    /// <param name="source">The immutable three-channel source.</param>
    /// <param name="start">The inclusive Float32 start.</param>
    /// <param name="stop">The inclusive Float32 stop.</param>
    /// <returns>Whether any independent numeric domain changes selected control across these endpoints.</returns>
    private static bool CrossesSelector(SceneGranny1SrtCurve source, float start, float stop)
    {
        return Crosses(source.Translation, start, stop) || Crosses(source.Rotation, start, stop) ||
               (source.ScaleRows.Count != 0 && Crosses(source.ScaleRows[0], start, stop));
    }

    /// <summary>Compares a present source's exact bounded selector without inspecting or modifying controls.</summary>
    /// <param name="curve">An optional independent numeric domain.</param>
    /// <param name="start">The inclusive Float32 start.</param>
    /// <param name="stop">The inclusive Float32 stop.</param>
    /// <returns>Whether this present domain changes its selected control.</returns>
    private static bool Crosses(SceneGrannyCurve? curve, float start, float stop)
    {
        return curve is not null &&
               SceneGranny1SrtCertificateCurve.Select(curve.Times, start) !=
               SceneGranny1SrtCertificateCurve.Select(curve.Times, stop);
    }

    /// <summary>Sums one component's distinct errors before aggregation across components.</summary>
    /// <param name="runtime">The complete source-runtime error for this component.</param>
    /// <param name="storage">Its endpoint storage error.</param>
    /// <param name="approximation">Its chord error.</param>
    /// <returns>A conservative absolute total, retaining outward binary64 rounding.</returns>
    private static double Sum(double runtime, double storage, double approximation)
    {
        return (Bound.Exact(runtime) + Bound.Exact(storage) + Bound.Exact(approximation)).High;
    }

    /// <summary>Divides a nonnegative error by its positive reference scale with outward rounding.</summary>
    /// <param name="error">The nonnegative absolute bound.</param>
    /// <param name="scale">The finite reference envelope, at least one.</param>
    /// <returns>A conservative normalized error.</returns>
    private static double Ratio(double error, double scale)
    {
        return (Bound.Exact(error) / Bound.Exact(scale)).High;
    }
}
