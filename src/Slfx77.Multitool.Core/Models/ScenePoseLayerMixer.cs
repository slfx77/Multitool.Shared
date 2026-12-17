using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Mixes independently sampled properties or basis-composed local matrices in bounded unpublished storage.</summary>
internal static class ScenePoseLayerMixer
{
    /// <summary>Marks one node's independently sampled components until its current layer is accumulated.</summary>
    private const byte LayerSampleReady = 8;

    /// <summary>Marks a current-layer quaternion or Euler sample, which replaces a stored linear slot.</summary>
    /// <remarks>
    ///     Layer validation owns bits 1 (components), 2 (matrix), 4 (transform basis) and 16 (Granny 2 contribution);
    ///     this mixer uses 8 for a ready sample. Both mixer bits are cleared when the node's layer matrix accumulates.
    /// </remarks>
    private const byte LayerRotationSampled = 32;

    /// <summary>Accumulates normal property or complete matrix weights, then supplies missing weight from authored rest.</summary>
    /// <param name="document">The validated immutable scene.</param>
    /// <param name="curves">Prepared matrix samplers indexed by original clip and track.</param>
    /// <param name="state">Reset, unpublished output and fixed-capacity scratch.</param>
    /// <param name="cancellationToken">Cancellation checked during channels and large morph vectors.</param>
    internal static void Apply(ModelDocument document, SceneMatrixCurve[][] curves, ScenePoseState state,
        CancellationToken cancellationToken)
    {
        Array.Clear(state.BlendWeights);
        ClearMorphTargetWeights(state, cancellationToken);
        for (var layerIndex = 0; layerIndex < state.AnimationLayers.Count; layerIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var layer = state.AnimationLayers[layerIndex];
            if (layer.Weight == 0)
            {
                continue;
            }

            var clip = document.Animations[layer.ClipIndex];
            var clipSeconds = clip.Clock?.Map(layer.TimeSeconds) ?? layer.TimeSeconds;
            foreach (var track in clip.TransformTracks)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (track.State == SceneAnimationChannelState.NotDriven)
                {
                    continue;
                }

                var trackSeconds = track.Clock?.Map(clipSeconds) ?? clipSeconds;
                if ((state.LayerTargets[track.NodeIndex] & ScenePoseLayerValidation.TransformBasis) != 0)
                {
                    SampleLayerTransform(document, state, track, trackSeconds, cancellationToken);
                }
                else
                {
                    ApplyTransform(state, track, trackSeconds, layer.Weight, cancellationToken);
                }
            }

            foreach (var track in clip.EulerRotationTracks)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var trackSeconds = track.Clock?.Map(clipSeconds) ?? clipSeconds;
                ApplyEuler(document, state, track, trackSeconds, layer.Weight, cancellationToken);
            }

            if (state.LayerComponents.Length != 0)
            {
                CompleteLayerTransforms(document, state, clip, layer.Weight, cancellationToken);
            }

            for (var index = 0; index < clip.MatrixTracks.Count; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var track = clip.MatrixTracks[index];
                var node = track.NodeIndex;
                var trackSeconds = track.Clock?.Map(clipSeconds) ?? clipSeconds;
                if (track.Granny2Srt is { } granny2)
                {
                    var frame = granny2.SampleFrame(trackSeconds, cancellationToken);
                    state.Granny2Frames[node] = frame;
                    state.LocalMatrices[node] = frame.ToLocalMatrix(cancellationToken);
                    state.BlendWeights[node].Matrix = 1;
                    continue;
                }

                var sample = curves[layer.ClipIndex][index].Sample(trackSeconds, cancellationToken);
                AccumulateMatrix(state, node, sample, layer.Weight);
                if (track.GrannySrt is not null)
                {
                    state.GrannyWorldComposition[node] = 1;
                }
            }

            foreach (var track in clip.MorphTracks)
            {
                var trackSeconds = track.Clock?.Map(clipSeconds) ?? clipSeconds;
                ApplyMorph(state, track, trackSeconds, layer.Weight, cancellationToken);
            }

