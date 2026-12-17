// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Runtime.CompilerServices;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Samples property curves into one unpublished pose bank using fixed document-sized storage.</summary>
/// <remarks>
///     The caller resets this bank before sampling and publishes it only after all pose work succeeds.
///     Each property receives its own normal weighted average, with authored rest filling totals below one.
///     Unknown ambient rest remains unknown while its residual is positive. Visibility averages binary values
///     against each node's authored rest and uses an inclusive 0.5 threshold; this is Shared's normal mixer, not an engine
///     priority rule.
/// </remarks>
internal sealed class ScenePropertyPoseState
{
    private const int MaterialPropertyCount = 6;
    private const int LayerPropertyCount = 5;
    private readonly ModelDocument _document;
    private readonly int[] _layerOffsets;
    private readonly int _layerWeightStart;
    private readonly SceneTextureTransform[] _layers;
    private readonly SceneMaterialPose[] _materials;
    private readonly int _nodeWeightStart;
    private readonly double[] _visibility;
    private readonly double[] _weights;

    /// <summary>Allocates one fixed bank after the evaluator's numeric payload admission.</summary>
    /// <param name="document">The structurally validated document supplying exact property domains.</param>
    /// <param name="cancellationToken">Cancellation checked during sizing and offset construction.</param>
    /// <exception cref="OverflowException">A required array length exceeds the managed index domain.</exception>
    internal ScenePropertyPoseState(ModelDocument document, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(document);
        cancellationToken.ThrowIfCancellationRequested();
        _document = document;
        var layerCount = CountLayers(document, cancellationToken);
        _layerWeightStart = checked(document.Materials.Count * MaterialPropertyCount);
        _nodeWeightStart = checked(_layerWeightStart + layerCount * LayerPropertyCount);
        var weightCount = checked(_nodeWeightStart + document.Nodes.Count);
        _materials = new SceneMaterialPose[document.Materials.Count];
        _layers = new SceneTextureTransform[layerCount];
        _visibility = new double[document.Nodes.Count];
        _weights = new double[weightCount];
        _layerOffsets = new int[checked(document.Materials.Count + 1)];
        for (var material = 0; material < document.Materials.Count; material++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _layerOffsets[material + 1] = checked(_layerOffsets[material] + document.Materials[material].Layers.Count);
        }

        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>Counts every owned numeric array in one bank, excluding managed headers and transient stack scratch.</summary>
    /// <param name="document">The validated property domains whose two banks the caller will budget.</param>
    /// <param name="cancellationToken">Cancellation checked during source layer counting.</param>
    /// <returns>The exact numeric payload bytes for one property bank.</returns>
    /// <exception cref="OverflowException">An array length or total payload is not representable.</exception>
    internal static long BufferBytes(ModelDocument document, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(document);
        cancellationToken.ThrowIfCancellationRequested();
        var layers = CountLayers(document, cancellationToken);
        var materials = document.Materials.Count;
        var nodes = document.Nodes.Count;
        var weights = checked(materials * MaterialPropertyCount + layers * LayerPropertyCount + nodes);
        var offsets = checked(materials + 1);
        return checked((long)materials * Unsafe.SizeOf<SceneMaterialPose>() +
                       (long)layers * Unsafe.SizeOf<SceneTextureTransform>() + (long)nodes * sizeof(double) +
                       (long)weights * sizeof(double) + (long)offsets * sizeof(int));
    }

    /// <summary>Restores exact source factors, ordered layer transforms and authored node visibility.</summary>
    /// <param name="cancellationToken">Cancellation checked across all source domains.</param>
    internal void Reset(CancellationToken cancellationToken)
    {
        for (var material = 0; material < _materials.Length; material++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var source = _document.Materials[material];
            _materials[material] = GetMaterialDefault(source);
            for (var layer = 0; layer < source.Layers.Count; layer++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                _layers[_layerOffsets[material] + layer] = GetLayerDefault(source, layer);
            }
        }

        for (var node = 0; node < _visibility.Length; node++)
        {
            if ((node & 1023) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            _visibility[node] = _document.Nodes[node].Visible ? 1 : 0;
        }

        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>Samples direct property channels after composing the clip and controller clocks exactly once.</summary>
    /// <param name="clip">The source clip with structurally validated targets and curves.</param>
    /// <param name="clipInputSeconds">Original caller time before either authored clock.</param>
    /// <param name="cancellationToken">Cancellation observed by each sample and property write.</param>
    internal void ApplyClip(SceneAnimation clip, float clipInputSeconds, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var clipSeconds = clip.Clock?.Map(clipInputSeconds) ?? clipInputSeconds;
        Span<float> sample = stackalloc float[3];
        for (var index = 0; index < clip.PropertyTracks.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var track = clip.PropertyTracks[index];
            track.Curve.Sample(track.Clock?.Map(clipSeconds) ?? clipSeconds, sample, cancellationToken);
            Write(track.Target,
                track.Curve.ComponentCount == 3
                    ? new Vector3(sample[0], sample[1], sample[2])
                    : new Vector3(sample[0], 0, 0));
        }

        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>Mixes independently timed property channels without allocation or dependence on the previous pose.</summary>
    /// <param name="layers">Validated normal layer weights and original clip input times in stable order.</param>
    /// <param name="cancellationToken">Cancellation observed while sampling, accumulating and supplying rest.</param>
    internal void ApplyLayers(IReadOnlyList<SceneAnimationLayer> layers, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Array.Clear(_weights);
        Span<float> sample = stackalloc float[3];
        for (var index = 0; index < layers.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var layer = layers[index];
            if (layer.Weight == 0)
            {
                continue;
            }

            var clip = _document.Animations[layer.ClipIndex];
            var clipSeconds = clip.Clock?.Map(layer.TimeSeconds) ?? layer.TimeSeconds;
            for (var trackIndex = 0; trackIndex < clip.PropertyTracks.Count; trackIndex++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var track = clip.PropertyTracks[trackIndex];
                track.Curve.Sample(track.Clock?.Map(clipSeconds) ?? clipSeconds, sample, cancellationToken);
                var value = track.Curve.ComponentCount == 3
                    ? new Vector3(sample[0], sample[1], sample[2])
                    : new Vector3(sample[0], 0, 0);
                Accumulate(track.Target, value, layer.Weight);
            }
        }

        Complete(cancellationToken);
    }

    /// <summary>Returns sampled factors for one exact material identity.</summary>
    /// <param name="material">The original material index.</param>
    /// <returns>A value copy independent of subsequent bank reuse.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The material index is outside the document.</exception>
    internal SceneMaterialPose Material(int material)
    {
        if ((uint)material >= (uint)_materials.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(material));
        }

        return _materials[material];
    }

    /// <summary>Returns one ordered texture occurrence's sampled transform and unchanged coordinate override.</summary>
    /// <param name="material">The original material index.</param>
    /// <param name="layer">The source layer ordinal, independent of matching bindings elsewhere.</param>
    /// <returns>The sampled transform as a value copy.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Either identity is outside its exact domain.</exception>
    internal SceneTextureTransform Layer(int material, int layer)
    {
        if ((uint)material >= (uint)_materials.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(material));
        }

        if ((uint)layer >= (uint)(_layerOffsets[material + 1] - _layerOffsets[material]))
        {
            throw new ArgumentOutOfRangeException(nameof(layer));
        }

        return _layers[_layerOffsets[material] + layer];
    }

    /// <summary>Applies Shared's inclusive half-weight visibility threshold without changing hierarchy or draw ownership.</summary>
    /// <param name="node">The exact source node index.</param>
    /// <returns>True when this node's own sampled visibility is at least one half.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The node index is outside the document.</exception>
    internal bool IsVisible(int node)
    {
        if ((uint)node >= (uint)_visibility.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(node));
        }

        return _visibility[node] >= .5;
    }

    /// <summary>Retains exact source factors where declared and otherwise uses their existing portable factors.</summary>
    /// <param name="material">The immutable material whose authored defaults remain unchanged.</param>
    /// <returns>Rest factors with unknown ambient preserved as null.</returns>
    internal static SceneMaterialPose GetMaterialDefault(SceneMaterial material)
    {
        ArgumentNullException.ThrowIfNull(material);
        var source = material.Source;
        return new SceneMaterialPose(source?.BaseColor ?? material.BaseColor,
            source?.SpecularColor ?? material.SpecularColorFactor,
            source?.AmbientColor, source?.EmissiveColor ?? material.EmissiveFactor,
            source?.EmissiveMultiplier ?? material.EmissiveStrength);
    }

    /// <summary>Retains an exact source occurrence's transform, using identity only when no transform was authored.</summary>
    /// <param name="material">The material owning the source layer sequence.</param>
    /// <param name="layer">The exact occurrence ordinal.</param>
    /// <returns>The original transform including its coordinate override, or explicit identity.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The layer index is outside the material's source sequence.</exception>
    internal static SceneTextureTransform GetLayerDefault(SceneMaterial material, int layer)
    {
        ArgumentNullException.ThrowIfNull(material);
        if ((uint)layer >= (uint)material.Layers.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(layer));
        }

        return material.Layers[layer].Binding.Transform ?? SceneTextureTransform.Identity;
    }

