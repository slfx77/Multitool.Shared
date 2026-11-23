// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using static Slfx77.Multitool.Media.Models.Import.GlbNativeAnimationReader;

namespace Slfx77.Multitool.Media.Models.Import;

/// <summary>Restores bounded, unchanged Granny SRT sources from the native version-two binary protocol.</summary>
internal static class GlbGrannySrtReader
{
    /// <summary>Restores independent source domains and derives mapping only from the retained original bind frame.</summary>
    /// <param name="track">The discriminated native track object.</param>
    /// <param name="node">The already validated exact node index.</param>
    /// <param name="context">The source graph, aggregate budget and cancellation scope.</param>
    /// <returns>An owned source track with no synthetic matrix keys.</returns>
    internal static SceneMatrixTrack Read(JsonElement track, int node, GlbImportContext context)
    {
        RequireFields(track, ["node", "kind", "source", "clock", "sourcePolicy"]);
        var source = Required(track, "source", JsonValueKind.Object);
        RequireFields(source, ["policy", "bind", "translation", "rotation", "scaleRows"]);
        if (Required(source, "policy", JsonValueKind.String).GetString() != SceneGltfGrannySrtBuilder.PolicyName)
        {
            throw new NotSupportedException("The native Granny SRT arithmetic policy is not supported.");
        }

        var bind = Scalars(source, "bind", 16, context);
        var frame = new SceneGrannySrt(new Vector3(bind[0], bind[1], bind[2]),
            new Quaternion(bind[3], bind[4], bind[5], bind[6]),
            new Matrix4x4(bind[7], bind[8], bind[9], 0, bind[10], bind[11], bind[12], 0,
                bind[13], bind[14], bind[15], 0, 0, 0, 0, 1));
        var translation = source.TryGetProperty("translation", out var position) ? Curve(position, 3, context) : null;
        var rotation = source.TryGetProperty("rotation", out var orientation) ? Curve(orientation, 4, context) : null;
        SceneGrannyCurve[] rows = [];
        if (source.TryGetProperty("scaleRows", out var scale))
        {
            if (scale.ValueKind != JsonValueKind.Array || scale.GetArrayLength() != 3)
            {
                throw new InvalidDataException("Native Granny scale requires exactly three source rows.");
            }

            context.Budget.Add(128);
            rows = [Curve(scale[0], 3, context), Curve(scale[1], 3, context), Curve(scale[2], 3, context)];
        }

        try
        {
            var curve = new SceneGranny1SrtCurve(frame, translation, rotation, rows, context.CancellationToken);
            return new SceneMatrixTrack(node, curve, Clock(track, context), TrackPolicy(track));
        }
        catch (ArithmeticException error)
        {
            throw new InvalidDataException("Native Granny bind mapping exceeds its finite arithmetic domain.", error);
        }
    }

    /// <summary>Restores one complete raw component curve after admitting both temporary and immutable scalar storage.</summary>
    /// <param name="source">An exact source descriptor.</param>
    /// <param name="width">The semantic component width required by the owning channel.</param>
    /// <param name="context">Admission, accessor ownership and cancellation.</param>
    /// <returns>The original immutable controls, independent of GLB input ownership.</returns>
    private static SceneGrannyCurve Curve(JsonElement source, int width, GlbImportContext context)
    {
        RequireFields(source, ["degree", "width", "input", "output", "duration", "knotSelection"]);
        if (Index(Required(source, "width", JsonValueKind.Number), "width") != width)
        {
            throw new InvalidDataException("Native Granny channel width conflicts with its component domain.");
        }

        var degree = Index(Required(source, "degree", JsonValueKind.Number), "degree");
        if (degree > 2)
        {
            throw new NotSupportedException("The native Granny source degree is not supported.");
        }

        var count = Accessor(source, "input", DimensionType.SCALAR, context).Count;
        if (count == 0 || count > SceneGrannyCurve.MaximumControlPointCount)
        {
            throw new InvalidDataException("Native Granny source controls exceed their bounded count domain.");
        }

        var times = Scalars(source, "input", count, context);
        var controls = Scalars(source, "output", checked(count * width), context);
        var duration = Scalars(source, "duration", 1, context)[0];
        return new SceneGrannyCurve(degree, width, times, controls, duration,
            NamedEnum<SceneGrannyKnotSelection>(source, "knotSelection"));
    }

    /// <summary>Restores an optional source clock, preserving all four scalar bit patterns and its named cycle.</summary>
    /// <param name="owner">A clip or track carrying an optional clock.</param>
    /// <param name="context">The current bounded import.</param>
    /// <returns>The exact clock, or null when absent.</returns>
    internal static SceneAnimationClock? Clock(JsonElement owner, GlbImportContext context)
    {
        if (!owner.TryGetProperty("clock", out var clock))
        {
            return null;
        }

        RequireFields(clock, ["values", "cycle"]);
        var values = Scalars(clock, "values", 4, context);
        return new SceneAnimationClock(values[0], values[1], values[2], values[3],
            NamedEnum<SceneAnimationCycle>(clock, "cycle"));
    }

