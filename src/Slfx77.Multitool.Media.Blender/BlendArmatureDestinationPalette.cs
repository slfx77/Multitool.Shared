// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Owns conditional Blender armature runtime matrices for one synchronized output window.</summary>
/// <remarks>
///     These are actual pose-channel deformation matrices, not ideal joint-world/inverse-bind products.
///     The caller must establish the input matrix ranges, their shared window, joint identities and inverse
///     evaluation. Finite matrices alone do not establish that upstream evidence. Preparation copies only
///     the palette reference array because matrix envelopes are immutable; no mesh or source lane is copied.
/// </remarks>
internal sealed class BlendArmatureDestinationPalette
{
    internal const int MaximumJoints = 65_536;
    private readonly BlendArmatureSceneBinding? _binding;
    private readonly BlendMatrixEnvelope[] _channels;
    private readonly Action<int>? _chargeWork;
    private readonly BlendArmatureInputPointBounds? _inputPointBounds;
    private readonly bool _modifierContraction;
    private readonly BlendArmatureChannelPointBounds?[]? _pointBounds;
    private readonly BlendNativeHierarchyWindow? _window;
    private SceneGranny2SkinMotion? _motion;
    private bool _motionAttempted;

    /// <summary>Retains a completely validated, privately owned palette array and its object-space factors.</summary>
    [SuppressMessage("Sonar", "S107",
        Justification = "Retains exact phase owners and the independent optional point and modifier contractions.")]
    private BlendArmatureDestinationPalette(BlendMatrixEnvelope[] channels,
        BlendMatrixEnvelope targetToArmature, BlendMatrixEnvelope armatureToTarget,
        BlendArmatureSceneBinding? binding = null, BlendNativeHierarchyWindow? window = null,
        BlendArmatureChannelPointBounds?[]? pointBounds = null, Action<int>? chargeWork = null,
        BlendArmatureInputPointBounds? inputPointBounds = null, bool modifierContraction = false)
    {
        _channels = channels;
        _binding = binding;
        _window = window;
        _pointBounds = pointBounds;
        _chargeWork = chargeWork;
        _inputPointBounds = inputPointBounds;
        _modifierContraction = modifierContraction;
        Channels = Array.AsReadOnly(channels);
        TargetToArmature = targetToArmature;
        ArmatureToTarget = armatureToTarget;
    }

    /// <summary>Actual stored pose-channel chan_mat ranges in exact skin joint order.</summary>
    internal IReadOnlyList<BlendMatrixEnvelope> Channels { get; }

    /// <summary>Actual inverse of ArmatureToTarget as evaluated by Blender's modifier setup.</summary>
    internal BlendMatrixEnvelope TargetToArmature { get; }

    /// <summary>Actual mesh-world inverse multiplied by armature world, including both evaluation errors.</summary>
    internal BlendMatrixEnvelope ArmatureToTarget { get; }

    /// <summary>Whether optional position witnesses are attached; checking this never traverses the joint domain.</summary>
    internal bool HasPositionContractions =>
        _pointBounds is not null || _inputPointBounds is not null || _modifierContraction;

    /// <summary>Conservative retained bytes including every channel envelope even when the caller also retains it.</summary>
    internal long RetainedBytes => 1024L + Channels.Count * 512L +
                                   (_pointBounds is null
                                       ? 0
                                       : Channels.Count * BlendArmatureChannelPointBounds.RetainedBytes) +
                                   (_inputPointBounds is null
                                       ? 0
                                       : BlendArmatureInputPointBounds.RetainedBytes +
                                         _inputPointBounds.AdditionalRetainedBytes +
                                         BlendMatrixInverseWitness.RetainedBytes);

    /// <summary>Associates this immutable palette with its exact prepared binding and inclusive hierarchy window.</summary>
    /// <param name="binding">The owner that evaluated the channel ranges.</param>
    /// <param name="window">The unchanged source/destination window used for that evaluation.</param>
    /// <returns>A constant-size owner sharing the private immutable channel array.</returns>
    /// <remarks>The association retains no copied scene payload. Callers must not accumulate completed windows.</remarks>
    internal BlendArmatureDestinationPalette ForWindow(BlendArmatureSceneBinding binding,
        BlendNativeHierarchyWindow window)
    {
        return new BlendArmatureDestinationPalette(_channels, TargetToArmature, ArmatureToTarget, binding, window);
    }

