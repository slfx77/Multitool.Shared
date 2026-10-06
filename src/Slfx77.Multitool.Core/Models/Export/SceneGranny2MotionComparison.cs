// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Scalar = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Retains native and emitted transform motion over the same admitted output-time window.</summary>
/// <remarks>This optional comparison follows original source dispatch and actual written helper edges. It does
/// not change source admission, output sampling, conversion tolerances or any destination arithmetic profile.
/// Unqualified clocks, key crossings and unsupported source motion retain the caller's existing range proof.</remarks>
public sealed class SceneGranny2MotionComparison
{
    private readonly SceneSourcePoseTaylor _source;
    private readonly Dictionary<int, int> _indices;
    private readonly Scalar[][][] _worlds;
    private readonly SceneHierarchyOutputTransform? _output;
    private readonly Action<int> _chargeWork;
    private readonly long _retainedBytes;
    private int _remainingWork;

    /// <summary>Owns complete phase arrays and borrows the exact admitted source and output context.</summary>
    private SceneGranny2MotionComparison(SceneSourcePoseTaylor source, Dictionary<int, int> indices,
        Scalar[][][] worlds, SceneHierarchyOutputTransform? output, int remainingWork, Action<int> chargeWork,
        long retainedBytes)
    {
        _source = source;
        _indices = indices;
        _worlds = worlds;
        _output = output;
        _remainingWork = remainingWork;
        _chargeWork = chargeWork;
        _retainedBytes = retainedBytes;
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
    /// <remarks>Storage and traversal are O(nodes + factors + source joints), bounded before allocation.
    /// Cancellation and resource failures propagate. Only unsupported optional arithmetic falls back.</remarks>
    public static SceneGranny2MotionComparison? TryCreate(SceneSourcePoseEnclosure source,
        IReadOnlyList<int> sourceNodes, IReadOnlyList<SceneHierarchyDestinationNode> destination,
        SceneHierarchyOutputTransform? output, int maximumWorkItems, Action<int> chargeWork,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(sourceNodes);
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(chargeWork);
        cancellationToken.ThrowIfCancellationRequested();
        if (sourceNodes.Count != destination.Count) throw new ArgumentException("Motion node maps must have equal length.");
        if (source.StartSeconds >= source.StopSeconds) return null;
        long work = sourceNodes.Count * 3L;
        long factors = 0;
        for (var nodeIndex = 0; nodeIndex < destination.Count; nodeIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var node = destination[nodeIndex];
            if (node.Motion is null) return null;
            // Three phase compositions and contractions, plus one image-aware rounding pass per actual product.
            work += node.Motion.Count * 6L;
            var products = node.Motion.Count - (node.ParentIndex is null && output is null ? 1 : 0);
            work += products * 3L;
            factors += node.Motion.Count;
            for (var factorIndex = 0; factorIndex < node.Motion.Count; factorIndex++)
            {
                var factor = node.Motion[factorIndex];
                if (BitConverter.SingleToInt32Bits(factor.StartSeconds) != BitConverter.SingleToInt32Bits(source.StartSeconds) ||
                    BitConverter.SingleToInt32Bits(factor.StopSeconds) != BitConverter.SingleToInt32Bits(source.StopSeconds))
                    throw new ArgumentException("Factor motion must use the exact source output window.", nameof(destination));
            }
        }
        if (work >= maximumWorkItems || sourceNodes.Count > SceneHierarchyArithmeticCertificate.MaximumNodes)
            throw SceneBoundResourceFailure.Create("Motion comparison exceeds the remaining work allowance.");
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
            (source.Document.Skins.Count + 1L) * sizeof(int) + source.Document.Nodes.Count * (32L * 56 + IntPtr.Size + 5) + 65_536;
        if (sourcePeak + destinationBytes + compositionScratch > SceneGranny2AnimationSampling.MaximumWorkingBytes)
            throw SceneBoundResourceFailure.Create("Motion worlds exceed the 128 MiB working allowance.");
        var remaining = maximumWorkItems;

        // Charges shared persistent work before each additional bounded graph stage.
        void Charge(int count)
        {
            if (count < 0 || count > remaining) throw SceneBoundResourceFailure.Create("Motion preparation exhausted its work allowance.");
            remaining -= count;
            chargeWork(count);
        }

        Charge((int)work);
        // Keep caller budget exceptions outside the optional-arithmetic fallback below.
        var native = SceneSourcePoseTaylor.TryCreate(source, remaining, Charge, cancellationToken);
        if (native is null) return null;
        try
        {
            var indices = new Dictionary<int, int>(sourceNodes.Count);
            for (var index = 0; index < sourceNodes.Count; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if ((uint)sourceNodes[index] >= (uint)source.Document.Nodes.Count || !indices.TryAdd(sourceNodes[index], index))
                    throw new ArgumentException("Motion source identities must be distinct valid node indices.", nameof(sourceNodes));
            }
            var worlds = new Scalar[3][][];
            for (var phase = 0; phase < worlds.Length; phase++)
                worlds[phase] = Compose(destination, phase, output, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            return new SceneGranny2MotionComparison(native, indices, worlds, output, remaining, chargeWork,
                native.RetainedBytes + destinationBytes);
        }
        catch (NotSupportedException failure) when (!SceneBoundResourceFailure.IsResourceFailure(failure)) { return null; }
        catch (ArithmeticException) { return null; }
    }

    /// <summary>Prepares the original source palette and actual emitted inverse-bind products once per skin.</summary>
    /// <param name="sourceSkin">Original source skin identity.</param><param name="writtenJointNodes">Actual written joint identities.</param>
    /// <param name="writtenInverseBinds">Actual stored destination inverse binds in palette order.</param>
    /// <param name="cancellationToken">Cancels per-joint composition and publication.</param>
    /// <returns>Optional complete palette motion; unavailable finite arithmetic preserves the original proof.</returns>
    public SceneGranny2SkinMotion? TryPrepareSkin(int sourceSkin, IReadOnlyList<int> writtenJointNodes,
        IReadOnlyList<Matrix4x4> writtenInverseBinds, CancellationToken cancellationToken = default)
        => TryPrepareSkinCore(sourceSkin, writtenJointNodes, writtenInverseBinds, null, cancellationToken);

    /// <summary>Attaches optional runtime contractions to the exact original admitted palette before influence preparation.</summary>
    /// <param name="sourceSkin">Original skin identity within the retained source owner.</param>
    /// <param name="writtenJointNodes">Actual written joints in unchanged source palette order.</param>
    /// <param name="writtenInverseBinds">The actual stored binds used to prepare the supplied palette.</param>
    /// <param name="admittedPalette">The complete original source/destination palette for this same window and output context.</param>
    /// <param name="cancellationToken">Cancels preparation, contraction and attachment.</param>
    /// <returns>Completed same-time motion or null when optional arithmetic is unavailable.</returns>
    /// <exception cref="ArgumentException">The palette does not retain these exact source ranges or output context.</exception>
    /// <exception cref="InvalidOperationException">Runtime images were already attached or influence preparation began.</exception>
    /// <remarks>The caller retains the original destination hierarchy and inverse-bind correspondence. Source
    /// image identities and output are checked here; all original joint evidence remains unchanged. Extra images
    /// and work are charged against the same existing motion allowance before any allocation or arithmetic.</remarks>
    public SceneGranny2SkinMotion? TryPrepareSkin(int sourceSkin, IReadOnlyList<int> writtenJointNodes,
        IReadOnlyList<Matrix4x4> writtenInverseBinds, SceneSkinPositionPalette admittedPalette,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(admittedPalette);
        return TryPrepareSkinCore(sourceSkin, writtenJointNodes, writtenInverseBinds, admittedPalette, cancellationToken);
    }

    /// <summary>Shares original palette preparation while optionally retaining atomic same-owner runtime contractions.</summary>
    private SceneGranny2SkinMotion? TryPrepareSkinCore(int sourceSkin, IReadOnlyList<int> writtenJointNodes,
        IReadOnlyList<Matrix4x4> writtenInverseBinds, SceneSkinPositionPalette? admittedPalette, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(writtenJointNodes);
        ArgumentNullException.ThrowIfNull(writtenInverseBinds);
        cancellationToken.ThrowIfCancellationRequested();
        if ((uint)sourceSkin >= (uint)_source.Source.Document.Skins.Count) throw new ArgumentOutOfRangeException(nameof(sourceSkin));
        var definition = _source.Source.Document.Skins[sourceSkin];
        if (writtenJointNodes.Count != definition.JointNodeIndices.Count || writtenInverseBinds.Count != writtenJointNodes.Count)
            throw new ArgumentException("Source and destination motion palettes must retain every joint slot.");
        if (writtenJointNodes.Count > SceneSkinPositionCertificate.MaximumJoints)
            throw SceneBoundResourceFailure.Create("Motion palette exceeds the existing joint budget.");
        if (admittedPalette is not null)
        {
            if (admittedPalette.JointCount != writtenJointNodes.Count || !ReferenceEquals(admittedPalette.Output, _output))
                throw new ArgumentException("Runtime contractions require the same complete palette and output context.", nameof(admittedPalette));
            for (var joint = 0; joint < admittedPalette.JointCount; joint++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!ReferenceEquals(admittedPalette.Joint(joint).SourceRuntime, _source.Source.SkinMatrices[sourceSkin][joint]))
                    throw new ArgumentException("Runtime contractions require the exact source window's original palette images.", nameof(admittedPalette));
            }
        }
        // Two retained copied envelopes, wrappers and array slots fit within 1,024 bytes per joint.
        var imageBytesPerJoint = admittedPalette is null ? 0 : 1024;
        if (_retainedBytes + writtenJointNodes.Count * (6L * 16 * 56 + imageBytesPerJoint) + 8192 > SceneGranny2AnimationSampling.MaximumWorkingBytes)
            throw SceneBoundResourceFailure.Create("Motion palettes exceed the 128 MiB working allowance.");
        // Three phase compositions, two completed images and six error contractions per admitted joint.
        var work = checked(writtenJointNodes.Count * (admittedPalette is null ? 3 : 11));
        if (work > _remainingWork) throw SceneBoundResourceFailure.Create("Motion palette preparation exhausted its work allowance.");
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
                        throw new ArgumentException("Written joint motion does not match its original node identity.");
                    _source.Skin(sourceSkin, joint, phase).CopyTo(original[phase].AsSpan(joint * 16, 16));
                    var bind = SceneHierarchyArithmetic.Nodes(SceneAffineMatrixEnvelope.FromMatrix(writtenInverseBinds[joint]));
                    var result = SceneHierarchyArithmetic.FloatProduct(bind, _worlds[phase][index]);
                    result.CopyTo(written[phase], joint * 16);
                }
            }
            cancellationToken.ThrowIfCancellationRequested();
            var motion = new SceneGranny2SkinMotion(_source.Source, original, written, _output, admittedPalette, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            admittedPalette?.AttachMotion(motion);
            return motion;
        }
        catch (NotSupportedException failure) when (!SceneBoundResourceFailure.IsResourceFailure(failure)) { return null; }
        catch (ArithmeticException) { return null; }
    }

    /// <summary>Propagates completed runtime images beside the original hierarchy, including the actual output root once.</summary>
    /// <param name="nodes">Matching admitted factor images and motion owners in child-to-parent factor order.</param>
    /// <param name="phase">The full output-time window or one of its endpoints.</param>
    /// <param name="output">The separately admitted coordinate root, outside the local factor images.</param>
    /// <param name="token">Cancels traversal, per-factor contraction and composition.</param>
    /// <returns>Complete world graphs retaining the original ideal values and derivatives.</returns>
    /// <remarks>One phase-local image array preserves operand bounds for child products. It is retired before
    /// composing the next phase; the returned scalar graphs retain all inherited and newly introduced errors.</remarks>
    private static Scalar[][] Compose(IReadOnlyList<SceneHierarchyDestinationNode> nodes, int phase,
        SceneHierarchyOutputTransform? output, CancellationToken token)
    {
        var worlds = new Scalar[nodes.Count][];
        var runtimeWorlds = new SceneAffineMatrixEnvelope[nodes.Count];
        var state = new byte[nodes.Count];
        var path = new int[nodes.Count];
        for (var start = 0; start < nodes.Count; start++)
        {
            token.ThrowIfCancellationRequested();
            if (state[start] == 2) continue;
            var count = 0;
            int? current = start;
            while (current is { } index && state[index] != 2)
            {
                token.ThrowIfCancellationRequested();
                if (state[index] == 1) throw new ArgumentException("Motion destination parents contain a cycle.", nameof(nodes));
                state[index] = 1;
                path[count++] = index;
                current = nodes[index].ParentIndex;
                if (current is { } parent && (uint)parent >= (uint)nodes.Count)
                    throw new ArgumentException("A motion destination parent is invalid.", nameof(nodes));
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
                    runtime = runtimeWorlds[parent];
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
                    SceneMotionRuntimeImages.ContractErrors(local, localRuntime, token);
                    if (result is null)
                    {
                        result = local;
                        runtime = SceneHierarchyArithmetic.RuntimeEnvelope(local, localRuntime);
                    }
                    else
                        result = SceneHierarchyArithmetic.FloatProduct(local, result, localRuntime, runtime!, out runtime);
                }
                worlds[index] = result!;
                runtimeWorlds[index] = runtime!;
                state[index] = 2;
            }
        }
        return worlds;
    }
}
