using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Mixes independently sampled properties or basis-composed local matrices in bounded unpublished storage.</summary>
internal static class ScenePoseLayerMixer
{
    /// <summary>Marks one node's independently sampled components until its current layer is accumulated.</summary>
    private const byte LayerSampleReady = 8;

    /// <summary>Accumulates normal property or complete matrix weights, then supplies missing weight from authored rest.</summary>
    /// <param name="document">The validated immutable scene.</param>
    /// <param name="curves">Prepared matrix samplers indexed by original clip and track.</param>
    /// <param name="state">Reset, unpublished output and fixed-capacity scratch.</param>
    /// <param name="cancellationToken">Cancellation checked during channels and large morph vectors.</param>
    internal static void Apply(ModelDocument document, SceneMatrixCurve[][] curves, ScenePoseState state,
        CancellationToken cancellationToken)
    {
        Array.Clear(state.BlendWeights);
        for (var layerIndex = 0; layerIndex < state.AnimationLayers.Count; layerIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var layer = state.AnimationLayers[layerIndex];
            if (layer.Weight == 0) continue;
            var clip = document.Animations[layer.ClipIndex];
            var clipSeconds = clip.Clock?.Map(layer.TimeSeconds) ?? layer.TimeSeconds;
            foreach (var track in clip.TransformTracks)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (track.State == SceneAnimationChannelState.NotDriven) continue;
                var trackSeconds = track.Clock?.Map(clipSeconds) ?? clipSeconds;
                if ((state.LayerTargets[track.NodeIndex] & ScenePoseLayerValidation.TransformBasis) != 0)
                    SampleLayerTransform(document, state, track, trackSeconds, cancellationToken);
                else ApplyTransform(state, track, trackSeconds, layer.Weight, cancellationToken);
            }
            if (state.LayerComponents.Length != 0)
                CompleteLayerTransforms(document, state, clip, layer.Weight, cancellationToken);
            for (var index = 0; index < clip.MatrixTracks.Count; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var track = clip.MatrixTracks[index];
                var node = track.NodeIndex;
                var trackSeconds = track.Clock?.Map(clipSeconds) ?? clipSeconds;
                var sample = curves[layer.ClipIndex][index].Sample(trackSeconds);
                AccumulateMatrix(state, node, sample, layer.Weight);
            }
            foreach (var track in clip.MorphTracks)
            {
                var trackSeconds = track.Clock?.Map(clipSeconds) ?? clipSeconds;
                ApplyMorph(state, track, trackSeconds, layer.Weight, cancellationToken);
            }
        }
        Complete(document, state, cancellationToken);
    }

    /// <summary>Starts one node's current layer from authored components, independently of previously mixed layers.</summary>
    /// <param name="document">Validated authored components.</param>
    /// <param name="state">The reusable component scratch and per-layer markers.</param>
    /// <param name="node">The exact component-backed node.</param>
    private static void PrepareLayerComponents(ModelDocument document, ScenePoseState state, int node)
    {
        if ((state.LayerTargets[node] & LayerSampleReady) != 0) return;
        state.LayerComponents[node] = document.Nodes[node].LocalTrs!.Value;
        state.LayerTargets[node] |= LayerSampleReady;
    }

    /// <summary>Samples one component without blending so its layer can compose a complete affine local matrix.</summary>
    /// <param name="document">Authored rest values for missing component channels.</param>
    /// <param name="state">The independent component sampling scratch.</param>
    /// <param name="track">The exact validated source component channel.</param>
    /// <param name="seconds">Independent absolute clip time.</param>
    /// <param name="cancellationToken">Cancellation passed through source interpolation.</param>
    private static void SampleLayerTransform(ModelDocument document, ScenePoseState state, SceneTransformTrack track,
        float seconds, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var node = track.NodeIndex;
        PrepareLayerComponents(document, state, node);
        var components = state.LayerComponents[node];
        if (track.Property == SceneTransformProperty.Rotation)
            components = components with { Rotation = ScenePoseChannel.SampleRotation(track, seconds, cancellationToken) };
        else
        {
            Span<float> vector = stackalloc float[3];
            ScenePoseChannel.SampleTransform(track, seconds, vector, cancellationToken);
            var value = new Vector3(vector[0], vector[1], vector[2]);
            components = track.Property == SceneTransformProperty.Translation
                ? components with { Translation = value } : components with { Scale = value };
        }
        state.LayerComponents[node] = components;
    }

    /// <summary>Composes basis and plain component layers once per node before applying their complete matrix weights.</summary>
    /// <param name="document">Authored components for basis-only node contributions.</param>
    /// <param name="state">Independent samples and accumulated full-matrix output.</param>
    /// <param name="clip">The current contributing clip.</param>
    /// <param name="weight">The positive normal weight, counted once per targeted node.</param>
    /// <param name="cancellationToken">Cancellation checked throughout both source target lists.</param>
    private static void CompleteLayerTransforms(ModelDocument document, ScenePoseState state, SceneAnimation clip,
        float weight, CancellationToken cancellationToken)
    {
        foreach (var basis in clip.TransformBases)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var node = basis.NodeIndex;
            PrepareLayerComponents(document, state, node);
            AccumulateMatrix(state, node, state.LayerComponents[node].ToMatrix() * basis.PostTransform, weight);
            state.LayerTargets[node] = (byte)(state.LayerTargets[node] & ~LayerSampleReady);
        }
        foreach (var track in clip.TransformTracks)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var node = track.NodeIndex;
            if ((state.LayerTargets[node] & LayerSampleReady) == 0) continue;
            AccumulateMatrix(state, node, state.LayerComponents[node].ToMatrix(), weight);
            state.LayerTargets[node] = (byte)(state.LayerTargets[node] & ~LayerSampleReady);
        }
    }

    /// <summary>Accumulates one finite affine sample with a single normal layer weight.</summary>
    /// <param name="state">Unpublished local matrices and accumulated weights.</param>
    /// <param name="node">The exact target node.</param>
    /// <param name="sample">The complete sampled local matrix, including any transform basis.</param>
    /// <param name="contribution">The positive layer weight.</param>
    /// <exception cref="ArithmeticException">The sampled matrix is not finite and affine.</exception>
    private static void AccumulateMatrix(ScenePoseState state, int node, Matrix4x4 sample, float contribution)
    {
        if (!SceneValidation.IsFiniteAffine(sample))
            throw new ArithmeticException("Animation sampling produced a non-finite affine transform.");
        ref var weight = ref state.BlendWeights[node].Matrix;
        state.LocalMatrices[node] = weight == 0 ? sample
            : BlendMatrix(state.LocalMatrices[node], sample, contribution / (weight + contribution));
        weight += contribution;
    }

    /// <summary>Samples one existing component channel and mixes only that component's accumulated weight.</summary>
    /// <param name="state">Reset, unpublished components and weights.</param>
    /// <param name="track">The exact validated transform channel.</param>
    /// <param name="seconds">Signed source time after explicit clip/controller clocks.</param>
    /// <param name="contribution">The positive normal layer weight.</param>
    /// <param name="cancellationToken">Cancellation passed through to the existing sampler.</param>
    private static void ApplyTransform(ScenePoseState state, SceneTransformTrack track, float seconds, float contribution,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var node = track.NodeIndex;
        var components = state.Components[node];
        ref var weights = ref state.BlendWeights[node];
        if (track.Property == SceneTransformProperty.Rotation)
        {
            var sample = ScenePoseChannel.SampleRotation(track, seconds, cancellationToken);
            var result = weights.Rotation == 0 ? sample
                : BlendRotation(components.Rotation, sample, contribution / (weights.Rotation + contribution));
            state.Components[node] = components with { Rotation = result };
            weights.Rotation += contribution;
            return;
        }
        Span<float> vector = stackalloc float[3];
        ScenePoseChannel.SampleTransform(track, seconds, vector, cancellationToken);
        var value = new Vector3(vector[0], vector[1], vector[2]);
        if (track.Property == SceneTransformProperty.Translation)
        {
            var result = weights.Translation == 0 ? value
                : BlendVector(components.Translation, value, contribution / (weights.Translation + contribution));
            state.Components[node] = components with { Translation = result };
            weights.Translation += contribution;
        }
        else
        {
            var result = weights.Scale == 0 ? value
                : BlendVector(components.Scale, value, contribution / (weights.Scale + contribution));
            state.Components[node] = components with { Scale = result };
            weights.Scale += contribution;
        }
    }

    /// <summary>Samples and mixes the complete node-targeted morph vector without truncation or weight clamping.</summary>
    /// <param name="state">Unpublished morph output and its maximum-width sampling scratch.</param>
    /// <param name="track">The validated complete morph channel.</param>
    /// <param name="seconds">Signed source time after explicit clip/controller clocks.</param>
    /// <param name="contribution">The positive normal layer weight.</param>
    /// <param name="cancellationToken">Cancellation observed throughout large vectors.</param>
    private static void ApplyMorph(ScenePoseState state, SceneMorphTrack track, float seconds, float contribution,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var sample = state.MorphScratch.AsSpan(0, track.TargetCount);
        ScenePoseChannel.Sample(track.Times, track.Weights, track.Interpolation, seconds, sample, cancellationToken);
        var destination = state.MorphWeights[track.NodeIndex];
        ref var weight = ref state.BlendWeights[track.NodeIndex].Morph;
        var amount = contribution / (weight + contribution);
        for (var target = 0; target < destination.Length; target++)
        {
            if ((target & 1023) == 0) cancellationToken.ThrowIfCancellationRequested();
            destination[target] = weight == 0 ? sample[target] : BlendScalar(destination[target], sample[target], amount);
        }
        weight += contribution;
    }

    /// <summary>Retains untouched authored matrices and blends each underweight property with its own rest value.</summary>
    /// <param name="document">Source matrices and explicit components.</param>
    /// <param name="state">Completed weighted averages awaiting rest contributions.</param>
    /// <param name="cancellationToken">Cancellation checked across nodes and morph targets.</param>
    private static void Complete(ModelDocument document, ScenePoseState state, CancellationToken cancellationToken)
    {
        for (var node = 0; node < document.Nodes.Count; node++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var weights = state.BlendWeights[node];
            if (weights.Matrix > 0)
            {
                if (weights.Matrix < 1)
                    state.LocalMatrices[node] = BlendMatrix(document.Nodes[node].LocalTransform, state.LocalMatrices[node], weights.Matrix);
            }
            else if (weights.Translation > 0 || weights.Rotation > 0 || weights.Scale > 0)
            {
                var original = document.Nodes[node].LocalTrs!.Value;
                var components = state.Components[node];
                if (weights.Translation is > 0 and < 1)
                    components = components with { Translation = BlendVector(original.Translation, components.Translation, weights.Translation) };
                if (weights.Rotation is > 0 and < 1)
                    components = components with { Rotation = BlendRotation(original.Rotation, components.Rotation, weights.Rotation) };
                if (weights.Scale is > 0 and < 1)
                    components = components with { Scale = BlendVector(original.Scale, components.Scale, weights.Scale) };
                state.Components[node] = components;
                state.LocalMatrices[node] = components.ToMatrix();
            }
            if (weights.Morph is not (> 0 and < 1)) continue;
            var targets = state.MorphWeights[node];
            var defaults = SceneMorphDefaults.Get(document, node);
            for (var target = 0; target < targets.Length; target++)
            {
                if ((target & 1023) == 0) cancellationToken.ThrowIfCancellationRequested();
                targets[target] = BlendScalar(defaults?[target] ?? 0, targets[target], weights.Morph);
            }
        }
    }

    /// <summary>Interpolates finite source components in double precision to avoid intermediate float overflow.</summary>
    /// <param name="first">The preceding average or authored rest component.</param>
    /// <param name="second">The next sample or completed average.</param>
    /// <param name="amount">Normalized contribution in the closed unit interval.</param>
    /// <returns>A finite, representable weighted component.</returns>
    private static float BlendScalar(float first, float second, double amount)
    {
        var result = (float)((1 - amount) * first + amount * second);
        if (!float.IsFinite(result)) throw new ArithmeticException("Animation mixing produced a non-finite component.");
        return result;
    }

    /// <summary>Mixes three components independently using the same normalized property weight.</summary>
    /// <param name="first">The preceding average or authored rest vector.</param>
    /// <param name="second">The next sample or completed average.</param>
    /// <param name="amount">The normalized contribution.</param>
    /// <returns>The mixed translation or scale.</returns>
    private static Vector3 BlendVector(Vector3 first, Vector3 second, double amount) => new(
        BlendScalar(first.X, second.X, amount), BlendScalar(first.Y, second.Y, amount), BlendScalar(first.Z, second.Z, amount));

    /// <summary>Uses sequential shortest-path spherical interpolation, then removes accumulated unit-length roundoff.</summary>
    /// <param name="first">The preceding unit average or authored rest rotation.</param>
    /// <param name="second">The next normalized sample.</param>
    /// <param name="amount">The normalized contribution in mixing order.</param>
    /// <returns>A finite unit rotation, including when source quaternions have opposite signs.</returns>
    private static Quaternion BlendRotation(Quaternion first, Quaternion second, double amount)
    {
        var result = Quaternion.Slerp(first, second, (float)amount);
        var length = Math.Sqrt((double)result.X * result.X + (double)result.Y * result.Y +
            (double)result.Z * result.Z + (double)result.W * result.W);
        if (!double.IsFinite(length) || length == 0) throw new ArithmeticException("Animation mixing produced an undefined rotation.");
        return new Quaternion((float)(result.X / length), (float)(result.Y / length), (float)(result.Z / length), (float)(result.W / length));
    }

    /// <summary>Mixes every matrix element without decomposition, retaining authored shear and source matrix policy.</summary>
    /// <param name="first">The preceding matrix average or exact authored local matrix.</param>
    /// <param name="second">The independently sampled matrix.</param>
    /// <param name="amount">Normalized contribution in the closed unit interval.</param>
    /// <returns>The full affine weighted matrix.</returns>
    private static Matrix4x4 BlendMatrix(Matrix4x4 first, Matrix4x4 second, double amount) => new(
        BlendScalar(first.M11, second.M11, amount), BlendScalar(first.M12, second.M12, amount),
        BlendScalar(first.M13, second.M13, amount), BlendScalar(first.M14, second.M14, amount),
        BlendScalar(first.M21, second.M21, amount), BlendScalar(first.M22, second.M22, amount),
        BlendScalar(first.M23, second.M23, amount), BlendScalar(first.M24, second.M24, amount),
        BlendScalar(first.M31, second.M31, amount), BlendScalar(first.M32, second.M32, amount),
        BlendScalar(first.M33, second.M33, amount), BlendScalar(first.M34, second.M34, amount),
        BlendScalar(first.M41, second.M41, amount), BlendScalar(first.M42, second.M42, amount),
        BlendScalar(first.M43, second.M43, amount), BlendScalar(first.M44, second.M44, amount));
}