    /// <summary>Retains optional point witnesses only for the exact privately owned runtime channels.</summary>
    internal BlendArmatureDestinationPalette WithPointBounds(BlendArmatureChannelPointBounds?[] pointBounds,
        Action<int>? chargeWork, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(pointBounds);
        token.ThrowIfCancellationRequested();
        if (pointBounds.Length != _channels.Length)
        {
            throw new ArgumentException("Point witnesses must cover the same original channel domain.",
                nameof(pointBounds));
        }

        for (var joint = 0; joint < pointBounds.Length; joint++)
        {
            token.ThrowIfCancellationRequested();
            if (pointBounds[joint] is { } point && !ReferenceEquals(point.Channel, _channels[joint]))
            {
                throw new ArgumentException("A point witness belongs to its exact original runtime channel.",
                    nameof(pointBounds));
            }
        }

        return new BlendArmatureDestinationPalette(_channels, TargetToArmature, ArmatureToTarget,
            _binding, _window, (BlendArmatureChannelPointBounds?[])pointBounds.Clone(), chargeWork);
    }

    /// <summary>Attaches an input witness only after its measured channels and modifier factors match this exact palette.</summary>
    internal BlendArmatureDestinationPalette WithInputPointBounds(BlendArmatureInputPointBounds proof,
        Action<int>? chargeWork, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(proof);
        proof.RequirePalette(this, token);
        return new BlendArmatureDestinationPalette(_channels, TargetToArmature, ArmatureToTarget,
            _binding, _window, _pointBounds, chargeWork, proof);
    }

    /// <summary>Attaches the shared-coefficient modifier contraction to a palette without the measured input proof.</summary>
    /// <param name="chargeWork">Persistent accounting charged one item before each query with positive groups.</param>
    /// <param name="token">Cancels before publication.</param>
    /// <returns>The same channels, factors, owners and point witnesses with the contraction attached.</returns>
    /// <exception cref="InvalidOperationException">The palette already carries an input or modifier contraction.</exception>
    /// <remarks>Later ForWindow, WithPointBounds and WithInputPointBounds results drop it, as they drop the input proof.</remarks>
    internal BlendArmatureDestinationPalette WithModifierContraction(Action<int>? chargeWork, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (_inputPointBounds is not null || _modifierContraction)
        {
            throw new InvalidOperationException("A Blender palette carries at most one modifier input contraction.");
        }

        return new BlendArmatureDestinationPalette(_channels, TargetToArmature, ArmatureToTarget,
            _binding, _window, _pointBounds, chargeWork, null, true);
    }

    /// <summary>Rebinds completed immutable channels and point factors to this query's work owner.</summary>
    /// <remarks>
    ///     The constant-size wrapper retains no earlier token/observer closure and does not mutate cached
    ///     evidence. Every later point and modifier contraction still charges the current persistent ledger.
    /// </remarks>
    internal BlendArmatureDestinationPalette WithWorkOwner(Action<int> chargeWork, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(chargeWork);
        token.ThrowIfCancellationRequested();
        return new BlendArmatureDestinationPalette(_channels, TargetToArmature, ArmatureToTarget,
            _binding, _window, _pointBounds, chargeWork, _inputPointBounds, _modifierContraction);
    }

    /// <summary>Charges before an optional input contraction; refusal and cancellation never become numerical fallback.</summary>
    /// <param name="position">The emitted stored mesh position.</param>
    /// <param name="groups">The groups of the enclosure that called this method.</param>
    /// <param name="input">That enclosure's armature-space input point.</param>
    /// <param name="images">That enclosure's refined channel image for each group slot.</param>
    /// <param name="destination">The completed original output, narrowed in place.</param>
    /// <param name="diagnostic">The attached contraction's evidence, or null when none ran.</param>
    /// <param name="token">Cancels charging, the contraction and publication.</param>
    [SuppressMessage("Sonar", "S107", Justification =
        "Fixed spans from the calling enclosure keep both input contractions allocation-free.")]
    internal void RefineInputPosition(Vector3 position, ReadOnlySpan<BlendNativeSkinGroup> groups,
        ReadOnlySpan<SceneClockInterval> input, ReadOnlySpan<SceneClockInterval> images,
        Span<SceneClockInterval> destination, out BlendArmatureInputPointDiagnostic? diagnostic,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        diagnostic = null;
        var positiveGroups = BlendArmatureInputPointBounds.PositiveGroupCount(groups);
        if (positiveGroups == 0)
        {
            return;
        }

        if (_inputPointBounds is { } proof)
        {
            _chargeWork?.Invoke(checked(positiveGroups * proof.QueryWorkItems));
            token.ThrowIfCancellationRequested();
            proof.Refine(position, groups, destination, out var completed, token);
            diagnostic = completed;
        }
        else if (_modifierContraction)
        {
            _chargeWork?.Invoke(1);
            token.ThrowIfCancellationRequested();
            BlendArmatureModifierContraction.Refine(position, groups, input, images, ArmatureToTarget, destination,
                out var completed, token);
            diagnostic = completed;
        }
    }

