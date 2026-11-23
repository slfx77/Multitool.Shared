// SPDX-License-Identifier: 0BSD

using System.Text.Json;
using SharpGLTF.Schema2;

namespace Slfx77.Multitool.Media.Models.Import;

/// <summary>Reads animation accessor domains without accepting incompatible widths or invalid timelines.</summary>
internal static class GlbAnimationAccessors
{
    /// <summary>Resolves an exact sampler accessor index before any payload allocation.</summary>
    /// <param name="sampler">The source animation sampler.</param>
    /// <param name="name">Input or output member.</param>
    /// <param name="context">The retained parsed graph.</param>
    /// <returns>The referenced accessor.</returns>
    /// <exception cref="InvalidDataException">The accessor index is missing, malformed or outside the source domain.</exception>
    internal static Accessor Get(JsonElement sampler, string name, GlbImportContext context)
    {
        if (!sampler.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.Number ||
            !value.TryGetInt32(out var index) || (uint)index >= (uint)context.Model.LogicalAccessors.Count)
        {
            throw new InvalidDataException($"The glTF animation {name} accessor is invalid.");
        }

        return context.Model.LogicalAccessors[index];
    }

    /// <summary>Copies strictly increasing, nonnegative FLOAT SCALAR seconds and charges construction storage.</summary>
    /// <param name="accessor">The exact sampler input.</param>
    /// <param name="context">Budget and cancellation owner.</param>
    /// <returns>Owned validated source key times.</returns>
    /// <exception cref="InvalidDataException">Shape, encoding or timeline violates the glTF animation contract.</exception>
    internal static float[] Times(Accessor accessor, GlbImportContext context)
    {
        if (accessor.Dimensions != DimensionType.SCALAR || accessor.Encoding != EncodingType.FLOAT ||
            accessor.Normalized || accessor.Count == 0)
        {
            throw new InvalidDataException(
                "glTF animation inputs require nonempty, non-normalized FLOAT SCALAR accessors.");
        }

        context.Budget.Add(checked(accessor.Count * 8L));
        var source = accessor.AsScalarArray();
        var result = new float[source.Count];
        for (var index = 0; index < result.Length; index++)
        {
            context.Check(index);
            var value = source[index];
            if (!float.IsFinite(value) || value < 0 || (index > 0 && value <= result[index - 1]))
            {
                throw new InvalidDataException(
                    "glTF animation input times must be finite, nonnegative and strictly increasing.");
            }

            result[index] = value;
        }

        return result;
    }

    /// <summary>Copies numeric property vectors using the accessor's declared integer conversion or normalization.</summary>
    /// <param name="accessor">The exact property output.</param>
    /// <param name="width">One through four required components.</param>
    /// <param name="count">Required element count, including cubic tangent triples.</param>
    /// <param name="context">Budget and cancellation owner.</param>
    /// <returns>Owned key-major component values.</returns>
    /// <exception cref="InvalidDataException">The output width, count, encoding or numeric values are invalid.</exception>
    internal static float[] Components(Accessor accessor, int width, int count, GlbImportContext context)
    {
        var dimensions = width switch
        {
            1 => DimensionType.SCALAR, 2 => DimensionType.VEC2,
            3 => DimensionType.VEC3, 4 => DimensionType.VEC4, _ => throw new ArgumentOutOfRangeException(nameof(width))
        };
        if (accessor.Dimensions != dimensions || accessor.Count != count ||
            accessor.Encoding is not (EncodingType.FLOAT or EncodingType.BYTE or EncodingType.UNSIGNED_BYTE or
                EncodingType.SHORT or EncodingType.UNSIGNED_SHORT or EncodingType.UNSIGNED_INT) ||
            (accessor.Normalized && accessor.Encoding is EncodingType.FLOAT or EncodingType.UNSIGNED_INT))
        {
            throw new InvalidDataException(
                "The glTF property output accessor has an incompatible shape, count or component encoding.");
        }

        context.Budget.Add(checked(count * (long)width * 8));
        var result = new float[checked(count * width)];
        var scalar = width == 1 ? accessor.AsScalarArray() : null;
        var vector2 = width == 2 ? accessor.AsVector2Array() : null;
        var vector3 = width == 3 ? accessor.AsVector3Array() : null;
        var vector4 = width == 4 ? accessor.AsVector4Array() : null;
        for (var index = 0; index < count; index++)
        {
            context.Check(index);
            var offset = index * width;
            if (scalar is not null)
            {
                result[offset] = scalar[index];
            }
            else if (vector2 is not null)
            {
                var value = vector2[index];
                result[offset] = value.X;
                result[offset + 1] = value.Y;
            }
            else if (vector3 is not null)
            {
                var value = vector3[index];
                result[offset] = value.X;
                result[offset + 1] = value.Y;
                result[offset + 2] = value.Z;
            }
            else
            {
                var value = vector4![index];
                result[offset] = value.X;
                result[offset + 1] = value.Y;
                result[offset + 2] = value.Z;
                result[offset + 3] = value.W;
            }

            for (var component = 0; component < width; component++)
            {
                if (!float.IsFinite(result[offset + component]))
                {
                    throw new InvalidDataException("glTF property animation values and tangents must be finite.");
                }
            }
        }

        return result;
    }
}