    /// <summary>Counts ordered source occurrences without merging repeated bindings.</summary>
    /// <param name="document">The document owning every material sequence.</param>
    /// <param name="cancellationToken">Cancellation checked per material.</param>
    /// <returns>The checked flat layer count.</returns>
    private static int CountLayers(ModelDocument document, CancellationToken cancellationToken)
    {
        var count = 0;
        foreach (var material in document.Materials)
        {
            cancellationToken.ThrowIfCancellationRequested();
            count = checked(count + material.Layers.Count);
        }

        return count;
    }

    /// <summary>Resolves one independent weight slot using validated numeric identities.</summary>
    /// <param name="target">The exact property and domain indices.</param>
    /// <returns>A unique fixed-array index for the target.</returns>
    private int WeightIndex(ScenePropertyTarget target)
    {
        return (int)target.Kind switch
        {
            < MaterialPropertyCount => target.Index * MaterialPropertyCount + (int)target.Kind,
            < (int)ScenePropertyKind.NodeVisibility => _layerWeightStart +
                                                       (_layerOffsets[target.Index] + target.LayerIndex) *
                                                       LayerPropertyCount + (int)target.Kind -
                                                       (int)ScenePropertyKind.LayerOffsetU,
            _ => _nodeWeightStart + target.Index
        };
    }