    /// <summary>
    ///     Charges before optional fixed-size contraction; budget and cancellation failures cannot become numerical
    ///     fallbacks.
    /// </summary>
    internal void RefinePoint(int joint, ReadOnlySpan<SceneClockInterval> point,
        Span<SceneClockInterval> destination, CancellationToken token)
    {
        RefinePoint(joint, point, destination, out _, token);
    }

    /// <summary>Retains optional evidence presence and existing scalar stage operands for bounded failure diagnosis.</summary>
    internal void RefinePoint(int joint, ReadOnlySpan<SceneClockInterval> point,
        Span<SceneClockInterval> destination, out BlendArmaturePointDiagnostic diagnostic, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (_pointBounds?[joint] is not { } proof)
        {
            var context = BlendArmaturePointDiagnostic.Start(point, destination);
            token.ThrowIfCancellationRequested();
            diagnostic = context;
            return;
        }

        _chargeWork?.Invoke(proof.QueryWorkItems);
        token.ThrowIfCancellationRequested();
        proof.Refine(point, destination, out diagnostic, token);
    }

    /// <summary>Rejects synthetic, foreign or stale palettes before a source/destination normal comparison.</summary>
    /// <param name="binding">The exact binding required by the comparison.</param>
    /// <param name="window">The exact source/destination window required by the comparison.</param>
    /// <exception cref="ArgumentException">The palette was not produced by this owner for this window.</exception>
    internal void RequireWindow(BlendArmatureSceneBinding binding, BlendNativeHierarchyWindow window)
    {
        if (!ReferenceEquals(_binding, binding) || !ReferenceEquals(_window, window))
        {
            throw new ArgumentException(
                "A normal comparison requires the palette from its exact binding and hierarchy window.");
        }
    }

    /// <summary>Attempts same-output-time residual motion only after the complete original position proof exceeds admission.</summary>
    /// <remarks>
    ///     The optional owner lives inside this one palette/window. No result crosses a native revision.
    ///     Accounting precedes optional arithmetic, so cancellation and persistent work refusal cannot become fallback.
    /// </remarks>
    internal double RefineSameTime(SceneSourcePoseEnclosure source, int skin, ReadOnlySpan<int> indices,
        ReadOnlySpan<byte> bytes, ReadOnlySpan<BlendNativeSkinGroup> groups, Vector3 originalPosition,
        Vector3 writtenPosition, double bound, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (_binding is null || _window is null)
        {
            return bound;
        }

        if (!ReferenceEquals(source, _window.SourcePose) || skin != _binding.StaticBounds.SkinIndex)
        {
            throw new ArgumentException("Same-time motion requires the exact original palette window.");
        }

        _window.MotionOwner?.RequireMotionWindow(_window);
        if (!_motionAttempted)
        {
            var result = _binding.TryPrepareMotion(_window, this, token);
            token.ThrowIfCancellationRequested();
            _motion = result;
            _motionAttempted = true;
        }

        if (_motion is null)
        {
            return bound;
        }

        _chargeWork?.Invoke(checked(3 * (4 + groups.Length)));
        token.ThrowIfCancellationRequested();
        Span<int> joints = stackalloc int[4];
        Span<float> weights = stackalloc float[4];
        for (var group = 0; group < groups.Length; group++)
        {
            joints[group] = groups[group].Joint;
            weights[group] = groups[group].Weight;
        }

        return _motion.RefineBlender(source, skin, indices, bytes, joints[..groups.Length], weights[..groups.Length],
            originalPosition, writtenPosition, bound, token);
    }

