// SPDX-License-Identifier: 0BSD

using System.Collections.ObjectModel;
using System.Globalization;
using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Checks layer-stack and generated texture-layer declarations, intrinsically and against their document.</summary>
/// <remarks>
///     Constructors check what a declaration holds by itself. Scene validation checks what needs the document:
///     layer references inside the stack, image and sampler indices, texture-coordinate sets and attribute streams
///     on every primitive using the material, and animation tracks aimed at generated layers.
/// </remarks>
internal static class SceneMaterialLayerStackValidation
{
    /// <summary>The number of vector components a coordinate generator reads from its attribute.</summary>
    private const int GeneratorVectorComponents = 3;

    /// <summary>Copies a bounded sequence once, rejecting null entries and an oversized source.</summary>
    /// <typeparam name="T">The immutable element type.</typeparam>
    /// <param name="values">The optional source sequence; null supplies an empty list.</param>
    /// <param name="maximum">The inclusive entry limit, checked while enumerating.</param>
    /// <param name="parameterName">The caller's parameter named by a failure.</param>
    /// <returns>An owned read-only snapshot in source order.</returns>
    /// <exception cref="ArgumentException">An entry is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The sequence supplies more than the limit.</exception>
    internal static ReadOnlyCollection<T> Copy<T>(IEnumerable<T>? values, int maximum, string parameterName)
        where T : class
    {
        var copy = new List<T>();
        if (values is null)
        {
            return copy.AsReadOnly();
        }

        foreach (var value in values)
        {
            if (copy.Count == maximum)
            {
                throw new ArgumentOutOfRangeException(parameterName,
                    string.Create(CultureInfo.InvariantCulture, $"At most {maximum} entries are retained."));
            }

            if (value is null)
            {
                throw new ArgumentException("Layer stack collections cannot contain null entries.", parameterName);
            }

            copy.Add(value);
        }

        return copy.AsReadOnly();
    }

    /// <summary>Copies reader-declared untyped features, requiring an identifiable feature and a description.</summary>
    /// <param name="features">The optional source sequence.</param>
    /// <param name="parameterName">The caller's parameter named by a failure.</param>
    /// <returns>An owned read-only snapshot in source order.</returns>
    /// <exception cref="ArgumentException">An entry is null or has a blank feature or a null description.</exception>
    /// <exception cref="ArgumentOutOfRangeException">There are too many entries or a text value exceeds its limit.</exception>
    internal static ReadOnlyCollection<SceneMaterialSummaryIssue> CopyFeatures(
        IEnumerable<SceneMaterialSummaryIssue>? features, string parameterName)
    {
        var copy = Copy(features, SceneMaterialLayerStack.MaximumUntypedFeatures, parameterName);
        foreach (var feature in copy)
        {
            if (string.IsNullOrWhiteSpace(feature.Feature) || feature.Description is null)
            {
                throw new ArgumentException("Untyped features require a feature identifier and a description.",
                    parameterName);
            }

            if (feature.Feature.Length > SceneMaterialRule.MaximumIdCharacters ||
                feature.Description.Length > SceneMaterialRule.MaximumEvidenceCharacters)
            {
                throw new ArgumentOutOfRangeException(parameterName,
                    "An untyped feature's identifier or description exceeds its character limit.");
            }
        }

        return copy;
    }

    /// <summary>Rejects an intrinsically invalid binding without consulting a document.</summary>
    /// <param name="binding">The image, sampler, coordinate selection and transform to retain.</param>
    /// <param name="parameterName">The caller's parameter named by a failure.</param>
    /// <exception cref="ArgumentOutOfRangeException">An index is negative or a transform parameter is nonfinite.</exception>
    internal static void RequireBinding(SceneTextureBinding binding, string parameterName)
    {
        if (binding.ImageIndex < 0 || binding.SamplerIndex < 0 || binding.TextureCoordinateSet < 0)
        {
            throw new ArgumentOutOfRangeException(parameterName, "Texture binding indices must be nonnegative.");
        }

        if (binding.Transform is not { } transform)
        {
            return;
        }

        if (!float.IsFinite(transform.Offset.X) || !float.IsFinite(transform.Offset.Y) ||
            !float.IsFinite(transform.Scale.X) || !float.IsFinite(transform.Scale.Y) ||
            !float.IsFinite(transform.Rotation) || transform.TextureCoordinateOverride is < 0)
        {
            throw new ArgumentOutOfRangeException(parameterName,
                "Texture transforms require finite parameters and a nonnegative coordinate override.");
        }
    }

