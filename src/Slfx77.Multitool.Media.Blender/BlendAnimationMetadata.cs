// SPDX-License-Identifier: 0BSD

using System.Text;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Retains bounded animation declarations separately from native editable playback curves.</summary>
internal static class BlendAnimationMetadata
{
    private const int MaximumBytes = 4 * 1024 * 1024;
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
        using var stream = new MemoryStream();
        using var writer = new Utf8JsonWriter(stream);
        writer.WriteStartObject();
        Text(writer, "sourceName", clip.Name);
        writer.WriteNumber("nativeFramesPerSecond", BlendAnimationAdmission.FramesPerSecond);
        if (clip.DurationSeconds is { } duration) writer.WriteNumber("authoredDurationSeconds", duration);
        Clock(writer, clip.Clock);
        if (clip.Timing is { } timing)
        {
            writer.WriteStartObject("timing");
            if (timing.FramesPerSecond is { } fps) writer.WriteNumber("framesPerSecond", fps);
            if (timing.RawRate is { } rate) writer.WriteNumber("rawRate", rate);
            Text(writer, "rawRateUnit", timing.RawRateUnit);
            Evidence(writer, timing.Provenance, timing.Evidence);
            writer.WriteEndObject();
        }

        if (clip.SourcePolicy is { } policy)
        {
            writer.WriteStartObject("sourcePolicy");
            if (policy.Weight is { } weight) writer.WriteNumber("weight", weight);
            Evidence(writer, policy.Provenance, policy.Evidence);
            if (policy.AccumulationRoot is { } root)
            {
                writer.WriteStartObject("accumulationRoot");
                if (root.NodeIndex is { } node) writer.WriteNumber("nodeIndex", node);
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
            Text(writer, "text", item.Text);
            writer.WriteEndObject();
            RequireBudget(writer);
        }

        writer.WriteEndArray();
        writer.WriteStartArray("channels");
        foreach (var curve in BlendAnimationCurves.Enumerate(clip))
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
                    writer.WriteNumber("curveDurationSeconds", curveDuration);
            }

            if (curve.StaticValue is { } fallback) Vector(writer, "staticValue", fallback, token);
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
                if (spline.Bias is { } bias) writer.WriteNumber("bias", bias);
                if (spline.Multiplier is { } multiplier) writer.WriteNumber("multiplier", multiplier);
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
                if (squadPolicy == SceneGamebryoSquadPolicy.Xbox360Estimate &&
                    BlendAnimationGamebryoSquadCurves.IsSquad(curve))
                    writer.WriteNumber("gamebryoSquadEstimateDegrees",
                        BlendAnimationGamebryoSquadCurves.Analyze(curve, token).MaximumEstimateDegrees);
                SquadInnerPoints(writer, squad.Values, token);
            }

            if (curve.SourcePolicy is { } source)
            {
                writer.WriteStartObject("sourcePolicy");
                if (source.Priority is { } priority) writer.WriteNumber("priority", priority);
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
        return Encoding.UTF8.GetString(stream.GetBuffer(), 0, checked((int)stream.Length));
    }

    /// <summary>Retains a source clock independently of baked destination keys and playback duration.</summary>
    private static void Clock(Utf8JsonWriter writer, SceneAnimationClock? clock)
    {
        if (clock is null) return;
        writer.WriteStartObject("clock");
        writer.WriteNumber("frequency", clock.Frequency);
        writer.WriteNumber("phaseSeconds", clock.PhaseSeconds);
        writer.WriteNumber("startSeconds", clock.StartSeconds);
        writer.WriteNumber("stopSeconds", clock.StopSeconds);
        Text(writer, "cycle", clock.Cycle.ToString());
        writer.WriteEndObject();
    }

    /// <summary>Writes bounded exact Unicode text, refusing replacement of unmatched UTF-16 surrogates.</summary>
    private static void Text(Utf8JsonWriter writer, string name, string? value)
    {
        if (value is null) return;
        if (value.Length > MaximumBytes / 6 ||
            writer.BytesCommitted + writer.BytesPending + (long)value.Length * 6 + 128 > MaximumBytes)
            throw new NotSupportedException("Blender animation source metadata exceeds the bounded JSON budget.");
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
            for (var component = 0; component < 4; component++) writer.WriteNumberValue(values[offset + component]);
            for (var component = 8; component < 12; component++) writer.WriteNumberValue(values[offset + component]);
            RequireBudget(writer);
        }

        writer.WriteEndArray();
    }

    /// <summary>Rejects over-budget unpublished metadata before it can enter a package or fidelity claim.</summary>
    private static void RequireBudget(Utf8JsonWriter writer)
    {
        if (writer.BytesCommitted + writer.BytesPending > MaximumBytes)
            throw new NotSupportedException("Blender animation source metadata exceeds the bounded JSON budget.");
    }
}
