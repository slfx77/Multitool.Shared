// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Retains conditional native local pose-matrix images for one exact direct evaluator and inclusive window.</summary>
/// <remarks>This internal boundary does not derive a proof from finite matrix entries. Its caller must establish
/// every local basis image after native F-Curve evaluation, quaternion normalization, rotation/scale composition,
/// missing-property rest reset and Float32 storage. Point samples and ideal conversion bounds do not meet that
/// premise. Neither this owner nor a propagated destination window authorizes production selection.</remarks>
internal sealed class BlendDirectRigLocalWindow
{
    private BlendDirectRigLocalWindow(BlendDirectRigEvaluator evaluator, int? sourceClip, float startSeconds,
        float stopSeconds, BlendMatrixEnvelope[] matrices)
    {
        Evaluator = evaluator;
        SourceClip = sourceClip;
        StartSeconds = startSeconds;
        StopSeconds = stopSeconds;
        Matrices = Array.AsReadOnly(matrices);
    }

    internal BlendDirectRigEvaluator Evaluator { get; }
    /// <summary>Original clip identity, or null for the unanimated pose rather than clip zero at time zero.</summary>
    internal int? SourceClip { get; }
    internal float StartSeconds { get; }
    internal float StopSeconds { get; }
    internal IReadOnlyList<BlendMatrixEnvelope> Matrices { get; }
    /// <summary>Complete native normalization partitions, or null for the original conditional matrix-only boundary.</summary>
    internal IReadOnlyList<IReadOnlyList<BlendMatrixEnvelope>>? Alternatives { get; private init; }

    /// <summary>Attaches privately copied complete local partitions to this same exact evaluator and time domain.</summary>
    internal BlendDirectRigLocalWindow WithAlternatives(IReadOnlyList<IReadOnlyList<BlendMatrixEnvelope>> alternatives,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(alternatives);
        if (alternatives.Count != Matrices.Count)
        {
            throw new ArgumentException("Local partitions must retain every original joint.", nameof(alternatives));
        }
        var copy = new IReadOnlyList<BlendMatrixEnvelope>[alternatives.Count];
        for (var joint = 0; joint < copy.Length; joint++)
        {
            token.ThrowIfCancellationRequested();
            var images = alternatives[joint];
            if (images.Count is < 1 or > BlendDirectRigLocalAlternatives.MaximumCount)
            {
                throw new ArgumentException("A local partition exceeds its bounded alternative count.", nameof(alternatives));
            }
            foreach (var image in images)
            {
                ValidateMatrix(image, token);
            }
            copy[joint] = Array.AsReadOnly(images.ToArray());
        }
        token.ThrowIfCancellationRequested();
        return new BlendDirectRigLocalWindow(Evaluator, SourceClip, StartSeconds, StopSeconds, Matrices.ToArray())
        {
            Alternatives = Array.AsReadOnly(copy)
        };
    }

    /// <summary>Copies an already established complete native local-matrix image; this is a conditional input boundary.</summary>
    internal static BlendDirectRigLocalWindow FromQualifiedMatrices(BlendDirectRigEvaluator evaluator,
        int sourceClip, float startSeconds, float stopSeconds, IReadOnlyList<BlendMatrixEnvelope> matrices,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(evaluator);
        ArgumentNullException.ThrowIfNull(matrices);
        token.ThrowIfCancellationRequested();
        if ((uint)sourceClip >= (uint)evaluator.Candidate.Actions.Count ||
            !float.IsFinite(startSeconds) || !float.IsFinite(stopSeconds) || startSeconds < 0 ||
            stopSeconds < startSeconds || stopSeconds > evaluator.Candidate.Actions[sourceClip].DurationSeconds)
        {
            throw new ArgumentOutOfRangeException(nameof(sourceClip), "Local images must name a complete original clip window.");
        }
        return new BlendDirectRigLocalWindow(evaluator, sourceClip, startSeconds, stopSeconds,
            CopyMatrices(evaluator, matrices, token));
    }

    /// <summary>Retains a complete qualified image of the copied unanimated bone defaults.</summary>
    internal static BlendDirectRigLocalWindow FromQualifiedRestMatrices(BlendDirectRigEvaluator evaluator,
        IReadOnlyList<BlendMatrixEnvelope> matrices, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(evaluator);
        ArgumentNullException.ThrowIfNull(matrices);
        token.ThrowIfCancellationRequested();
        return new BlendDirectRigLocalWindow(evaluator, null, 0, 0, CopyMatrices(evaluator, matrices, token));
    }

    /// <summary>Copies every original-order native basis image without manufacturing an affine border.</summary>
    private static BlendMatrixEnvelope[] CopyMatrices(BlendDirectRigEvaluator evaluator,
        IReadOnlyList<BlendMatrixEnvelope> matrices, CancellationToken token)
    {
        if (matrices.Count != evaluator.JointCount)
        {
            throw new ArgumentException("Local images must retain every joint in original palette order.", nameof(matrices));
        }
        var copy = new BlendMatrixEnvelope[matrices.Count];
        for (var joint = 0; joint < copy.Length; joint++)
        {
            token.ThrowIfCancellationRequested();
            var matrix = matrices[joint];
            ValidateMatrix(matrix, token);
            copy[joint] = matrix;
        }
        token.ThrowIfCancellationRequested();
        return copy;
    }

    private static void ValidateMatrix(BlendMatrixEnvelope matrix, CancellationToken token)
    {
        BlendArmatureDestinationArithmetic.Validate(matrix, token);
        for (var row = 0; row < 4; row++)
        {
            var lane = matrix.Components[row * 4 + 3];
            var expected = row == 3 ? 1d : 0d;
            if (!lane.Low.Equals(expected) || !lane.High.Equals(expected))
            {
                throw new ArgumentException("Native local pose composition has an exact affine border.", nameof(matrix));
            }
        }
    }
}