    /// <summary>Adds one finite sample to its independent normal average.</summary>
    /// <param name="target">The validated exact target.</param>
    /// <param name="sample">Scalar X or complete RGB from the numeric curve.</param>
    /// <param name="contribution">The positive finite layer weight.</param>
    private void Accumulate(ScenePropertyTarget target, Vector3 sample, float contribution)
    {
        ref var weight = ref _weights[WeightIndex(target)];
        var nextWeight = weight + contribution;
        if (!double.IsFinite(nextWeight))
        {
            throw new ArithmeticException("Property animation weight overflowed.");
        }

        if (target.Kind == ScenePropertyKind.NodeVisibility)
        {
            var previous = _visibility[target.Index];
            var amount = contribution / nextWeight;
            _visibility[target.Index] = weight == 0 ? sample.X : (1 - amount) * previous + amount * sample.X;
        }
        else
        {
            Write(target, weight == 0 ? sample : Blend(Read(target), sample, contribution / nextWeight));
        }

        weight = nextWeight;
    }

    /// <summary>Reads a sampled RGB or scalar X without allocating a property object.</summary>
    /// <param name="target">The validated target, already populated before an average is extended.</param>
    /// <returns>The sampled vector; scalar targets use only X.</returns>
    private Vector3 Read(ScenePropertyTarget target)
    {
        if ((int)target.Kind < MaterialPropertyCount)
        {
            var material = _materials[target.Index];
            return target.Kind switch
            {
                ScenePropertyKind.MaterialBaseColor => new Vector3(material.BaseColor.X, material.BaseColor.Y,
                    material.BaseColor.Z),
                ScenePropertyKind.MaterialSpecularColor => material.SpecularColor,
                ScenePropertyKind.MaterialAmbientColor => material.AmbientColor!.Value,
                ScenePropertyKind.MaterialEmissiveColor => material.EmissiveColor,
                ScenePropertyKind.MaterialAlpha => new Vector3(material.BaseColor.W, 0, 0),
                _ => new Vector3(material.EmissiveStrength, 0, 0)
            };
        }

        var layer = _layers[_layerOffsets[target.Index] + target.LayerIndex];
        return new Vector3(target.Kind switch
        {
            ScenePropertyKind.LayerOffsetU => layer.Offset.X,
            ScenePropertyKind.LayerOffsetV => layer.Offset.Y,
            ScenePropertyKind.LayerScaleU => layer.Scale.X,
            ScenePropertyKind.LayerScaleV => layer.Scale.Y,
            _ => layer.Rotation
        }, 0, 0);
    }