    /// <summary>Rejects a nonfinite scalar.</summary>
    /// <param name="value">The declared value.</param>
    /// <param name="parameterName">The caller's parameter named by a failure.</param>
    /// <exception cref="ArgumentOutOfRangeException">The value is nonfinite.</exception>
    internal static void RequireFinite(float value, string parameterName)
    {
        if (!float.IsFinite(value))
        {
            throw new ArgumentOutOfRangeException(parameterName, "Layer stack values must be finite.");
        }
    }

    /// <summary>Rejects a vector with a nonfinite component.</summary>
    /// <param name="value">The declared vector.</param>
    /// <param name="parameterName">The caller's parameter named by a failure.</param>
    /// <exception cref="ArgumentOutOfRangeException">A component is nonfinite.</exception>
    internal static void RequireFinite(Vector2 value, string parameterName)
    {
        if (!float.IsFinite(value.X) || !float.IsFinite(value.Y))
        {
            throw new ArgumentOutOfRangeException(parameterName, "Layer stack vectors must be finite.");
        }
    }

    /// <summary>Rejects a vector with a nonfinite component.</summary>
    /// <param name="value">The declared vector.</param>
    /// <param name="parameterName">The caller's parameter named by a failure.</param>
    /// <exception cref="ArgumentOutOfRangeException">A component is nonfinite.</exception>
    internal static void RequireFinite(Vector3 value, string parameterName)
    {
        if (!float.IsFinite(value.X) || !float.IsFinite(value.Y) || !float.IsFinite(value.Z))
        {
            throw new ArgumentOutOfRangeException(parameterName, "Layer stack vectors must be finite.");
        }
    }

    /// <summary>Requires a finite window with a positive width.</summary>
    /// <param name="remap">The declared window.</param>
    /// <param name="parameterName">The caller's parameter named by a failure.</param>
    /// <exception cref="ArgumentOutOfRangeException">A value is nonfinite or the width is not positive.</exception>
    internal static void RequireRemap(SceneMaterialLayerMaskRemap remap, string parameterName)
    {
        if (!float.IsFinite(remap.Low) || !float.IsFinite(remap.Width) || remap.Width <= 0)
        {
            throw new ArgumentOutOfRangeException(parameterName,
                "A mask window requires a finite low bound and a finite positive width.");
        }
    }

    /// <summary>Requires a selection that reads exactly one component.</summary>
    /// <param name="selection">The optional selection.</param>
    /// <param name="parameterName">The caller's parameter named by a failure.</param>
    /// <exception cref="ArgumentException">The selection reads more than one component.</exception>
    internal static void RequireSingleComponent(SceneVertexAttributeSelection? selection, string parameterName)
    {
        if (selection is { ComponentCount: not 1 })
        {
            throw new ArgumentException("A mask or coverage vertex term selects exactly one component.",
                parameterName);
        }
    }

