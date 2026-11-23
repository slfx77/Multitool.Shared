// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Scalar = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Retains native and emitted transform motion over the same admitted output-time window.</summary>
/// <remarks>
///     This optional comparison follows original source dispatch and actual written helper edges. It does
///     not change source admission, output sampling, conversion tolerances or any destination arithmetic profile.
///     Unqualified clocks, key crossings and unsupported source motion retain the caller's existing range proof.
/// </remarks>
public sealed class SceneGranny2MotionComparison
{
    private readonly bool _blenderWorlds;
    private readonly Action<int> _chargeWork;
    private readonly Dictionary<int, int> _indices;
    private readonly SceneHierarchyOutputTransform? _output;
    private readonly long _retainedBytes;
    private readonly SceneSourcePoseTaylor _source;
    private readonly Scalar[][][] _worlds;
    private long _blenderRetainedBytes;
    private int _remainingWork;

    /// <summary>Owns complete phase arrays and borrows the exact admitted source and output context.</summary>
    private SceneGranny2MotionComparison(SceneSourcePoseTaylor source, Dictionary<int, int> indices,
        Scalar[][][] worlds, SceneHierarchyOutputTransform? output, int remainingWork, Action<int> chargeWork,
        long retainedBytes, bool blenderWorlds)
    {
        _source = source;
        _indices = indices;
        _worlds = worlds;
        _output = output;
        _remainingWork = remainingWork;
        _chargeWork = chargeWork;
        _retainedBytes = retainedBytes;
        _blenderWorlds = blenderWorlds;
    }

    /// <summary>Prepares optional motion only after the original source and written hierarchy proof has succeeded.</summary>
    /// <param name="source">The exact completed native source owner.</param>
    /// <param name="sourceNodes">Original node identities in the destination's compact order.</param>
    /// <param name="destination">The same admitted helper factors and compact parents used by the ordinary proof.</param>
    /// <param name="output">That proof's unchanged linear output context.</param>
    /// <param name="maximumWorkItems">Remaining caller-owned source work allowance.</param>
    /// <param name="chargeWork">Persistent accounting callback; charges survive failed optional attempts.</param>
    /// <param name="cancellationToken">Cancels preparation without publishing partial state.</param>
    /// <returns>Complete same-time motion, or null when optional smooth evidence is unavailable.</returns>
    /// <remarks>
    ///     Storage and traversal are O(nodes + factors + source joints), bounded before allocation.
    ///     Cancellation and resource failures propagate. Only unsupported optional arithmetic falls back.
    /// </remarks>
    public static SceneGranny2MotionComparison? TryCreate(SceneSourcePoseEnclosure source,
        IReadOnlyList<int> sourceNodes, IReadOnlyList<SceneHierarchyDestinationNode> destination,
        SceneHierarchyOutputTransform? output, int maximumWorkItems, Action<int> chargeWork,
        CancellationToken cancellationToken = default)
    {
        return TryCreateCore(source, sourceNodes, destination, output, maximumWorkItems, chargeWork, false,
            cancellationToken);
    }

    /// <summary>Retains the same native source jets with Blender's full sixteen-lane SSE-pair world schedule.</summary>
    /// <param name="source">Exact admitted native source/window.</param>
    /// <param name="sourceNodes">Original node mapping.</param>
    /// <param name="destination">Actual Blender factors and separately admitted matrix-lane motion.</param>
    /// <param name="output">The same output/root owner.</param>
    /// <param name="maximumWorkItems">Unspent existing work allowance.</param>
    /// <param name="chargeWork">Persistent accounting before work.</param>
    /// <param name="cancellationToken">Cancels atomic preparation.</param>
    /// <returns>Optional Blender motion, with no ordinary TRS/GLB execution-profile substitution.</returns>
    public static SceneGranny2MotionComparison? TryCreateBlender(SceneSourcePoseEnclosure source,
        IReadOnlyList<int> sourceNodes, IReadOnlyList<SceneHierarchyDestinationNode> destination,
        SceneHierarchyOutputTransform? output, int maximumWorkItems, Action<int> chargeWork,
        CancellationToken cancellationToken = default)
    {
        return TryCreateCore(source, sourceNodes, destination, output, maximumWorkItems, chargeWork, true,
            cancellationToken);
    }

