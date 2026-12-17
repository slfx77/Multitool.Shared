// SPDX-License-Identifier: 0BSD

using System.Text;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Retains bounded animation declarations separately from native editable playback curves.</summary>
internal static class BlendAnimationMetadata
{
    /// <summary>Maximum encoded UTF-8 bytes for one original clip's metadata object.</summary>
    internal const int MaximumBytes = 4 * 1024 * 1024;

    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    /// <summary>
    ///     Serializes exact source identities, policies, events and curve declarations without inventing runtime
    ///     behavior.
    /// </summary>
    /// <param name="clip">The admitted immutable clip.</param>
    /// <param name="token">Cancels every declaration and parameter traversal.</param>
    /// <returns>One object-shaped JSON payload.</returns>
    /// <exception cref="NotSupportedException">Metadata exceeds its budget or contains text JSON cannot preserve exactly.</exception>
    internal static string Create(SceneAnimation clip, CancellationToken token)
    {
        return Create(clip, true, token);
    }

    /// <summary>Retains original declarations even when no executable window can be admitted, without sampling or analysis.</summary>
    /// <param name="clip">Every original clip, independent of executable output selection.</param>
    /// <param name="token">Cancels declaration traversal and final publication.</param>
    /// <returns>Bounded source-only JSON without inferred playback or destination approximation measurements.</returns>
    internal static string CreateSource(SceneAnimation clip, CancellationToken token)
    {
        return Create(clip, false, token);
    }