    /// <summary>Checks a source material's stack references and generated-layer declarations against its document.</summary>
    /// <param name="document">The document owning the images and samplers.</param>
    /// <param name="materialIndex">The material's index, named by failures.</param>
    /// <param name="source">The material's exact source declaration.</param>
    /// <param name="cancellationToken">Cancels between declarations.</param>
    /// <exception cref="InvalidDataException">A reference or pairing is invalid.</exception>
    internal static void ValidateMaterial(ModelDocument document, int materialIndex, SceneMaterialSource source,
        CancellationToken cancellationToken)
    {
        if (source.LayerStack is { } stack)
        {
            if (source.Layers.Count != 0)
            {
                SceneValidation.Fail($"Material {materialIndex} declares both a texture program and a layer stack.");
            }

            var count = stack.Layers.Count;
            for (var blend = 0; blend < stack.Blends.Count; blend++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var layer = stack.Blends[blend].LayerIndex;
                if (layer >= count)
                {
                    SceneValidation.Fail(
                        $"Material {materialIndex} layer stack blend {blend} names layer {layer} outside its {count} layers.");
                }
            }

            if (stack.Opacity is { } opacity && opacity.SourceLayer >= count)
            {
                SceneValidation.Fail(
                    $"Material {materialIndex} layer stack opacity names layer {opacity.SourceLayer} outside its {count} layers.");
            }

            foreach (var binding in Bindings(stack))
            {
                cancellationToken.ThrowIfCancellationRequested();
                SceneValidation.RequireBinding(document, binding, "material layer stack");
            }
        }

        for (var layer = 0; layer < source.Layers.Count; layer++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (source.Layers[layer].CoordinateGenerator is { } generator &&
                generator.StaticAverageSample is null != generator.StaticAverageRule is null)
            {
                SceneValidation.Fail(
                    $"Material {materialIndex} layer {layer} must declare its static average sample and its rule together.");
            }
        }
    }