    /// <summary>Shares native-source admission and memory/work accounting while selecting only destination execution.</summary>
    private static SceneGranny2MotionComparison? TryCreateCore(SceneSourcePoseEnclosure source,
        IReadOnlyList<int> sourceNodes, IReadOnlyList<SceneHierarchyDestinationNode> destination,
        SceneHierarchyOutputTransform? output, int maximumWorkItems, Action<int> chargeWork, bool blenderWorlds,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(sourceNodes);
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(chargeWork);
        cancellationToken.ThrowIfCancellationRequested();
        if (sourceNodes.Count != destination.Count)
        {
            throw new ArgumentException("Motion node maps must have equal length.");
        }

        if (source.StartSeconds >= source.StopSeconds)
        {
            return null;
        }

        var work = sourceNodes.Count * 3L;
        long factors = 0;
        for (var nodeIndex = 0; nodeIndex < destination.Count; nodeIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var node = destination[nodeIndex];
            if (node.Motion is null)
            {
                return null;
            }

            // Three phase compositions and contractions, plus one image-aware rounding pass per actual product.
            work += node.Motion.Count * 6L;
            var products = node.Motion.Count - (node.ParentIndex is null && output is null ? 1 : 0);
            work += products * 3L;
            factors += node.Motion.Count;
            for (var factorIndex = 0; factorIndex < node.Motion.Count; factorIndex++)
            {
                var factor = node.Motion[factorIndex];
                if (BitConverter.SingleToInt32Bits(factor.StartSeconds) !=
                    BitConverter.SingleToInt32Bits(source.StartSeconds) ||
                    BitConverter.SingleToInt32Bits(factor.StopSeconds) !=
                    BitConverter.SingleToInt32Bits(source.StopSeconds))
                {
                    throw new ArgumentException("Factor motion must use the exact source output window.",
                        nameof(destination));
                }
            }
        }

        if (work >= maximumWorkItems || sourceNodes.Count > SceneHierarchyArithmeticCertificate.MaximumNodes)
        {
            throw SceneBoundResourceFailure.Create("Motion comparison exceeds the remaining work allowance.");
        }

        var destinationBytes = 4096 + sourceNodes.Count * (3L * 16 * 56 + 128) + factors * (3L * 16 * 56 + 128);
        // One phase's runtime images and bounded product scratch are temporary, not retained skin state.
        var compositionScratch = 32_768L + sourceNodes.Count * (16L * 16 + 256 + IntPtr.Size);
        long joints = 0;
        foreach (var skin in source.Document.Skins)
        {
            cancellationToken.ThrowIfCancellationRequested();
            joints += skin.JointNodeIndices.Count;
        }

        var sourcePeak = 4096 + (source.Document.Nodes.Count + joints) * 48L * 56 +
                         (source.Document.Skins.Count + 1L) * sizeof(int) +
                         source.Document.Nodes.Count * (32L * 56 + IntPtr.Size + 5) + 65_536;
        if (sourcePeak + destinationBytes + compositionScratch > SceneGranny2AnimationSampling.MaximumWorkingBytes)
        {
            throw SceneBoundResourceFailure.Create("Motion worlds exceed the 128 MiB working allowance.");
        }

        var remaining = maximumWorkItems;

        // Charges shared persistent work before each additional bounded graph stage.
        // <summary>Consumes the local preparation allowance before forwarding the same charge to persistent accounting.</summary>
        // <param name="count">The nonnegative work-item charge required by the next graph stage.</param>
        // <exception cref="NotSupportedException">The charge is negative or exceeds the remaining local allowance.</exception>
        // <remarks>Callback failures propagate unchanged and consumed work is not refunded. Callers own cancellation checks.</remarks>
        void Charge(int count)
        {
            if (count < 0 || count > remaining)
            {
                throw SceneBoundResourceFailure.Create("Motion preparation exhausted its work allowance.");
            }

            remaining -= count;
            chargeWork(count);
        }

        Charge((int)work);
        // Keep caller budget exceptions outside the optional-arithmetic fallback below.
        var native = SceneSourcePoseTaylor.TryCreate(source, remaining, Charge, cancellationToken);
        if (native is null)
        {
            return null;
        }

        try
        {
            var indices = new Dictionary<int, int>(sourceNodes.Count);
            for (var index = 0; index < sourceNodes.Count; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if ((uint)sourceNodes[index] >= (uint)source.Document.Nodes.Count ||
                    !indices.TryAdd(sourceNodes[index], index))
                {
                    throw new ArgumentException("Motion source identities must be distinct valid node indices.",
                        nameof(sourceNodes));
                }
            }

            var worlds = new Scalar[3][][];
            for (var phase = 0; phase < worlds.Length; phase++)
            {
                worlds[phase] = Compose(destination, phase, output, blenderWorlds, cancellationToken);
            }

            cancellationToken.ThrowIfCancellationRequested();
            return new SceneGranny2MotionComparison(native, indices, worlds, output, remaining, chargeWork,
                native.RetainedBytes + destinationBytes, blenderWorlds);
        }
        catch (NotSupportedException failure) when (!SceneBoundResourceFailure.IsResourceFailure(failure))
        {
            return null;
        }
        catch (ArithmeticException)
        {
            return null;
        }
    }