    /// <summary>Writes only the addressed property, retaining all other factors and layer metadata.</summary>
    /// <param name="target">The validated source identity.</param>
    /// <param name="value">The sampled RGB or scalar X.</param>
    private void Write(ScenePropertyTarget target, Vector3 value)
    {
        if (target.Kind == ScenePropertyKind.NodeVisibility)
        {
            _visibility[target.Index] = value.X;
            return;
        }

        if ((int)target.Kind < MaterialPropertyCount)
        {
            ref var material = ref _materials[target.Index];
            material = target.Kind switch
            {
                ScenePropertyKind.MaterialBaseColor => material with
                {
                    BaseColor = new Vector4(value, material.BaseColor.W)
                },
                ScenePropertyKind.MaterialSpecularColor => material with { SpecularColor = value },
                ScenePropertyKind.MaterialAmbientColor => material with { AmbientColor = value },
                ScenePropertyKind.MaterialEmissiveColor => material with { EmissiveColor = value },
                ScenePropertyKind.MaterialAlpha => material with
                {
                    BaseColor = new Vector4(material.BaseColor.X, material.BaseColor.Y, material.BaseColor.Z,
                        value.X)
                },
                _ => material with { EmissiveStrength = value.X }
            };
            return;
        }

        ref var layer = ref _layers[_layerOffsets[target.Index] + target.LayerIndex];
        layer = target.Kind switch
        {
            ScenePropertyKind.LayerOffsetU => layer with { Offset = new Vector2(value.X, layer.Offset.Y) },
            ScenePropertyKind.LayerOffsetV => layer with { Offset = new Vector2(layer.Offset.X, value.X) },
            ScenePropertyKind.LayerScaleU => layer with { Scale = new Vector2(value.X, layer.Scale.Y) },
            ScenePropertyKind.LayerScaleV => layer with { Scale = new Vector2(layer.Scale.X, value.X) },
            _ => layer with { Rotation = value.X }
        };
    }