    /// <summary>Checks every coordinate set and attribute stream a material's stack and generated layers read.</summary>
    /// <param name="primitive">One primitive using the material.</param>
    /// <param name="materialIndex">The material's index, named by failures.</param>
    /// <param name="material">The material.</param>
    /// <param name="cancellationToken">Cancels between declarations.</param>
    /// <exception cref="InvalidDataException">A coordinate set or attribute stream is missing or ambiguous.</exception>
    internal static void ValidatePrimitive(ScenePrimitive primitive, int materialIndex, SceneMaterial material,
        CancellationToken cancellationToken)
    {
        if (material.Source?.LayerStack is { } stack)
        {
            foreach (var binding in Bindings(stack))
            {
                cancellationToken.ThrowIfCancellationRequested();
                SceneValidation.RequireTextureCoordinates(primitive, binding);
            }

            foreach (var selection in Selections(stack))
            {
                cancellationToken.ThrowIfCancellationRequested();
                RequireSelection(primitive, materialIndex, selection);
            }
        }

        foreach (var layer in material.Layers)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (layer.VertexFactor is { } factor)
            {
                RequireSelection(primitive, materialIndex, factor);
            }

            if (layer.CoordinateGenerator is { } generator)
            {
                RequireAttribute(primitive, materialIndex, generator.VectorAttribute, 0, GeneratorVectorComponents);
            }
        }
    }

    /// <summary>Rejects texture-transform animation of a layer whose coordinates are generated per view.</summary>
    /// <param name="document">A document whose property-track targets are already validated.</param>
    /// <param name="cancellationToken">Cancels between tracks.</param>
    /// <exception cref="InvalidDataException">A track targets a generated layer's transform.</exception>
    internal static void ValidateLayerTracks(ModelDocument document, CancellationToken cancellationToken)
    {
        foreach (var clip in document.Animations)
        {
            foreach (var target in clip.PropertyTracks.Select(static track => track.Target))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (target.LayerIndex < 0)
                {
                    continue;
                }

                if (document.Materials[target.Index].Layers[target.LayerIndex].CoordinateGenerator is not null)
                {
                    SceneValidation.Fail(
                        $"Animation '{clip.Name}' drives the texture transform of material {target.Index} layer {target.LayerIndex}, whose coordinates are generated per view.");
                }
            }
        }
    }

    /// <summary>Enumerates every texture binding a stack samples, in declaration order.</summary>
    /// <param name="stack">The stack.</param>
    /// <returns>Layer input samples and input masks, then blend masks; constants contribute nothing.</returns>
    internal static IEnumerable<SceneTextureBinding> Bindings(SceneMaterialLayerStack stack)
    {
        foreach (var layer in stack.Layers)
        {
            foreach (var input in layer.Inputs)
            {
                if (input.Sample.Binding is { } binding)
                {
                    yield return binding;
                }

                if (input.Mask is not { } mask)
                {
                    continue;
                }

                foreach (var masked in MaskBindings(mask))
                {
                    yield return masked;
                }
            }
        }

        foreach (var masked in stack.Blends.SelectMany(static blend => MaskBindings(blend.Mask)))
        {
            yield return masked;
        }
    }

    /// <summary>Enumerates every attribute selection a stack reads, in declaration order.</summary>
    /// <param name="stack">The stack.</param>
    /// <returns>Layer tints and input masks, then blend masks, then the coverage term.</returns>
    internal static IEnumerable<SceneVertexAttributeSelection> Selections(SceneMaterialLayerStack stack)
    {
        foreach (var layer in stack.Layers)
        {
            if (layer.Tint?.VertexColor is { } tint)
            {
                yield return tint;
            }

            foreach (var masked in layer.Inputs.Select(static input => input.Mask?.Vertex)
                         .OfType<SceneVertexAttributeSelection>())
            {
                yield return masked;
            }
        }

        foreach (var vertex in stack.Blends.Select(static blend => blend.Mask.Vertex)
                     .OfType<SceneVertexAttributeSelection>())
        {
            yield return vertex;
        }

        if (stack.Opacity?.Vertex is { } coverage)
        {
            yield return coverage;
        }
    }

    /// <summary>Enumerates the texture bindings of one mask.</summary>
    /// <param name="mask">The mask.</param>
    /// <returns>The mask texture and the detail texture when they are sampled.</returns>
    private static IEnumerable<SceneTextureBinding> MaskBindings(SceneMaterialLayerMask mask)
    {
        if (mask.Texture?.Binding is { } texture)
        {
            yield return texture;
        }

        if (mask.Detail?.Binding is { } detail)
        {
            yield return detail;
        }
    }

    /// <summary>Resolves a named selection against a primitive; the vertex color always exists.</summary>
    /// <param name="primitive">The primitive using the material.</param>
    /// <param name="materialIndex">The material's index, named by failures.</param>
    /// <param name="selection">The selection.</param>
    /// <exception cref="InvalidDataException">The named stream is missing, too narrow or ambiguous.</exception>
    private static void RequireSelection(ScenePrimitive primitive, int materialIndex,
        SceneVertexAttributeSelection selection)
    {
        if (selection.AttributeName is { } name)
        {
            RequireAttribute(primitive, materialIndex, name, selection.FirstComponent, selection.ComponentCount);
        }
    }

    /// <summary>Requires exactly one Vertex-domain stream with the name and enough components.</summary>
    /// <param name="primitive">The primitive using the material.</param>
    /// <param name="materialIndex">The material's index, named by failures.</param>
    /// <param name="name">The exact stream name.</param>
    /// <param name="firstComponent">The first component read.</param>
    /// <param name="componentCount">The number of consecutive components read.</param>
    /// <exception cref="InvalidDataException">The stream is missing, too narrow or ambiguous.</exception>
    private static void RequireAttribute(ScenePrimitive primitive, int materialIndex, string name,
        int firstComponent, int componentCount)
    {
        var matches = primitive.Attributes.Where(stream => stream.Domain == SceneAttributeDomain.Vertex &&
                                                           string.Equals(stream.Name, name, StringComparison.Ordinal))
            .Take(2).ToList();
        if (matches.Count > 1)
        {
            SceneValidation.Fail(
                $"Primitive '{primitive.Name}' has more than one vertex attribute '{name}' required by material {materialIndex}.");
        }

        var last = firstComponent + componentCount - 1;
        if (matches.Count == 0 || matches[0].Components <= last)
        {
            SceneValidation.Fail(
                $"Primitive '{primitive.Name}' lacks attribute '{name}' (components {firstComponent}..{last}) required by material {materialIndex}.");
        }
    }
}
