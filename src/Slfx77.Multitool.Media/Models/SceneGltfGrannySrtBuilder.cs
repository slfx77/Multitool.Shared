// SPDX-License-Identifier: 0BSD

using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Writes unchanged Granny SRT sources and their clocks into the native version-two matrix protocol.</summary>
internal static class SceneGltfGrannySrtBuilder
{
    /// <summary>The qualified native arithmetic and default-animation mapping policy, independent of display names.</summary>
    internal const string PolicyName = "GRANNY1_1_2B_PC53_DEFAULT";

    /// <summary>Preserves the original bind frame and independent source channels without generating matrix keys.</summary>
    /// <param name="model">The graph owning binary scalar accessors.</param>
    /// <param name="track">The exact-node typed source track.</param>
    /// <param name="token">Cancels payload creation before publication.</param>
    /// <returns>A discriminated version-two track.</returns>
    internal static JsonObject Track(ModelRoot model, SceneMatrixTrack track, CancellationToken token)
    {
        var source = track.GrannySrt ?? throw new ArgumentException("A Granny SRT track is required.", nameof(track));
        var bind = source.BindFrame;
        var matrix = bind.ScaleShear;
        var encoded = new JsonObject
        {
            ["policy"] = PolicyName,
            ["bind"] = Scalars(model, [
                bind.Translation.X, bind.Translation.Y, bind.Translation.Z,
                bind.Rotation.X, bind.Rotation.Y, bind.Rotation.Z, bind.Rotation.W,
                matrix.M11, matrix.M12, matrix.M13, matrix.M21, matrix.M22, matrix.M23,
                matrix.M31, matrix.M32, matrix.M33
            ], token)
        };
        if (source.Translation is { } translation)
        {
            encoded["translation"] = Curve(model, translation, token);
        }

        if (source.Rotation is { } rotation)
        {
            encoded["rotation"] = Curve(model, rotation, token);
        }

        if (source.ScaleRows.Count != 0)
        {
            var rows = new JsonArray();
            foreach (var row in source.ScaleRows)
            {
                rows.Add(Curve(model, row, token));
            }

            encoded["scaleRows"] = rows;
        }

        var result = new JsonObject { ["node"] = track.NodeIndex, ["kind"] = "GRANNY1_SRT", ["source"] = encoded };
        AddTrackMetadata(model, result, track, token);
        return result;
    }

    /// <summary>Retains complete binary controls, knots and otherwise inactive generic curve metadata.</summary>
    /// <param name="model">The owning graph.</param>
    /// <param name="curve">One immutable source component domain.</param>
    /// <param name="token">Cancels scalar encoding.</param>
    /// <returns>An accessor-based source declaration.</returns>
    private static JsonObject Curve(ModelRoot model, SceneGrannyCurve curve, CancellationToken token)
    {
        return new JsonObject
        {
            ["degree"] = curve.Degree, ["width"] = curve.ComponentCount,
            ["input"] = Scalars(model, curve.Times, token),
            ["output"] = Scalars(model, curve.ControlPoints, token),
            ["duration"] = Scalars(model, [curve.CurveDurationSeconds], token),
            ["knotSelection"] = curve.KnotSelection.ToString()
        };
    }

    /// <summary>Adds optional controller and original-priority declarations without implying arbitration.</summary>
    /// <param name="model">The owning graph.</param>
    /// <param name="encoded">The native track metadata receiving the optional values.</param>
    /// <param name="track">The original keyed or typed-source matrix channel.</param>
    /// <param name="token">Cancels binary and text retention.</param>
    internal static void AddTrackMetadata(ModelRoot model, JsonObject encoded, SceneMatrixTrack track,
        CancellationToken token)
    {
        if (track.Clock is { } clock)
        {
            encoded["clock"] = Clock(model, clock, token);
        }

        if (track.SourcePolicy is not { } policy)
        {
            return;
        }

        var value = Evidence(policy.Provenance, policy.Evidence, token);
        if (policy.Priority is { } priority)
        {
            value["priority"] = priority;
        }

        encoded["sourcePolicy"] = value;
    }

    /// <summary>Preserves the exact four Float32 clock fields with a named cycle policy.</summary>
    /// <param name="model">The owning graph.</param>
    /// <param name="clock">An already validated source clock.</param>
    /// <param name="token">Cancels scalar encoding.</param>
    /// <returns>An immutable-input clock descriptor using binary scalar storage.</returns>
    internal static JsonObject Clock(ModelRoot model, SceneAnimationClock clock, CancellationToken token)
    {
        return new JsonObject
        {
            ["values"] = Scalars(model, [clock.Frequency, clock.PhaseSeconds, clock.StartSeconds, clock.StopSeconds],
                token),
            ["cycle"] = clock.Cycle.ToString()
        };
    }

    /// <summary>Preserves the original clip weight, root identity and evidence without deriving root motion.</summary>
    /// <param name="model">The owning graph.</param>
    /// <param name="policy">The exact source declaration.</param>
    /// <param name="token">Cancels text and binary retention.</param>
    /// <returns>The complete clip policy descriptor.</returns>
    internal static JsonObject ClipPolicy(ModelRoot model, SceneAnimationSourcePolicy policy, CancellationToken token)
    {
        var result = Evidence(policy.Provenance, policy.Evidence, token);
        if (policy.Weight is { } weight)
        {
            result["weight"] = Scalars(model, [weight], token);
        }

        if (policy.AccumulationRoot is not { } root)
        {
            return result;
        }

        var encodedRoot = Evidence(root.Provenance, root.Evidence, token);
        if (root.NodeIndex is { } node)
        {
            encodedRoot["node"] = node;
        }

        if (root.SourceName is { } name)
        {
            ModelGltfAnimationMetadata.RequireUnicodeText(name, token);
            encodedRoot["name"] = name;
        }

        result["root"] = encodedRoot;
        return result;
    }

    /// <summary>Preserves source evidence text while refusing replacement of invalid UTF-16.</summary>
    /// <param name="provenance">The declared evidence category.</param>
    /// <param name="evidence">Exact optional source text, including an explicitly empty string.</param>
    /// <param name="token">Cancels text validation.</param>
    /// <returns>A fresh evidence descriptor.</returns>
    private static JsonObject Evidence(SceneValueProvenance provenance, string? evidence, CancellationToken token)
    {
        ModelGltfAnimationMetadata.RequireUnicodeText(evidence, token);
        var result = new JsonObject { ["provenance"] = provenance.ToString() };
        if (evidence is not null)
        {
            result["evidence"] = evidence;
        }

        return result;
    }

    /// <summary>Encodes exact source scalar bits in one binary accessor rather than JSON numeric controls.</summary>
    /// <param name="model">The owning output graph.</param>
    /// <param name="values">Finite source scalars.</param>
    /// <param name="token">Cancels bounded binary copies.</param>
    /// <returns>The exact accessor index.</returns>
    private static int Scalars(ModelRoot model, IReadOnlyList<float> values, CancellationToken token)
    {
        return SceneGltfMatrixAnimationBuilder.ScalarAccessor(model, values, token).LogicalIndex;
    }
}