    /// <summary>Supplies residual authored rest independently for every material, layer and visibility property.</summary>
    /// <param name="cancellationToken">Cancellation checked throughout the complete output domain.</param>
    private void Complete(CancellationToken cancellationToken)
    {
        for (var material = 0; material < _materials.Length; material++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var rest = GetMaterialDefault(_document.Materials[material]);
            ref var posed = ref _materials[material];
            var first = material * MaterialPropertyCount;
            var baseRgb = Finish(new Vector3(rest.BaseColor.X, rest.BaseColor.Y, rest.BaseColor.Z),
                new Vector3(posed.BaseColor.X, posed.BaseColor.Y, posed.BaseColor.Z), _weights[first]);
            var ambientWeight = _weights[first + (int)ScenePropertyKind.MaterialAmbientColor];
            var ambient = posed.AmbientColor;
            if (ambientWeight is > 0 and < 1)
            {
                ambient = rest.AmbientColor is { } original ? Blend(original, ambient!.Value, ambientWeight) : null;
            }

            posed = new SceneMaterialPose(
                new Vector4(baseRgb,
                    Finish(rest.BaseColor.W, posed.BaseColor.W,
                        _weights[first + (int)ScenePropertyKind.MaterialAlpha])),
                Finish(rest.SpecularColor, posed.SpecularColor,
                    _weights[first + (int)ScenePropertyKind.MaterialSpecularColor]), ambient,
                Finish(rest.EmissiveColor, posed.EmissiveColor,
                    _weights[first + (int)ScenePropertyKind.MaterialEmissiveColor]),
                Finish(rest.EmissiveStrength, posed.EmissiveStrength,
                    _weights[first + (int)ScenePropertyKind.MaterialEmissiveStrength]));
            CompleteLayers(material, cancellationToken);
        }

        for (var node = 0; node < _visibility.Length; node++)
        {
            if ((node & 1023) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            var weight = _weights[_nodeWeightStart + node];
            if (weight is > 0 and < 1)
            {
                _visibility[node] = (1 - weight) * (_document.Nodes[node].Visible ? 1 : 0) + weight * _visibility[node];
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>Completes each source layer's independent UV components while retaining its exact coordinate override.</summary>
    /// <param name="material">The material whose contiguous layer range is completed.</param>
    /// <param name="cancellationToken">Cancellation checked per source occurrence.</param>
    private void CompleteLayers(int material, CancellationToken cancellationToken)
    {
        var source = _document.Materials[material];
        for (var layer = 0; layer < source.Layers.Count; layer++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var flat = _layerOffsets[material] + layer;
            var rest = GetLayerDefault(source, layer);
            ref var posed = ref _layers[flat];
            var first = _layerWeightStart + flat * LayerPropertyCount;
            posed = posed with
            {
                Offset = new Vector2(Finish(rest.Offset.X, posed.Offset.X, _weights[first]),
                    Finish(rest.Offset.Y, posed.Offset.Y, _weights[first + 1])),
                Scale = new Vector2(Finish(rest.Scale.X, posed.Scale.X, _weights[first + 2]),
                    Finish(rest.Scale.Y, posed.Scale.Y, _weights[first + 3])),
                Rotation = Finish(rest.Rotation, posed.Rotation, _weights[first + 4])
            };
        }
    }

    /// <summary>Preserves a complete average or supplies a scalar's missing normal weight from authored rest.</summary>
    /// <param name="rest">The original scalar.</param>
    /// <param name="posed">The sampled weighted average, or untouched rest when no channel contributed.</param>
    /// <param name="weight">The target's independent total normal weight.</param>
    /// <returns>The finite completed scalar.</returns>
    private static float Finish(float rest, float posed, double weight)
    {
        return weight is > 0 and < 1 ? Blend(rest, posed, weight) : posed;
    }

    /// <summary>Preserves a complete RGB average or supplies its missing normal weight from authored rest.</summary>
    /// <param name="rest">The original RGB factor.</param>
    /// <param name="posed">The sampled weighted average or untouched rest.</param>
    /// <param name="weight">The color target's independent total normal weight.</param>
    /// <returns>The completed finite RGB factor.</returns>
    private static Vector3 Finish(Vector3 rest, Vector3 posed, double weight)
    {
        return weight is > 0 and < 1 ? Blend(rest, posed, weight) : posed;
    }

    /// <summary>Interpolates finite source factors using double intermediates to avoid avoidable Float32 overflow.</summary>
    /// <param name="first">The earlier average or original rest.</param>
    /// <param name="second">The next sample or final average.</param>
    /// <param name="amount">The normalized weight in the closed unit interval.</param>
    /// <returns>A finite representable scalar without clamping its source range.</returns>
    /// <exception cref="ArithmeticException">The result cannot be represented as a finite single.</exception>
    private static float Blend(float first, float second, double amount)
    {
        var result = (float)((1 - amount) * first + amount * second);
        if (!float.IsFinite(result))
        {
            throw new ArithmeticException("Property animation mixing produced a non-finite factor.");
        }

        return result;
    }

    /// <summary>Interpolates each RGB component with the same independent property weight.</summary>
    /// <param name="first">The previous factor.</param>
    /// <param name="second">The next factor.</param>
    /// <param name="amount">The normalized contribution.</param>
    /// <returns>The finite componentwise mixture.</returns>
    private static Vector3 Blend(Vector3 first, Vector3 second, double amount)
    {
        return new Vector3(
            Blend(first.X, second.X, amount), Blend(first.Y, second.Y, amount), Blend(first.Z, second.Z, amount));
    }
}