    /// <summary>Prepares the original source palette and actual emitted inverse-bind products once per skin.</summary>
    /// <param name="sourceSkin">Original source skin identity.</param>
    /// <param name="writtenJointNodes">Actual written joint identities.</param>
    /// <param name="writtenInverseBinds">Actual stored destination inverse binds in palette order.</param>
    /// <param name="cancellationToken">Cancels per-joint composition and publication.</param>
    /// <returns>Optional complete palette motion; unavailable finite arithmetic preserves the original proof.</returns>
    public SceneGranny2SkinMotion? TryPrepareSkin(int sourceSkin, IReadOnlyList<int> writtenJointNodes,
        IReadOnlyList<Matrix4x4> writtenInverseBinds, CancellationToken cancellationToken = default)
    {
        return TryPrepareSkinCore(sourceSkin, writtenJointNodes, writtenInverseBinds, null, cancellationToken);
    }

    /// <summary>Attaches optional runtime contractions to the exact original admitted palette before influence preparation.</summary>
    /// <param name="sourceSkin">Original skin identity within the retained source owner.</param>
    /// <param name="writtenJointNodes">Actual written joints in unchanged source palette order.</param>
    /// <param name="writtenInverseBinds">The actual stored binds used to prepare the supplied palette.</param>
    /// <param name="admittedPalette">The complete original source/destination palette for this same window and output context.</param>
    /// <param name="cancellationToken">Cancels preparation, contraction and attachment.</param>
    /// <returns>Completed same-time motion or null when optional arithmetic is unavailable.</returns>
    /// <exception cref="ArgumentException">The palette does not retain these exact source ranges or output context.</exception>
    /// <exception cref="InvalidOperationException">Runtime images were already attached or influence preparation began.</exception>
    /// <remarks>
    ///     The caller retains the original destination hierarchy and inverse-bind correspondence. Source
    ///     image identities and output are checked here; all original joint evidence remains unchanged. Extra images
    ///     and work are charged against the same existing motion allowance before any allocation or arithmetic.
    /// </remarks>
    public SceneGranny2SkinMotion? TryPrepareSkin(int sourceSkin, IReadOnlyList<int> writtenJointNodes,
        IReadOnlyList<Matrix4x4> writtenInverseBinds, SceneSkinPositionPalette admittedPalette,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(admittedPalette);
        return TryPrepareSkinCore(sourceSkin, writtenJointNodes, writtenInverseBinds, admittedPalette,
            cancellationToken);
    }

    /// <summary>Shares original palette preparation while optionally retaining atomic same-owner runtime contractions.</summary>
    private SceneGranny2SkinMotion? TryPrepareSkinCore(int sourceSkin, IReadOnlyList<int> writtenJointNodes,
        IReadOnlyList<Matrix4x4> writtenInverseBinds, SceneSkinPositionPalette? admittedPalette,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(writtenJointNodes);
        ArgumentNullException.ThrowIfNull(writtenInverseBinds);
        cancellationToken.ThrowIfCancellationRequested();
        if (_blenderWorlds)
        {
            throw new InvalidOperationException(
                "Blender motion requires its actual constraint and modifier preparation.");
        }

        if ((uint)sourceSkin >= (uint)_source.Source.Document.Skins.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(sourceSkin));
        }