            foreach (var track in clip.MorphTargetTracks)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var trackSeconds = track.Clock?.Map(clipSeconds) ?? clipSeconds;
                ApplyMorphTarget(state, track, trackSeconds, layer.Weight, cancellationToken);
            }
        }

        Complete(document, state, cancellationToken);
        state.Properties?.ApplyLayers(state.AnimationLayers, cancellationToken);
    }

    /// <summary>Clears individual target participation before reusing either unpublished bank.</summary>
    /// <param name="state">The bank whose previous sample may have completed, failed or been canceled.</param>
    /// <param name="cancellationToken">Cancels between nodes and bounded batches of target totals.</param>
    private static void ClearMorphTargetWeights(ScenePoseState state, CancellationToken cancellationToken)
    {
        foreach (var weights in state.MorphTargetBlendWeights)
        {
            cancellationToken.ThrowIfCancellationRequested();
            for (var offset = 0; offset < weights.Length;)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var count = Math.Min(4096, weights.Length - offset);
                weights.AsSpan(offset, count).Clear();
                offset += count;
            }
        }
    }

    /// <summary>Starts one node's current layer from its component base, independently of previously mixed layers.</summary>
    /// <param name="document">Validated authored or stored linear-slot components.</param>
    /// <param name="state">The reusable component scratch and per-layer markers.</param>
    /// <param name="node">The exact component-backed node.</param>
    private static void PrepareLayerComponents(ModelDocument document, ScenePoseState state, int node)
    {
        if ((state.LayerTargets[node] & LayerSampleReady) != 0)
        {
            return;
        }

        state.LayerComponents[node] = SceneComponentBase.Seed(document.Nodes[node]);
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
        {
            components = components with
            {
                Rotation = ScenePoseChannel.SampleRotation(track, seconds, cancellationToken)
            };
            state.LayerTargets[node] |= LayerRotationSampled;
        }
        else
        {
            Span<float> vector = stackalloc float[3];
            ScenePoseChannel.SampleTransform(track, seconds, vector, cancellationToken);
            var value = new Vector3(vector[0], vector[1], vector[2]);
            components = track.Property == SceneTransformProperty.Translation
                ? components with { Translation = value }
                : components with { Scale = value };
        }

        state.LayerComponents[node] = components;
    }

    /// <summary>Composes basis and plain component layers once per node before applying their complete matrix weights.</summary>
    /// <param name="document">Authored or stored components for basis-only node contributions.</param>
    /// <param name="state">Independent samples and accumulated full-matrix output.</param>
    /// <param name="clip">The current contributing clip.</param>
    /// <param name="weight">The positive normal weight, counted once per targeted node.</param>
    /// <param name="cancellationToken">Cancellation checked throughout the source target lists.</param>
    private static void CompleteLayerTransforms(ModelDocument document, ScenePoseState state, SceneAnimation clip,
        float weight, CancellationToken cancellationToken)
    {
        foreach (var basis in clip.TransformBases)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var node = basis.NodeIndex;
            PrepareLayerComponents(document, state, node);
            AccumulateMatrix(state, node, LayerMatrix(document, state, node) * basis.PostTransform, weight);
            state.LayerTargets[node] = (byte)(state.LayerTargets[node] & ~(LayerSampleReady | LayerRotationSampled));
        }

        foreach (var track in clip.TransformTracks)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var node = track.NodeIndex;
            if ((state.LayerTargets[node] & LayerSampleReady) == 0)
            {
                continue;
            }

            AccumulateMatrix(state, node, LayerMatrix(document, state, node), weight);
            state.LayerTargets[node] = (byte)(state.LayerTargets[node] & ~(LayerSampleReady | LayerRotationSampled));
        }

        foreach (var track in clip.EulerRotationTracks)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var node = track.NodeIndex;
            if ((state.LayerTargets[node] & LayerSampleReady) == 0)
            {
                continue;
            }

            AccumulateMatrix(state, node, LayerMatrix(document, state, node), weight);
            state.LayerTargets[node] = (byte)(state.LayerTargets[node] & ~(LayerSampleReady | LayerRotationSampled));
        }
    }

    /// <summary>Composes current-layer components, keeping a stored slot unless this layer sampled the rotation.</summary>
    /// <param name="document">The node forms: authored TRS components compose exactly as before.</param>
    /// <param name="state">The current layer's component scratch and per-layer markers.</param>
    /// <param name="node">A component-backed node prepared for the current layer.</param>
    /// <returns>The layer's complete local matrix before any transform basis.</returns>
    private static Matrix4x4 LayerMatrix(ModelDocument document, ScenePoseState state, int node)
    {
        return SceneComponentBase.Compose(document.Nodes[node], state.LayerComponents[node],
            (state.LayerTargets[node] & LayerRotationSampled) != 0);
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
        {
            throw new ArithmeticException("Animation sampling produced a non-finite affine transform.");
        }

        ref var weight = ref state.BlendWeights[node].Matrix;
        state.LocalMatrices[node] = weight == 0
            ? sample
            : BlendMatrix(state.LocalMatrices[node], sample, contribution / (weight + contribution));
        weight += contribution;
    }

    /// <summary>Samples one existing component channel and mixes only that component's accumulated weight.</summary>
    /// <param name="state">Reset, unpublished components and weights.</param>
    /// <param name="track">The exact validated transform channel.</param>
    /// <param name="seconds">Signed source time after explicit clip/controller clocks.</param>
    /// <param name="contribution">The positive normal layer weight.</param>
    /// <param name="cancellationToken">Cancellation passed through to the existing sampler.</param>
    private static void ApplyTransform(ScenePoseState state, SceneTransformTrack track, float seconds,
        float contribution,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var node = track.NodeIndex;
        var components = state.Components[node];
        ref var weights = ref state.BlendWeights[node];
        if (track.Property == SceneTransformProperty.Rotation)
        {
            var sample = ScenePoseChannel.SampleRotation(track, seconds, cancellationToken);
            AccumulateRotation(state, node, sample, contribution);
            return;
        }

        Span<float> vector = stackalloc float[3];
        ScenePoseChannel.SampleTransform(track, seconds, vector, cancellationToken);
        var value = new Vector3(vector[0], vector[1], vector[2]);
        if (track.Property == SceneTransformProperty.Translation)
        {
            var result = weights.Translation == 0
                ? value
                : BlendVector(components.Translation, value, contribution / (weights.Translation + contribution));
            state.Components[node] = components with { Translation = result };
            weights.Translation += contribution;
        }
        else
        {
            var result = weights.Scale == 0
                ? value
                : BlendVector(components.Scale, value, contribution / (weights.Scale + contribution));
            state.Components[node] = components with { Scale = result };
            weights.Scale += contribution;
        }
    }

    /// <summary>Samples Euler axes once, contributing either a rotation property or a complete basis-layer matrix.</summary>
    /// <param name="document">Authored components for independently sampled layers.</param>
    /// <param name="state">Unpublished components, layer scratch and accumulated weights.</param>
    /// <param name="track">The validated original Euler driver.</param>
    /// <param name="seconds">Source time after the clip and controller clocks.</param>
    /// <param name="contribution">Positive normal layer weight.</param>
    /// <param name="cancellationToken">Cancels scalar sampling and component preparation.</param>
    private static void ApplyEuler(ModelDocument document, ScenePoseState state, SceneEulerRotationTrack track,
        float seconds, float contribution, CancellationToken cancellationToken)
    {
        var rotation = ScenePoseChannel.SampleEulerRotation(track, seconds, cancellationToken);
        var node = track.NodeIndex;
        if ((state.LayerTargets[node] & ScenePoseLayerValidation.TransformBasis) == 0)
        {
            AccumulateRotation(state, node, rotation, contribution);
            return;
        }

        PrepareLayerComponents(document, state, node);
        state.LayerComponents[node] = state.LayerComponents[node] with { Rotation = rotation };
        state.LayerTargets[node] |= LayerRotationSampled;
    }

    /// <summary>Mixes a sampled quaternion through the existing rotation participation and shortest-path policy.</summary>
    /// <param name="state">Unpublished node components and their independent property weights.</param>
    /// <param name="node">The exact target node.</param>
    /// <param name="sample">A finite normalized Euler or quaternion sample.</param>
    /// <param name="contribution">Positive normal layer weight.</param>
    private static void AccumulateRotation(ScenePoseState state, int node, Quaternion sample, float contribution)
    {
        var components = state.Components[node];
        ref var weight = ref state.BlendWeights[node].Rotation;
        var result = weight == 0
            ? sample
            : BlendRotation(components.Rotation, sample, contribution / (weight + contribution));
        state.Components[node] = components with { Rotation = result };
        weight += contribution;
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
        ScenePoseChannel.SampleMorph(track, seconds, sample, cancellationToken);
        var destination = state.MorphWeights[track.NodeIndex];
        if (state.MorphTargetBlendWeights.Length != 0)
        {
            for (var target = 0; target < destination.Length; target++)
            {
                if ((target & 1023) == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                AccumulateMorphTarget(state, track.NodeIndex, target, sample[target], contribution);
            }

            return;
        }

        ref var weight = ref state.BlendWeights[track.NodeIndex].Morph;
        var amount = contribution / (weight + contribution);
        for (var target = 0; target < destination.Length; target++)
        {
            if ((target & 1023) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            destination[target] =
                weight == 0 ? sample[target] : BlendScalar(destination[target], sample[target], amount);
        }

        weight += contribution;
    }

    /// <summary>Samples one original target's curve without assigning participation to any other morph target.</summary>
    /// <param name="state">Unpublished complete morph vectors and target-specific totals.</param>
    /// <param name="track">The original node/target driver and its scalar curve.</param>
    /// <param name="seconds">Source time after the clip and controller clocks.</param>
    /// <param name="contribution">Positive normal layer weight.</param>
    /// <param name="cancellationToken">Cancels the independent scalar sample.</param>
    private static void ApplyMorphTarget(ScenePoseState state, SceneMorphTargetTrack track, float seconds,
        float contribution, CancellationToken cancellationToken)
    {
        Span<float> sample = stackalloc float[1];
        track.Weight.Sample(seconds, sample, cancellationToken);
        AccumulateMorphTarget(state, track.NodeIndex, track.TargetIndex, sample[0], contribution);
    }

    /// <summary>Mixes complete-vector and individual channels into the same target-specific average.</summary>
    /// <param name="state">Unpublished morph values and their target participation.</param>
    /// <param name="node">The original mesh instance, independent of shared mesh identity.</param>
    /// <param name="target">The original target ordinal.</param>
    /// <param name="sample">The finite curve value, without clamping or default substitution.</param>
    /// <param name="contribution">Positive normal layer weight.</param>
    private static void AccumulateMorphTarget(ScenePoseState state, int node, int target, float sample,
        float contribution)
    {
        ref var weight = ref state.MorphTargetBlendWeights[node][target];
        ref var destination = ref state.MorphWeights[node][target];
        destination = weight == 0 ? sample : BlendScalar(destination, sample, contribution / (weight + contribution));
        weight += contribution;
    }

    /// <summary>Retains untouched authored matrices and blends each underweight property with its own rest value.</summary>
    /// <param name="document">Source matrices, explicit components and stored linear slots.</param>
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
                {
                    state.LocalMatrices[node] = BlendMatrix(document.Nodes[node].LocalTransform,
                        state.LocalMatrices[node], weights.Matrix);
                }
            }
            else if (document.Nodes[node].LocalLinearTrs is { } linear &&
                     (weights.Translation > 0 || weights.Rotation > 0 || weights.Scale > 0))
            {
                CompleteLinear(state, node, linear, weights);
            }
            else if (weights.Translation > 0 || weights.Rotation > 0 || weights.Scale > 0)
            {
                var original = document.Nodes[node].LocalTrs!.Value;
                var components = state.Components[node];
                if (weights.Translation is > 0 and < 1)
                {
                    components = components with
                    {
                        Translation = BlendVector(original.Translation, components.Translation, weights.Translation)
                    };
                }

                if (weights.Rotation is > 0 and < 1)
                {
                    components = components with
                    {
                        Rotation = BlendRotation(original.Rotation, components.Rotation, weights.Rotation)
                    };
                }

                if (weights.Scale is > 0 and < 1)
                {
                    components = components with
                    {
                        Scale = BlendVector(original.Scale, components.Scale, weights.Scale)
                    };
                }

                state.Components[node] = components;
                state.LocalMatrices[node] = components.ToMatrix();
            }

            if (state.MorphTargetBlendWeights.Length == 0 && weights.Morph is not (> 0 and < 1))
            {
                continue;
            }

            var targets = state.MorphWeights[node];
            var defaults = SceneMorphDefaults.Get(document, node);
            for (var target = 0; target < targets.Length; target++)
            {
                if ((target & 1023) == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                var weight = state.MorphTargetBlendWeights.Length == 0
                    ? weights.Morph
                    : state.MorphTargetBlendWeights[node][target];
                if (weight is > 0 and < 1)
                {
                    targets[target] = BlendScalar(defaults?[target] ?? 0, targets[target], weight);
                }
            }
        }
    }

    /// <summary>Completes a linear-slot node per property; its stored slot is the rotation rest below unit weight.</summary>
    /// <param name="state">The node's mixed components and its unpublished local matrix.</param>
    /// <param name="node">A linear-slot node with a positive translation, rotation or scale weight.</param>
    /// <param name="linear">The node's stored translation, rotation slot and scale.</param>
    /// <param name="weights">The node's summed positive property weights.</param>
    /// <remarks>
    ///     Translation and scale blend with their stored values below unit weight. A total rotation weight of at least
    ///     one composes the mixed quaternion with the TRS arithmetic of an authored node; a smaller positive total
    ///     blends the stored slot toward that rotation's matrix, which stays continuous with the exact rest as the
    ///     weight falls to zero; without rotation weight the stored slot is kept. The component bank retains the mixed
    ///     quaternion, because a partially blended slot is not a rotation.
    /// </remarks>
    private static void CompleteLinear(ScenePoseState state, int node, in SceneLinearTrs linear,
        ScenePoseBlendWeights weights)
    {
        var components = state.Components[node];
        var translation = weights.Translation is > 0 and < 1
            ? BlendVector(linear.Translation, components.Translation, weights.Translation)
            : components.Translation;
        var scale = weights.Scale is > 0 and < 1
            ? BlendVector(linear.Scale, components.Scale, weights.Scale)
            : components.Scale;
        state.Components[node] = components with { Translation = translation, Scale = scale };
        if (weights.Rotation >= 1)
        {
            state.LocalMatrices[node] = new SceneTrs(translation, components.Rotation, scale).ToMatrix();
        }
        else if (weights.Rotation > 0)
        {
            state.LocalMatrices[node] = SceneLinearTrs.Compose(translation,
                BlendLinear(linear.RotationSlot, Matrix4x4.CreateFromQuaternion(components.Rotation), weights.Rotation),
                scale);
        }
        else
        {
            state.LocalMatrices[node] = SceneLinearTrs.Compose(translation, linear.RotationSlot, scale);
        }
    }

    /// <summary>Blends the nine linear elements of a stored slot toward a rotation matrix, keeping a pure linear slot.</summary>
    /// <param name="slot">The stored rotation slot, which is the rotation rest under partial weight.</param>
    /// <param name="rotation">The matrix of the mixed rotation.</param>
    /// <param name="amount">The total rotation weight, inside the open unit interval.</param>
    /// <returns>
    ///     Each linear element blended in double precision and rounded once, with a zero translation row and the fourth
    ///     column (0, 0, 0, 1).
    /// </returns>
    /// <exception cref="ArithmeticException">A blended element is not finite.</exception>
    private static Matrix4x4 BlendLinear(Matrix4x4 slot, Matrix4x4 rotation, double amount)
    {
        return new Matrix4x4(
            BlendScalar(slot.M11, rotation.M11, amount), BlendScalar(slot.M12, rotation.M12, amount),
            BlendScalar(slot.M13, rotation.M13, amount), 0,
            BlendScalar(slot.M21, rotation.M21, amount), BlendScalar(slot.M22, rotation.M22, amount),
            BlendScalar(slot.M23, rotation.M23, amount), 0,
            BlendScalar(slot.M31, rotation.M31, amount), BlendScalar(slot.M32, rotation.M32, amount),
            BlendScalar(slot.M33, rotation.M33, amount), 0,
            0, 0, 0, 1);
    }

    /// <summary>Interpolates finite source components in double precision to avoid intermediate float overflow.</summary>
    /// <param name="first">The preceding average or authored rest component.</param>
    /// <param name="second">The next sample or completed average.</param>
    /// <param name="amount">Normalized contribution in the closed unit interval.</param>
    /// <returns>A finite, representable weighted component.</returns>
    private static float BlendScalar(float first, float second, double amount)
    {
        var result = (float)((1 - amount) * first + amount * second);
        if (!float.IsFinite(result))
        {
            throw new ArithmeticException("Animation mixing produced a non-finite component.");
        }

        return result;
    }

    /// <summary>Mixes three components independently using the same normalized property weight.</summary>
    /// <param name="first">The preceding average or authored rest vector.</param>
    /// <param name="second">The next sample or completed average.</param>
    /// <param name="amount">The normalized contribution.</param>
    /// <returns>The mixed translation or scale.</returns>
    private static Vector3 BlendVector(Vector3 first, Vector3 second, double amount)
    {
        return new Vector3(
            BlendScalar(first.X, second.X, amount), BlendScalar(first.Y, second.Y, amount),
            BlendScalar(first.Z, second.Z, amount));
    }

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
        if (!double.IsFinite(length) || length == 0)
        {
            throw new ArithmeticException("Animation mixing produced an undefined rotation.");
        }

        return new Quaternion((float)(result.X / length), (float)(result.Y / length), (float)(result.Z / length),
            (float)(result.W / length));
    }

    /// <summary>Mixes every matrix element without decomposition, retaining authored shear and source matrix policy.</summary>
    /// <param name="first">The preceding matrix average or exact authored local matrix.</param>
    /// <param name="second">The independently sampled matrix.</param>
    /// <param name="amount">Normalized contribution in the closed unit interval.</param>
    /// <returns>The full affine weighted matrix.</returns>
    private static Matrix4x4 BlendMatrix(Matrix4x4 first, Matrix4x4 second, double amount)
    {
        return new Matrix4x4(
            BlendScalar(first.M11, second.M11, amount), BlendScalar(first.M12, second.M12, amount),
            BlendScalar(first.M13, second.M13, amount), BlendScalar(first.M14, second.M14, amount),
            BlendScalar(first.M21, second.M21, amount), BlendScalar(first.M22, second.M22, amount),
            BlendScalar(first.M23, second.M23, amount), BlendScalar(first.M24, second.M24, amount),
            BlendScalar(first.M31, second.M31, amount), BlendScalar(first.M32, second.M32, amount),
            BlendScalar(first.M33, second.M33, amount), BlendScalar(first.M34, second.M34, amount),
            BlendScalar(first.M41, second.M41, amount), BlendScalar(first.M42, second.M42, amount),
            BlendScalar(first.M43, second.M43, amount), BlendScalar(first.M44, second.M44, amount));
    }
}
