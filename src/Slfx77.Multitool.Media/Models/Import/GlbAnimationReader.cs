using System.Text.Json;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models.Import;

/// <summary>Copies source animation accessors directly, preserving cubic derivatives and complete morph vectors.</summary>
internal static class GlbAnimationReader
{
    /// <summary>Imports each clip and channel in source order without sampling or merging equal names.</summary>
    internal static IReadOnlyList<SceneAnimation> Read(GlbImportContext context)
    {
        var result = new List<SceneAnimation>();
        foreach (var animation in GlbJson.Array(context.Root, "animations"))
        {
            context.Check();
            var transforms = new List<SceneTransformTrack>();
            var morphs = new List<SceneMorphTrack>();
            var properties = new List<ScenePropertyTrack>();
            var keyEnd = 0f;
            foreach (var channel in GlbJson.Array(animation, "channels"))
            {
                context.Check();
                var target = channel.GetProperty("target");
                var path = target.GetProperty("path").GetString();
                var samplers = animation.GetProperty("samplers");
                var samplerIndex = channel.GetProperty("sampler").GetInt32();
                if ((uint)samplerIndex >= (uint)samplers.GetArrayLength())
                {
                    throw new InvalidDataException("A glTF animation channel references a missing sampler.");
                }

                var sampler = samplers[samplerIndex];
                var interpolation = sampler.TryGetProperty("interpolation", out var kind) ? kind.GetString() : "LINEAR";
                var mode = interpolation switch
                {
                    "STEP" => SceneInterpolation.Step, "LINEAR" => SceneInterpolation.Linear,
                    "CUBICSPLINE" => SceneInterpolation.CubicSpline,
                    _ => throw new NotSupportedException(
                        $"glTF animation interpolation '{interpolation}' is not represented.")
                };
                var input = GlbAnimationAccessors.Get(sampler, "input", context);
                var output = GlbAnimationAccessors.Get(sampler, "output", context);
                var times = GlbAnimationAccessors.Times(input, context);
                if (times.Length > 0)
                {
                    keyEnd = Math.Max(keyEnd, times[^1]);
                }

                if (path == "pointer")
                {
                    GlbPropertyAnimationReader.Read(target, output, times, mode, properties, context);
                    continue;
                }

                if (target.TryGetProperty("extensions", out var targetExtensions) &&
                    targetExtensions.TryGetProperty(GlbPropertyAnimationReader.ExtensionName, out _))
                {
                    throw new InvalidDataException("KHR_animation_pointer requires the pointer target path.");
                }

                var node = target.GetProperty("node").GetInt32();
                if ((uint)node >= (uint)context.Model.LogicalNodes.Count)
                {
                    throw new InvalidDataException("A glTF animation references a missing target node.");
                }

                if (path == "weights")
                {
                    var mesh = context.Model.LogicalNodes[node].Mesh ??
                               throw new InvalidDataException("A morph channel has no target mesh.");
                    morphs.Add(new SceneMorphTrack(node, mesh.Primitives[0].MorphTargetsCount, times,
                        Scalars(output, context), mode));
                }
                else
                {
                    var property = path switch
                    {
                        "translation" => SceneTransformProperty.Translation,
                        "rotation" => SceneTransformProperty.Rotation,
                        "scale" => SceneTransformProperty.Scale,
                        _ => throw new NotSupportedException($"glTF channel target '{path}' is not represented.")
                    };
                    transforms.Add(new SceneTransformTrack(node, property, times,
                        Components(output, path == "rotation" ? 4 : 3, context), mode));
                }
            }

            if (transforms.Count == 0 && morphs.Count == 0 && properties.Count == 0)
            {
                throw new NotSupportedException("An empty glTF animation has no represented playback channels.");
            }

            result.Add(new SceneAnimation(GlbJson.Name(animation, ""), morphs,
                GlbJson.Metadata(animation, result.Count, context), transforms,
                durationSeconds: Duration(animation, keyEnd, context), propertyTracks: properties));
        }

        return result;
    }

    /// <summary>Retains an explicit playback interval or derives the standard glTF interval from supported channel keys.</summary>
    /// <param name="animation">The source clip, including its optional authored-duration metadata.</param>
    /// <param name="keyEnd">Maximum endpoint across its validated, increasing input key arrays; zero for a static key at zero.</param>
    /// <param name="context">The current import's cancellation scope.</param>
    /// <returns>A finite nonnegative interval; explicit zero or intervals shorter than the keys remain authored choices.</returns>
    /// <exception cref="InvalidDataException">Duration metadata is duplicated, nonnumeric, nonfinite or negative.</exception>
    private static float Duration(JsonElement animation, float keyEnd, GlbImportContext context)
    {
        if (!animation.TryGetProperty("extras", out var extras) || extras.ValueKind != JsonValueKind.Object)
        {
            return keyEnd;
        }

        float? authored = null;
        var count = 0;
        foreach (var property in extras.EnumerateObject())
        {
            context.Check(count++);
            if (!property.NameEquals("multitoolDurationSeconds"))
            {
                continue;
            }

            if (authored.HasValue)
            {
                throw new InvalidDataException("GLB animation declares multitoolDurationSeconds more than once.");
            }

            if (property.Value.ValueKind != JsonValueKind.Number || !property.Value.TryGetSingle(out var seconds) ||
                !float.IsFinite(seconds) || seconds < 0)
            {
                throw new InvalidDataException("GLB multitoolDurationSeconds must be a finite nonnegative number.");
            }

            authored = seconds;
        }

        return authored ?? keyEnd;
    }

    /// <summary>Copies scalar keys or full flattened morph output without sparse-eight truncation.</summary>
    private static float[] Scalars(Accessor accessor, GlbImportContext context)
    {
        context.Budget.Add(checked(accessor.Count * 8L));
        var source = accessor.AsScalarArray();
        var result = new float[source.Count];
        for (var index = 0; index < result.Length; index++)
        {
            context.Check(index);
            result[index] = source[index];
        }

        return result;
    }

    /// <summary>Copies all TRS components and cubic tangent vectors without normalizing quaternion derivatives.</summary>
    private static float[] Components(Accessor accessor, int width, GlbImportContext context)
    {
        context.Budget.Add(checked(accessor.Count * width * 8L));
        var result = new float[checked(accessor.Count * width)];
        var vector3 = width == 3 ? accessor.AsVector3Array() : null;
        var vector4 = width == 4 ? accessor.AsVector4Array() : null;
        for (var index = 0; index < accessor.Count; index++)
        {
            context.Check(index);
            if (vector3 is not null)
            {
                var value = vector3[index];
                result[index * width] = value.X;
                result[index * width + 1] = value.Y;
                result[index * width + 2] = value.Z;
            }
            else
            {
                var value = vector4![index];
                result[index * width] = value.X;
                result[index * width + 1] = value.Y;
                result[index * width + 2] = value.Z;
                result[index * width + 3] = value.W;
            }
        }

        return result;
    }
}