    /// <summary>Restores original priority and evidence without inventing a layer arbitration rule.</summary>
    /// <param name="owner">The exact matrix track.</param>
    /// <returns>The retained source policy, or null for an absent declaration.</returns>
    internal static SceneAnimationTrackSourcePolicy? TrackPolicy(JsonElement owner)
    {
        if (!owner.TryGetProperty("sourcePolicy", out var policy))
        {
            return null;
        }

        RequireFields(policy, ["priority", "provenance", "evidence"]);
        int? priority = null;
        if (policy.TryGetProperty("priority", out var value))
        {
            if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out var number))
            {
                throw new InvalidDataException("Native animation priority must be an exact Int32.");
            }

            priority = number;
        }

        return new SceneAnimationTrackSourcePolicy(priority, NamedEnum<SceneValueProvenance>(policy, "provenance"),
            Text(policy, "evidence"));
    }

    /// <summary>Restores optional clip weight and exact resolved or unresolved accumulation-root identity.</summary>
    /// <param name="owner">The exact source clip.</param>
    /// <param name="context">The current graph for root-reference validation.</param>
    /// <returns>The source declaration without implicit root-motion execution.</returns>
    internal static SceneAnimationSourcePolicy? ClipPolicy(JsonElement owner, GlbImportContext context)
    {
        if (!owner.TryGetProperty("sourcePolicy", out var policy))
        {
            return null;
        }

        RequireFields(policy, ["weight", "root", "provenance", "evidence"]);
        float? weight = policy.TryGetProperty("weight", out _) ? Scalars(policy, "weight", 1, context)[0] : null;
        SceneAnimationAccumulationRoot? root = null;
        if (policy.TryGetProperty("root", out var encoded))
        {
            RequireFields(encoded, ["node", "name", "provenance", "evidence"]);
            int? node = encoded.TryGetProperty("node", out var value) ? Index(value, "node") : null;
            if (node is { } resolved && resolved >= context.Model.LogicalNodes.Count)
            {
                throw new InvalidDataException("Native accumulation root references a missing node.");
            }

            root = new SceneAnimationAccumulationRoot(node, Text(encoded, "name"),
                NamedEnum<SceneValueProvenance>(encoded, "provenance"), Text(encoded, "evidence"));
        }

        return new SceneAnimationSourcePolicy(weight, root, NamedEnum<SceneValueProvenance>(policy, "provenance"),
            Text(policy, "evidence"));
    }

    /// <summary>Copies exact finite binary scalars only after validating accessor shape and complete expected count.</summary>
    /// <param name="owner">The owning metadata descriptor.</param>
    /// <param name="property">The accessor reference field.</param>
    /// <param name="count">The required full scalar count, never inferred by truncating a payload.</param>
    /// <param name="context">The aggregate budget and cancellation scope.</param>
    /// <returns>An admitted independently owned scalar array.</returns>
    private static float[] Scalars(JsonElement owner, string property, int count, GlbImportContext context)
    {
        var accessor = Accessor(owner, property, DimensionType.SCALAR, context);
        if (accessor.Count != count)
        {
            throw new InvalidDataException("Native Granny scalar accessor has an inconsistent element count.");
        }

        context.Budget.Add(checked(count * 8L + 192));
        var result = new float[count];
        var values = accessor.AsScalarArray();
        for (var index = 0; index < result.Length; index++)
        {
            context.Check(index);
            var value = values[index];
            if (!float.IsFinite(value))
            {
                throw new InvalidDataException("Native Granny scalars must be finite.");
            }

            result[index] = value;
        }

        return result;
    }

    /// <summary>Rejects unknown policies and numeric aliases rather than treating an enum ordinal as a semantic name.</summary>
    /// <typeparam name="T">The explicit source policy enum.</typeparam>
    /// <param name="owner">The metadata object.</param>
    /// <param name="property">The exact named policy field.</param>
    /// <returns>The validated case-sensitive policy.</returns>
    private static T NamedEnum<T>(JsonElement owner, string property) where T : struct, Enum
    {
        var name = Required(owner, property, JsonValueKind.String).GetString();
        if (!Enum.TryParse<T>(name, out var value) || !Enum.IsDefined(value) || value.ToString() != name)
        {
            throw new NotSupportedException($"Native animation policy '{name}' is not supported.");
        }

        return value;
    }

    /// <summary>Distinguishes an absent optional string from empty text and malformed JSON null.</summary>
    /// <param name="owner">The admitted metadata owner.</param>
    /// <param name="property">An optional exact text field.</param>
    /// <returns>The unchanged source string, or null only when the field is absent.</returns>
    private static string? Text(JsonElement owner, string property)
    {
        return owner.TryGetProperty(property, out _)
            ? Required(owner, property, JsonValueKind.String).GetString()
            : null;
    }
}