    /// <summary>Tries already complete clock covers without constructing or evicting the phase's evidence.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Sonar", "S107",
        Justification =
            "Retains exact source authority and independent current point, weights and output-space inputs.")]
    internal bool TryAdmitClockCells(SceneSourcePoseEnclosure source, int skin, ReadOnlySpan<int> indices,
        ReadOnlySpan<byte> bytes, ReadOnlySpan<BlendNativeSkinGroup> groups, System.Numerics.Vector3 originalPosition,
        System.Numerics.Vector3 writtenPosition, SceneAffineMatrixEnvelope sourceOutput,
        BlendMatrixEnvelope destinationOutput,
        int vertex, double allowance, Span<SceneClockInterval> differences, out double bound,
        out BlendNativePositionDiagnostic diagnostic, CancellationToken token)
    {
        bound = 0;
        diagnostic = default;
        token.ThrowIfCancellationRequested();
        if (_binding is null || _window?.MotionOwner is not { } phase || source.StartSeconds >= source.StopSeconds ||
            groups.IsEmpty)
        {
            return false;
        }

        if (!ReferenceEquals(source, _window.SourcePose) || skin != _binding.StaticBounds.SkinIndex)
        {
            throw new ArgumentException("Clock-cell admission requires the exact original palette window.");
        }

        var cache = phase.BeginClockCellQuery(_window, token);
        try
        {
            return BlendNativeSkinClockCells.TryAdmit(_binding, phase, _window, cache, indices, bytes, groups,
                originalPosition, writtenPosition, sourceOutput, destinationOutput, vertex, allowance, differences,
                out bound, out diagnostic, token);
        }
        finally
        {
            phase.EndClockCellQuery();
        }
    }

    /// <summary>Attempts joint clock-cell error refinement using this exact palette's retained binding and phase.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Sonar", "S107",
        Justification =
            "Preserves the actual vertex, four source slots and existing proof outputs for optional whole-window refinement.")]
    internal double RefineClockCells(SceneSourcePoseEnclosure source, int skin, ReadOnlySpan<int> indices,
        ReadOnlySpan<byte> bytes, ReadOnlySpan<BlendNativeSkinGroup> groups, System.Numerics.Vector3 originalPosition,
        System.Numerics.Vector3 writtenPosition, int vertex, double allowance, double bound,
        Span<SceneClockInterval> differences, ref BlendNativePositionDiagnostic diagnostic, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (_binding is null || _window?.MotionOwner is not { } phase || source.StartSeconds >= source.StopSeconds ||
            groups.IsEmpty)
        {
            return bound;
        }

        if (!ReferenceEquals(source, _window.SourcePose) || skin != _binding.StaticBounds.SkinIndex)
        {
            throw new ArgumentException("Clock-cell refinement requires the exact original palette window.");
        }

        var cache = phase.BeginClockCellQuery(_window, token);
        try
        {
            return BlendNativeSkinClockCells.Refine(_binding, phase, _window, cache, indices, bytes, groups,
                originalPosition, writtenPosition, vertex, allowance, bound, differences, ref diagnostic, token);
        }
        finally
        {
            phase.EndClockCellQuery();
        }
    }

    /// <summary>Copies and validates already established runtime channel and object-space ranges.</summary>
    /// <param name="channels">Actual stored chan_mat ranges; one to 65,536 skin joints.</param>
    /// <param name="targetToArmature">The actual modifier inverse of armatureToTarget, not an algebraic cancellation.</param>
    /// <param name="armatureToTarget">The actual modifier mesh-inverse/armature-world product.</param>
    /// <param name="token">Cancels bounded validation before the owner is published.</param>
    /// <returns>An immutable conditional destination owner, without an upstream palette or source proof.</returns>
    internal static BlendArmatureDestinationPalette FromRuntimeMatrices(
        IReadOnlyList<SceneAffineMatrixEnvelope> channels, SceneAffineMatrixEnvelope targetToArmature,
        SceneAffineMatrixEnvelope armatureToTarget, CancellationToken token)
    {
        return FromRuntimeMatrices(ConvertAffine(channels, token), BlendMatrixEnvelope.FromAffine(targetToArmature),
            BlendMatrixEnvelope.FromAffine(armatureToTarget), token);
    }

    /// <summary>Retains all sixteen actual runtime lanes, including inverse roundoff and explicit singular fallbacks.</summary>
    internal static BlendArmatureDestinationPalette FromRuntimeMatrices(
        IReadOnlyList<BlendMatrixEnvelope> channels, BlendMatrixEnvelope targetToArmature,
        BlendMatrixEnvelope armatureToTarget, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(channels);
        token.ThrowIfCancellationRequested();
        if (channels.Count is < 1 or > MaximumJoints)
        {
            throw new NotSupportedException("A Blender armature palette requires one to 65,536 joints.");
        }

        BlendArmatureDestinationArithmetic.Validate(targetToArmature, token);
        BlendArmatureDestinationArithmetic.Validate(armatureToTarget, token);
        var copy = new BlendMatrixEnvelope[channels.Count];
        for (var joint = 0; joint < copy.Length; joint++)
        {
            token.ThrowIfCancellationRequested();
            var channel = channels[joint];
            BlendArmatureDestinationArithmetic.Validate(channel, token);
            copy[joint] = channel;
        }

        token.ThrowIfCancellationRequested();
        return new BlendArmatureDestinationPalette(copy, targetToArmature, armatureToTarget);
    }

    /// <summary>Composes actual WORLD/REPLACE constraint targets into stored pose and deformation matrices.</summary>
    /// <param name="helperWorlds">Actual evaluated helper target worlds in exact joint order.</param>
    /// <param name="inverseBoneRests">Actual Blender inverses of stored edit-bone arm_mat in the same order.</param>
    /// <param name="armatureWorldInverse">Actual evaluated armature world_to_object; its inversion is independently admitted.</param>
    /// <param name="targetToArmature">Actual modifier target-to-armature inverse range.</param>
    /// <param name="armatureToTarget">Actual modifier armature-to-target product range.</param>
    /// <param name="token">Cancels bounded validation and composition before publication.</param>
    /// <returns>Stored chan_mat bounds conditional on every supplied actual-runtime factor.</returns>
    /// <remarks>
    ///     Blender 5.1.1 constraint.cc copies the WORLD/REPLACE target, then stores pose as inverse-armature
    ///     times target. armature_update.cc stores chan_mat as pose times inverse-rest. Row-vector order
    ///     reverses those products. This does not derive helper placement, edit-bone storage, or any inverse.
    /// </remarks>
    internal static BlendArmatureDestinationPalette FromConstraintTargets(
        IReadOnlyList<SceneAffineMatrixEnvelope> helperWorlds,
        IReadOnlyList<SceneAffineMatrixEnvelope> inverseBoneRests,
        SceneAffineMatrixEnvelope armatureWorldInverse, SceneAffineMatrixEnvelope targetToArmature,
        SceneAffineMatrixEnvelope armatureToTarget, CancellationToken token)
    {
        return FromConstraintTargets(ConvertAffine(helperWorlds, token), ConvertAffine(inverseBoneRests, token),
            BlendMatrixEnvelope.FromAffine(armatureWorldInverse), BlendMatrixEnvelope.FromAffine(targetToArmature),
            BlendMatrixEnvelope.FromAffine(armatureToTarget), token);
    }

    /// <summary>Composes full runtime constraint and inverse matrices without silently normalizing their affine border.</summary>
    internal static BlendArmatureDestinationPalette FromConstraintTargets(
        IReadOnlyList<BlendMatrixEnvelope> helperWorlds, IReadOnlyList<BlendMatrixEnvelope> inverseBoneRests,
        BlendMatrixEnvelope armatureWorldInverse, BlendMatrixEnvelope targetToArmature,
        BlendMatrixEnvelope armatureToTarget, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(helperWorlds);
        ArgumentNullException.ThrowIfNull(inverseBoneRests);
        token.ThrowIfCancellationRequested();
        if (helperWorlds.Count is < 1 or > MaximumJoints || inverseBoneRests.Count != helperWorlds.Count)
        {
            throw new NotSupportedException(
                "Blender constraint targets require matching bounded joint and inverse-rest domains.");
        }

        BlendArmatureDestinationArithmetic.Validate(armatureWorldInverse, token);
        BlendArmatureDestinationArithmetic.Validate(targetToArmature, token);
        BlendArmatureDestinationArithmetic.Validate(armatureToTarget, token);
        var channels = new BlendMatrixEnvelope[helperWorlds.Count];
        for (var joint = 0; joint < channels.Length; joint++)
        {
            token.ThrowIfCancellationRequested();
            BlendArmatureDestinationArithmetic.Validate(helperWorlds[joint], token);
            BlendArmatureDestinationArithmetic.Validate(inverseBoneRests[joint], token);
            var pose = BlendArmatureDestinationArithmetic.Product(helperWorlds[joint], armatureWorldInverse, token);
            channels[joint] = BlendArmatureDestinationArithmetic.Product(inverseBoneRests[joint], pose, token);
        }

        token.ThrowIfCancellationRequested();
        return new BlendArmatureDestinationPalette(channels, targetToArmature, armatureToTarget);
    }

    /// <summary>Adapts a bounded affine input palette to complete runtime lanes without asserting inverse border exactness.</summary>
    private static BlendMatrixEnvelope[] ConvertAffine(IReadOnlyList<SceneAffineMatrixEnvelope> matrices,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(matrices);
        token.ThrowIfCancellationRequested();
        if (matrices.Count is < 1 or > MaximumJoints)
        {
            throw new NotSupportedException("A Blender armature palette requires one to 65,536 joints.");
        }

        var result = new BlendMatrixEnvelope[matrices.Count];
        for (var index = 0; index < result.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            BlendArmatureDestinationArithmetic.Validate(matrices[index], token);
            result[index] = BlendMatrixEnvelope.FromAffine(matrices[index]);
        }

        return result;
    }
}