    /// <summary>
    ///     Shares exact source encoding while executable metadata may include its existing qualified approximation
    ///     result.
    /// </summary>
    private static string Create(SceneAnimation clip, bool executable, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(clip);
        token.ThrowIfCancellationRequested();
        using var stream = new MemoryStream();
        using var writer = new Utf8JsonWriter(stream);
        writer.WriteStartObject();
        Text(writer, "sourceName", clip.Name);
        writer.WriteNumber("nativeFramesPerSecond", BlendAnimationAdmission.FramesPerSecond);
        if (clip.DurationSeconds is { } duration)
        {
            writer.WriteNumber("authoredDurationSeconds", duration);
            writer.WriteNumber("authoredDurationBits", BitConverter.SingleToInt32Bits(duration));
        }

        Clock(writer, clip.Clock);
        if (clip.Timing is { } timing)
        {
            writer.WriteStartObject("timing");
            if (timing.FramesPerSecond is { } fps)
            {
                writer.WriteNumber("framesPerSecond", fps);
            }

            if (timing.RawRate is { } rate)
            {
                writer.WriteNumber("rawRate", rate);
            }

            Text(writer, "rawRateUnit", timing.RawRateUnit);
            Evidence(writer, timing.Provenance, timing.Evidence);
            writer.WriteEndObject();
        }

        if (clip.SourcePolicy is { } policy)
        {
            writer.WriteStartObject("sourcePolicy");
            if (policy.Weight is { } weight)
            {
                writer.WriteNumber("weight", weight);
                writer.WriteNumber("weightBits", BitConverter.SingleToInt32Bits(weight));
            }

            Evidence(writer, policy.Provenance, policy.Evidence);
            if (policy.AccumulationRoot is { } root)
            {
                writer.WriteStartObject("accumulationRoot");
                if (root.NodeIndex is { } node)
                {
                    writer.WriteNumber("nodeIndex", node);
                }

                Text(writer, "sourceName", root.SourceName);
                Evidence(writer, root.Provenance, root.Evidence);
                writer.WriteEndObject();
            }

            writer.WriteEndObject();
        }

        writer.WriteStartArray("events");
        foreach (var item in clip.Events)
        {
            token.ThrowIfCancellationRequested();
            writer.WriteStartObject();
            writer.WriteNumber("timeSeconds", item.TimeSeconds);
            writer.WriteNumber("timeBits", BitConverter.SingleToInt32Bits(item.TimeSeconds));
            Text(writer, "text", item.Text);
            writer.WriteEndObject();
            RequireBudget(writer);
        }

        writer.WriteEndArray();
        writer.WriteStartArray("channels");
        foreach (var curve in executable
                     ? BlendAnimationCurves.Enumerate(clip)
                     : BlendAnimationCurves.EnumerateMetadata(clip))
        {
            token.ThrowIfCancellationRequested();
            writer.WriteStartObject();
            Text(writer, "sourceDomain", curve.SourceDomain);
            writer.WriteNumber("sourceTrack", curve.SourceTrack);
            writer.WriteNumber("node", curve.Node);
            Text(writer, "property", curve.Property);
            if (curve.Target is { } target)
            {
                writer.WriteStartObject("target");
                Text(writer, "kind", target.Kind.ToString());
                writer.WriteNumber("index", target.Index);
                writer.WriteNumber("layerIndex", target.LayerIndex);
                writer.WriteEndObject();
            }

            writer.WriteNumber("componentOffset", curve.ComponentOffset);
            writer.WriteNumber("width", curve.Width);
            Text(writer, "state", curve.State.ToString());
            Text(writer, "interpolation",
                curve.MatrixTrack?.Interpolation.ToString() ?? curve.Interpolation.ToString());
            Clock(writer, curve.TrackClock);
            if (curve.MatrixTrack is { } matrix)
            {
                Vector(writer, "sourceTimes", matrix.Times, token);
                if (matrix.CurveDurationSeconds is { } curveDuration)
                {
                    writer.WriteNumber("curveDurationSeconds", curveDuration);
                    writer.WriteNumber("curveDurationBits", BitConverter.SingleToInt32Bits(curveDuration));
                }

                if (matrix.GrannySrt is { } srt)
                {
                    GrannySrt(writer, srt, token);
                }

                if (matrix.Granny2Srt is { } native)
                {
                    Granny2Srt(writer, native, token);
                }
            }

            if (curve.StaticValue is { } fallback)
            {
                Vector(writer, "staticValue", fallback, token);
            }

            if (curve.TransformTrack?.GrannyCurve is { } granny)
            {
                writer.WriteStartObject("grannyCurve");
                writer.WriteNumber("degree", granny.Degree);
                writer.WriteNumber("componentCount", granny.ComponentCount);
                writer.WriteNumber("curveDurationSeconds", granny.CurveDurationSeconds);
                Text(writer, "knotSelection", granny.KnotSelection.ToString());
                Vector(writer, "times", granny.Times, token);
                Vector(writer, "controlPoints", granny.ControlPoints, token);
                writer.WriteEndObject();
            }

            if (curve.Spline is { } spline)
            {
                writer.WriteStartObject("spline");
                writer.WriteNumber("degree", spline.Degree);
                writer.WriteNumber("componentCount", spline.ComponentCount);
                writer.WriteNumber("controlPointCount", spline.ControlPointCount);
                writer.WriteNumber("startSeconds", spline.StartSeconds);
                writer.WriteNumber("stopSeconds", spline.StopSeconds);
                writer.WriteBoolean("isQuantized", spline.IsQuantized);
                if (spline.Bias is { } bias)
                {
                    writer.WriteNumber("bias", bias);
                }

                if (spline.Multiplier is { } multiplier)
                {
                    writer.WriteNumber("multiplier", multiplier);
                }

                writer.WriteEndObject();
            }

            if (curve.TbcParameters is { } parameters)
            {
                writer.WriteStartArray("tbcParameters");
                foreach (var parameter in parameters)
                {
                    token.ThrowIfCancellationRequested();
                    writer.WriteStartObject();
                    writer.WriteNumber("tension", parameter.Tension);
                    writer.WriteNumber("continuity", parameter.Continuity);
                    writer.WriteNumber("bias", parameter.Bias);
                    writer.WriteEndObject();
                    RequireBudget(writer);
                }

                writer.WriteEndArray();
            }

            if (curve.TbcEndpoints is { } ends)
            {
                writer.WriteStartObject("tbcEndpoints");
                Vector(writer, "startOutgoing", ends.StartOutgoing, token);
                Vector(writer, "endIncoming", ends.EndIncoming, token);
                writer.WriteEndObject();
            }

            if (curve.TransformTrack is { GamebryoSquadPolicy: { } squadPolicy } squad)
            {
                Text(writer, "gamebryoSquadPolicy", squadPolicy.ToString());
                // The Xbox 360 policy's keys are the unit-normalization center; the largest certified reach of the hardware
                // estimate from it is the one number the native curve cannot show.
                if (executable && squadPolicy == SceneGamebryoSquadPolicy.Xbox360Estimate &&
                    BlendAnimationGamebryoSquadCurves.IsSquad(curve))
                {
                    writer.WriteNumber("gamebryoSquadEstimateDegrees",
                        BlendAnimationGamebryoSquadCurves.Analyze(curve, token).MaximumEstimateDegrees);
                }

                SquadInnerPoints(writer, squad.Values, token);
            }

            if (curve.SourcePolicy is { } source)
            {
                writer.WriteStartObject("sourcePolicy");
                if (source.Priority is { } priority)
                {
                    writer.WriteNumber("priority", priority);
                }

                Evidence(writer, source.Provenance, source.Evidence);
                writer.WriteEndObject();
            }

            writer.WriteEndObject();
            RequireBudget(writer);
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
        RequireBudget(writer);
        writer.Flush();
        token.ThrowIfCancellationRequested();
        return Encoding.UTF8.GetString(stream.GetBuffer(), 0, checked((int)stream.Length));
    }

    /// <summary>Retains original Granny 2 controls and native pose policy without sampling or changing quaternion amplitude.</summary>
    /// <param name="writer">The bounded containing metadata writer.</param>
    /// <param name="source">The unchanged raw source, including prepared contribution signs and both arithmetic precisions.</param>
    /// <param name="token">Cancels every original scalar write.</param>
    private static void Granny2Srt(Utf8JsonWriter writer, SceneGranny2SrtCurve source, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        writer.WriteStartObject("granny2Srt");
        writer.WriteNumber("version", 1);
        writer.WriteString("policy", "GRANNY2_2_4_0_10_NONCYCLING_UNIT_WEIGHT");
        writer.WriteString("execution", "sourceMetadataOnly");
        writer.WriteString("matrixConvention", "RowVector");
        writer.WriteString("scalarEncoding", "Float32Int32Bits");
        writer.WriteNumber("components", (int)source.Components);
        writer.WriteString("bindingPrecision", source.BindingPrecision.ToString());
        writer.WriteString("samplingPrecision", source.SamplingPrecision.ToString());
        writer.WriteString("quaternionMode", source.QuaternionMode.ToString());
        writer.WriteString("quaternionNormalization", "NativeNearUnitPolynomialOrReciprocalSquareRoot");
        var bind = source.BindFrame;
        var p = bind.Translation;
        var q = bind.Rotation;
        var s = bind.ScaleShear;
        Bits(writer, "bindFrameBits", [
            p.X, p.Y, p.Z, q.X, q.Y, q.Z, q.W,
            s.M11, s.M12, s.M13, s.M21, s.M22, s.M23, s.M31, s.M32, s.M33
        ], token);
        writer.WritePropertyName("translation");
        GrannyNumeric(writer, source.Translation, token);
        writer.WritePropertyName("rotation");
        GrannyNumeric(writer, source.Rotation, token);
        writer.WriteStartArray("scaleRows");
        foreach (var row in source.ScaleRows)
        {
            GrannyNumeric(writer, row, token);
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
        RequireBudget(writer);
    }

    /// <summary>Retains exact raw SRT bits separately from derived matrix keys in the existing opaque action metadata.</summary>
    /// <param name="writer">The bounded containing metadata writer.</param>
    /// <param name="source">The immutable qualified source, whose mapping is derived from its unchanged target bind.</param>
    /// <param name="token">Cancels every raw scalar traversal.</param>
    private static void GrannySrt(Utf8JsonWriter writer, SceneGranny1SrtCurve source, CancellationToken token)
    {
        writer.WriteStartObject("grannySrt");
        writer.WriteNumber("version", 1);
        writer.WriteString("policy", "GRANNY1_1_2B_PC53_DEFAULT");
        writer.WriteString("matrixConvention", "RowVector");
        writer.WriteString("scalarEncoding", "Float32Int32Bits");
        var bind = source.BindFrame;
        var p = bind.Translation;
        var q = bind.Rotation;
        var s = bind.ScaleShear;
        Bits(writer, "bindFrameBits", [
            p.X, p.Y, p.Z, q.X, q.Y, q.Z, q.W,
            s.M11, s.M12, s.M13, s.M21, s.M22, s.M23, s.M31, s.M32, s.M33
        ], token);
        writer.WritePropertyName("translation");
        GrannyNumeric(writer, source.Translation, token);
        writer.WritePropertyName("rotation");
        GrannyNumeric(writer, source.Rotation, token);
        writer.WriteStartArray("scaleRows");
        foreach (var row in source.ScaleRows)
        {
            GrannyNumeric(writer, row, token);
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
        RequireBudget(writer);
    }

    /// <summary>Writes one unchanged optional numeric domain, including otherwise inactive duration and selection metadata.</summary>
    /// <param name="writer">The bounded parent writer with its property or array element already selected.</param>
    /// <param name="source">The optional original numeric domain; null preserves missing-channel identity semantics.</param>
    /// <param name="token">Cancels scalar encoding.</param>
    private static void GrannyNumeric(Utf8JsonWriter writer, SceneGrannyCurve? source, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (source is null)
        {
            writer.WriteNullValue();
            return;
        }

        writer.WriteStartObject();
        writer.WriteNumber("degree", source.Degree);
        writer.WriteNumber("componentCount", source.ComponentCount);
        writer.WriteNumber("curveDurationBits", BitConverter.SingleToInt32Bits(source.CurveDurationSeconds));
        writer.WriteString("knotSelection", source.KnotSelection.ToString());
        Bits(writer, "timeBits", source.Times, token);
        Bits(writer, "controlBits", source.ControlPoints, token);
        writer.WriteEndObject();
    }

    /// <summary>Preserves original finite Float32 encodings, including signed zero, without JSON number normalization.</summary>
    /// <param name="writer">The bounded metadata writer.</param>
    /// <param name="name">The invariant array field.</param>
    /// <param name="values">The original finite scalar encodings.</param>
    /// <param name="token">Cancels each write.</param>
    private static void Bits(Utf8JsonWriter writer, string name, IReadOnlyList<float> values, CancellationToken token)
    {
        writer.WriteStartArray(name);
        foreach (var value in values)
        {
            token.ThrowIfCancellationRequested();
            writer.WriteNumberValue(BitConverter.SingleToInt32Bits(value));
            RequireBudget(writer);
        }

        writer.WriteEndArray();
    }

    /// <summary>Retains a source clock independently of baked destination keys and playback duration.</summary>
    private static void Clock(Utf8JsonWriter writer, SceneAnimationClock? clock)
    {
        if (clock is null)
        {
            return;
        }

        writer.WriteStartObject("clock");
        writer.WriteNumber("frequency", clock.Frequency);
        writer.WriteNumber("frequencyBits", BitConverter.SingleToInt32Bits(clock.Frequency));
        writer.WriteNumber("phaseSeconds", clock.PhaseSeconds);
        writer.WriteNumber("phaseSecondsBits", BitConverter.SingleToInt32Bits(clock.PhaseSeconds));
        writer.WriteNumber("startSeconds", clock.StartSeconds);
        writer.WriteNumber("startSecondsBits", BitConverter.SingleToInt32Bits(clock.StartSeconds));
        writer.WriteNumber("stopSeconds", clock.StopSeconds);
        writer.WriteNumber("stopSecondsBits", BitConverter.SingleToInt32Bits(clock.StopSeconds));
        Text(writer, "cycle", clock.Cycle.ToString());
        writer.WriteEndObject();
    }

    /// <summary>Writes bounded exact Unicode text, refusing replacement of unmatched UTF-16 surrogates.</summary>
    private static void Text(Utf8JsonWriter writer, string name, string? value)
    {
        if (value is null)
        {
            return;
        }

        if (value.Length > MaximumBytes / 6 ||
            writer.BytesCommitted + writer.BytesPending + (long)value.Length * 6 + 128 > MaximumBytes)
        {
            throw new NotSupportedException("Blender animation source metadata exceeds the bounded JSON budget.");
        }

        try
        {
            _ = StrictUtf8.GetByteCount(value);
        }
        catch (EncoderFallbackException error)
        {
            throw new NotSupportedException(
                "Blender animation metadata contains invalid Unicode that JSON cannot preserve exactly.", error);
        }

        writer.WriteString(name, value);
    }

    /// <summary>Retains evidence labels without treating source priority or provenance as runtime policy.</summary>
    private static void Evidence(Utf8JsonWriter writer, SceneValueProvenance provenance, string? evidence)
    {
        Text(writer, "provenance", provenance.ToString());
        Text(writer, "evidence", evidence);
    }

    /// <summary>Writes original numeric vectors while checking cancellation and the shared metadata extent.</summary>
    private static void Vector(Utf8JsonWriter writer, string name, IReadOnlyList<float> values, CancellationToken token)
    {
        writer.WriteStartArray(name);
        foreach (var value in values)
        {
            token.ThrowIfCancellationRequested();
            writer.WriteNumberValue(value);
            RequireBudget(writer);
        }

        writer.WriteEndArray();
    }

    /// <summary>
    ///     Retains a Squad track's original inner points, which the native keys replace, as incoming then outgoing XYZW
    ///     per key.
    /// </summary>
    /// <param name="writer">The metadata writer.</param>
    /// <param name="values">The original incoming/key/outgoing quaternion triples, twelve components per key.</param>
    /// <param name="token">Cancels the key traversal.</param>
    /// <remarks>
    ///     The keys themselves are not repeated: the native curve carries the certificate's keys, and the source document
    ///     and exact dump retain the authored ones. The inner points and the policy are what the native curve cannot show.
    /// </remarks>
    private static void SquadInnerPoints(Utf8JsonWriter writer, IReadOnlyList<float> values, CancellationToken token)
    {
        writer.WriteStartArray("gamebryoSquadInnerPoints");
        for (var offset = 0; offset + 12 <= values.Count; offset += 12)
        {
            token.ThrowIfCancellationRequested();
            for (var component = 0; component < 4; component++)
            {
                writer.WriteNumberValue(values[offset + component]);
            }

            for (var component = 8; component < 12; component++)
            {
                writer.WriteNumberValue(values[offset + component]);
            }

            RequireBudget(writer);
        }

        writer.WriteEndArray();
    }

    /// <summary>Rejects over-budget unpublished metadata before it can enter a package or fidelity claim.</summary>
    private static void RequireBudget(Utf8JsonWriter writer)
    {
        if (writer.BytesCommitted + writer.BytesPending > MaximumBytes)
        {
            throw new NotSupportedException("Blender animation source metadata exceeds the bounded JSON budget.");
        }
    }
}