        var definition = _source.Source.Document.Skins[sourceSkin];
        if (writtenJointNodes.Count != definition.JointNodeIndices.Count ||
            writtenInverseBinds.Count != writtenJointNodes.Count)
        {
            throw new ArgumentException("Source and destination motion palettes must retain every joint slot.");
        }

        if (writtenJointNodes.Count > SceneSkinPositionCertificate.MaximumJoints)
        {
            throw SceneBoundResourceFailure.Create("Motion palette exceeds the existing joint budget.");
        }

        if (admittedPalette is not null)
        {
            if (admittedPalette.JointCount != writtenJointNodes.Count ||
                !ReferenceEquals(admittedPalette.Output, _output))
            {
                throw new ArgumentException(
                    "Runtime contractions require the same complete palette and output context.",
                    nameof(admittedPalette));
            }

            for (var joint = 0; joint < admittedPalette.JointCount; joint++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!ReferenceEquals(admittedPalette.Joint(joint).SourceRuntime,
                        _source.Source.SkinMatrices[sourceSkin][joint]))
                {
                    throw new ArgumentException(
                        "Runtime contractions require the exact source window's original palette images.",
                        nameof(admittedPalette));
                }
            }
        }

        // Two retained copied envelopes, wrappers and array slots fit within 1,024 bytes per joint.
        var imageBytesPerJoint = admittedPalette is null ? 0 : 1024;
        if (_retainedBytes + writtenJointNodes.Count * (6L * 16 * 56 + imageBytesPerJoint) + 8192 >
            SceneGranny2AnimationSampling.MaximumWorkingBytes)
        {
            throw SceneBoundResourceFailure.Create("Motion palettes exceed the 128 MiB working allowance.");
        }

        // Three phase compositions, two completed images and six error contractions per admitted joint.
        var work = checked(writtenJointNodes.Count * (admittedPalette is null ? 3 : 11));
        if (work > _remainingWork)
        {
            throw SceneBoundResourceFailure.Create("Motion palette preparation exhausted its work allowance.");
        }

        _remainingWork -= work;
        _chargeWork(work);
        try
        {
            var original = new Scalar[3][];
            var written = new Scalar[3][];
            for (var phase = 0; phase < 3; phase++)
            {
                original[phase] = new Scalar[checked(writtenJointNodes.Count * 16)];
                written[phase] = new Scalar[original[phase].Length];
                for (var joint = 0; joint < writtenJointNodes.Count; joint++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (writtenJointNodes[joint] != definition.JointNodeIndices[joint] ||
                        !_indices.TryGetValue(writtenJointNodes[joint], out var index))
                    {
                        throw new ArgumentException("Written joint motion does not match its original node identity.");
                    }

                    _source.Skin(sourceSkin, joint, phase).CopyTo(original[phase].AsSpan(joint * 16, 16));
                    var bind = SceneHierarchyArithmetic.Nodes(
                        SceneAffineMatrixEnvelope.FromMatrix(writtenInverseBinds[joint]));
                    var result = SceneHierarchyArithmetic.FloatProduct(bind, _worlds[phase][index]);
                    result.CopyTo(written[phase], joint * 16);
                }
            }

            cancellationToken.ThrowIfCancellationRequested();
            var motion = new SceneGranny2SkinMotion(_source.Source, original, written, _output, admittedPalette,
                cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            admittedPalette?.AttachMotion(motion);
            return motion;
        }
        catch (NotSupportedException failure) when (!SceneBoundResourceFailure.IsResourceFailure(failure))
        {
            return null;
        }
        catch (ArithmeticException)
        {
            return null;
        }
    }

    /// <summary>Prepares the actual Blender helper, constraint and modifier factors for the same native source window.</summary>
    /// <param name="sourceSkin">The original skin identity.</param>
    /// <param name="jointNodes">Original palette-ordered joint nodes.</param>
    /// <param name="helpers">Full sixteen-lane stored helper parent inverses.</param>
    /// <param name="inverseRests">Full stored inverse bone-rest matrices.</param>
    /// <param name="armatureWorldInverse">The independently evaluated static armature-world inverse.</param>
    /// <param name="targetToArmature">Actual modifier input transform.</param>
    /// <param name="armatureToTarget">Actual modifier output transform.</param>
    /// <param name="meshWorld">Actual final mesh-object world.</param>
    /// <param name="token">Cancels bounded preparation and publication.</param>
    /// <returns>A same-time Blender position witness, or null when optional finite arithmetic is unavailable.</returns>
    /// <remarks>
    ///     Static inverses are supplied by their existing qualified owner, never recomputed or canceled.
    ///     Products retain all sixteen lanes and the Blender SSE pair schedule. This does not qualify normals.
    /// </remarks>
    public SceneGranny2SkinMotion? TryPrepareBlenderSkin(int sourceSkin, IReadOnlyList<int> jointNodes,
        IReadOnlyList<IReadOnlyList<SceneClockInterval>> helpers,
        IReadOnlyList<IReadOnlyList<SceneClockInterval>> inverseRests,
        IReadOnlyList<SceneClockInterval> armatureWorldInverse, IReadOnlyList<SceneClockInterval> targetToArmature,
        IReadOnlyList<SceneClockInterval> armatureToTarget, IReadOnlyList<SceneClockInterval> meshWorld,
        CancellationToken token = default)
    {
        return TryPrepareBlenderSkinCore(sourceSkin, jointNodes, helpers, inverseRests, armatureWorldInverse,
            targetToArmature, armatureToTarget, meshWorld, null, token);
    }

    /// <summary>Contracts only the trusted Blender owner's already completed channels for this exact source and output.</summary>
    /// <param name="source">The exact completed source pose retained by this comparison.</param>
    /// <param name="output">Its exact unchanged output-root owner.</param>
    /// <param name="sourceSkin">Original skin identity within the source document.</param>
    /// <param name="jointNodes">Complete original palette order.</param>
    /// <param name="helpers">Actual stored helper inverses in that order.</param>
    /// <param name="inverseRests">Independently admitted complete inverse-rest images.</param>
    /// <param name="armatureWorldInverse">Actual static armature-world inverse.</param>
    /// <param name="targetToArmature">Actual modifier input transform.</param>
    /// <param name="armatureToTarget">Actual modifier output transform.</param>
    /// <param name="meshWorld">Actual final mesh-object world transform.</param>
    /// <param name="runtimeChannels">Completed full-window sixteen-lane channels from the matching Blender palette.</param>
    /// <param name="token">Cancels validation, charged preparation and publication.</param>
    /// <returns>A complete optional motion owner, or null when its finite arithmetic is unavailable.</returns>
    /// <remarks>
    ///     The Blender binding must first verify its palette's window, native revision, joint order, static
    ///     factors and scale. This internal boundary deliberately does not allow public callers to supply arbitrary
    ///     component images. Every channel covers the whole window, including both endpoint phases; no runtime
    ///     evaluation is repeated, and no reference, derivative, arithmetic profile or output transform is replaced.
    /// </remarks>
    internal SceneGranny2SkinMotion? TryPrepareBlenderSkin(SceneSourcePoseEnclosure source,
        SceneHierarchyOutputTransform? output, int sourceSkin, IReadOnlyList<int> jointNodes,
        IReadOnlyList<IReadOnlyList<SceneClockInterval>> helpers,
        IReadOnlyList<IReadOnlyList<SceneClockInterval>> inverseRests,
        IReadOnlyList<SceneClockInterval> armatureWorldInverse, IReadOnlyList<SceneClockInterval> targetToArmature,
        IReadOnlyList<SceneClockInterval> armatureToTarget, IReadOnlyList<SceneClockInterval> meshWorld,
        IReadOnlyList<IReadOnlyList<SceneClockInterval>> runtimeChannels, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(runtimeChannels);
        if (!ReferenceEquals(source, _source.Source) || !ReferenceEquals(output, _output))
        {
            throw new ArgumentException("Blender runtime channels require the exact motion source and output owners.");
        }

        return TryPrepareBlenderSkinCore(sourceSkin, jointNodes, helpers, inverseRests, armatureWorldInverse,
            targetToArmature, armatureToTarget, meshWorld, runtimeChannels, token);
    }

    /// <summary>Prepares all three palette phases and reduces their execution errors with matching whole-window images.</summary>
    private SceneGranny2SkinMotion? TryPrepareBlenderSkinCore(int sourceSkin, IReadOnlyList<int> jointNodes,
        IReadOnlyList<IReadOnlyList<SceneClockInterval>> helpers,
        IReadOnlyList<IReadOnlyList<SceneClockInterval>> inverseRests,
        IReadOnlyList<SceneClockInterval> armatureWorldInverse, IReadOnlyList<SceneClockInterval> targetToArmature,
        IReadOnlyList<SceneClockInterval> armatureToTarget, IReadOnlyList<SceneClockInterval> meshWorld,
        IReadOnlyList<IReadOnlyList<SceneClockInterval>>? runtimeChannels, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(jointNodes);
        ArgumentNullException.ThrowIfNull(helpers);
        ArgumentNullException.ThrowIfNull(inverseRests);
        token.ThrowIfCancellationRequested();
        if (!_blenderWorlds)
        {
            throw new InvalidOperationException("Blender skin motion requires Blender world composition.");
        }

        if ((uint)sourceSkin >= (uint)_source.Source.Document.Skins.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(sourceSkin));
        }

        var definition = _source.Source.Document.Skins[sourceSkin];
        if (jointNodes.Count != definition.JointNodeIndices.Count || helpers.Count != jointNodes.Count ||
            inverseRests.Count != jointNodes.Count ||
            (runtimeChannels is not null && runtimeChannels.Count != jointNodes.Count))
        {
            throw new ArgumentException("Blender motion must retain the complete original palette domain.");
        }

        var bytes = checked(32_768L + jointNodes.Count * (6L * 16 * 56 + 512));
        if (_retainedBytes + _blenderRetainedBytes + bytes > SceneGranny2AnimationSampling.MaximumWorkingBytes)
        {
            throw SceneBoundResourceFailure.Create("Blender motion palettes exceed the working allowance.");
        }

        // Three source-image contractions, plus three completed channel contractions when available.
        var work = checked(1 + jointNodes.Count * (runtimeChannels is null ? 19 : 22));
        if (work > _remainingWork)
        {
            throw SceneBoundResourceFailure.Create("Blender motion palettes exceed the remaining work allowance.");
        }

        _remainingWork -= work;
        _chargeWork(work);
        token.ThrowIfCancellationRequested();
        if (runtimeChannels is not null)
        {
            foreach (var channel in runtimeChannels)
            {
                token.ThrowIfCancellationRequested();
                if (channel is null || channel.Count != 16)
                {
                    throw new ArgumentException("Blender runtime channels require all sixteen stored lanes.",
                        nameof(runtimeChannels));
                }
            }
        }

        try
        {
            var inverseWorld = SceneGranny2SkinMotion.BlenderConstant(armatureWorldInverse);
            var identity = SceneHierarchyArithmetic.Identity();
            var original = new Scalar[3][];
            var written = new Scalar[3][];
            for (var phase = 0; phase < 3; phase++)
            {
                original[phase] = new Scalar[checked(jointNodes.Count * 16)];
                written[phase] = new Scalar[original[phase].Length];
                for (var joint = 0; joint < jointNodes.Count; joint++)
                {
                    token.ThrowIfCancellationRequested();
                    if (jointNodes[joint] != definition.JointNodeIndices[joint] ||
                        !_indices.TryGetValue(jointNodes[joint], out var index))
                    {
                        throw new ArgumentException(
                            "Blender motion joints must retain their original source identities.");
                    }

                    _source.Skin(sourceSkin, joint, phase).CopyTo(original[phase].AsSpan(joint * 16, 16));
                    SceneMotionRuntimeImages.ContractErrors(original[phase].AsSpan(joint * 16, 16),
                        _source.Source.SkinMatrices[sourceSkin][joint], token);
                    var helper = SceneGranny2SkinMotion.BlenderConstant(helpers[joint]);
                    var rest = SceneGranny2SkinMotion.BlenderConstant(inverseRests[joint]);
                    // ChildWorld = Identity * (helperParentInverse * original destination world).
                    var child = SceneGranny2SkinMotion.BlenderProduct(identity,
                        SceneGranny2SkinMotion.BlenderProduct(helper, _worlds[phase][index], token), token);
                    var pose = SceneGranny2SkinMotion.BlenderProduct(child, inverseWorld, token);
                    SceneGranny2SkinMotion.BlenderProduct(rest, pose, token).CopyTo(written[phase], joint * 16);
                    if (runtimeChannels is not null)
                    {
                        SceneMotionRuntimeImages.ContractErrors(written[phase].AsSpan(joint * 16, 16),
                            runtimeChannels[joint], token);
                    }
                }
            }

            var result = new SceneGranny2SkinMotion(_source.Source, sourceSkin, original, written, _output,
                targetToArmature, armatureToTarget, meshWorld, token);
            token.ThrowIfCancellationRequested();
            _blenderRetainedBytes += bytes;
            return result;
        }
        catch (NotSupportedException failure) when (!SceneBoundResourceFailure.IsResourceFailure(failure))
        {
            return null;
        }
        catch (ArithmeticException)
        {
            return null;
        }
    }

    /// <summary>Propagates completed runtime images beside the original hierarchy, including the actual output root once.</summary>
    /// <param name="nodes">Matching admitted factor images and motion owners in child-to-parent factor order.</param>
    /// <param name="phase">The full output-time window or one of its endpoints.</param>
    /// <param name="output">The separately admitted coordinate root, outside the local factor images.</param>
    /// <param name="blenderWorlds">
    ///     Uses full sixteen-lane Blender SSE-pair products instead of the ordinary destination
    ///     profile.
    /// </param>
    /// <param name="token">Cancels traversal, per-factor contraction and composition.</param>
    /// <returns>Complete world graphs retaining the original ideal values and derivatives.</returns>
    /// <remarks>
    ///     One phase-local image array preserves operand bounds for child products. It is retired before
    ///     composing the next phase; the returned scalar graphs retain all inherited and newly introduced errors.
    /// </remarks>
    private static Scalar[][] Compose(IReadOnlyList<SceneHierarchyDestinationNode> nodes, int phase,
        SceneHierarchyOutputTransform? output, bool blenderWorlds, CancellationToken token)
    {
        var worlds = new Scalar[nodes.Count][];
        var runtimeWorlds = new SceneAffineMatrixEnvelope[nodes.Count];
        var state = new byte[nodes.Count];
        var path = new int[nodes.Count];
        for (var start = 0; start < nodes.Count; start++)
        {
            token.ThrowIfCancellationRequested();
            if (state[start] == 2)
            {
                continue;
            }

            var count = 0;
            int? current = start;
            while (current is { } index && state[index] != 2)
            {
                token.ThrowIfCancellationRequested();
                if (state[index] == 1)
                {
                    throw new ArgumentException("Motion destination parents contain a cycle.", nameof(nodes));
                }

                state[index] = 1;
                path[count++] = index;
                current = nodes[index].ParentIndex;
                if (current is { } parent && (uint)parent >= (uint)nodes.Count)
                {
                    throw new ArgumentException("A motion destination parent is invalid.", nameof(nodes));
                }
            }

            while (count > 0)
            {
                token.ThrowIfCancellationRequested();
                var index = path[--count];
                var node = nodes[index];
                Scalar[]? result = null;
                SceneAffineMatrixEnvelope? runtime = null;
                if (node.ParentIndex is { } parent)
                {
                    result = worlds[parent];
                    if (!blenderWorlds)
                    {
                        runtime = runtimeWorlds[parent];
                    }
                }
                else if (output is not null)
                {
                    result = SceneHierarchyArithmetic.Nodes(output.ActualDestinationRoot);
                    runtime = output.ActualDestinationRoot;
                }

                for (var factor = node.Motion!.Count - 1; factor >= 0; factor--)
                {
                    var local = node.Motion[factor].Phase(phase).ToArray();
                    var localRuntime = node.DestinationFactors[factor];
                    // The factor image belongs to its own admitted profile in either mode. It never
                    // licenses substituting ordinary affine composition for Blender's computed lanes.
                    SceneMotionRuntimeImages.ContractErrors(local, localRuntime, token);
                    if (result is null)
                    {
                        result = local;
                        if (!blenderWorlds)
                        {
                            runtime = SceneHierarchyArithmetic.RuntimeEnvelope(local, localRuntime);
                        }
                    }
                    else if (blenderWorlds)
                    {
                        result = SceneGranny2SkinMotion.BlenderProduct(local, result, token);
                    }
                    else
                    {
                        result = SceneHierarchyArithmetic.FloatProduct(local, result, localRuntime, runtime!,
                            out runtime);
                    }
                }

                worlds[index] = result!;
                if (!blenderWorlds)
                {
                    runtimeWorlds[index] = runtime!;
                }

                state[index] = 2;
            }
        }

        return worlds;
    }
}
