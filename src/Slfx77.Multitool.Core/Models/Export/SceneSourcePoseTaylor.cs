// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Runtime.CompilerServices;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Retains one admitted source pose's world and skin Taylor graphs over the full window and both endpoints.</summary>
/// <remarks>
///     This optional owner borrows the exact completed source-domain premise. Only unclocked native channels with
///     stable selectors and contribution signs are qualified; ordinary driven locals remain unavailable. Ordinary
///     static ancestors and children retain their real matrix arithmetic. No source sampling, controls, flags,
///     inverse binds or hierarchy identities are rewritten. Full, start and end graphs share output seconds as
///     their parameter. Work is O(nodes + joints + channels), apart from native logarithmic selector lookups;
///     owned and temporary storage are O(nodes + joints), admitted against the existing 128 MiB working limit.
/// </remarks>
internal sealed class SceneSourcePoseTaylor
{
    internal const int Full = 0;
    internal const int Start = 1;
    internal const int End = 2;
    private readonly int[] _skinOffsets;
    private readonly Node[] _skins;
    private readonly Node[] _worlds;

    /// <summary>Allocates only pre-admitted private result buffers; the incomplete owner cannot escape creation.</summary>
    /// <param name="source">The exact completed source pose.</param>
    /// <param name="jointCount">Total original palette entries.</param>
    /// <param name="retainedBytes">The bounded result-array accounting, including fixed overhead.</param>
    private SceneSourcePoseTaylor(SceneSourcePoseEnclosure source, int jointCount, long retainedBytes)
    {
        Source = source;
        RetainedBytes = retainedBytes;
        _worlds = new Node[checked(48 * source.Document.Nodes.Count)];
        _skins = new Node[checked(48 * jointCount)];
        _skinOffsets = new int[source.Document.Skins.Count + 1];
        for (var skin = 0; skin < source.Document.Skins.Count; skin++)
        {
            _skinOffsets[skin + 1] = checked(_skinOffsets[skin] + source.Document.Skins[skin].JointNodeIndices.Count);
        }
    }

    /// <summary>The exact completed owner whose document, clip, window and native-domain premise are retained.</summary>
    internal SceneSourcePoseEnclosure Source { get; }

    /// <summary>Conservative bytes owned by the returned arrays and wrappers, excluding the borrowed source owner.</summary>
    internal long RetainedBytes { get; }

    /// <summary>Returns one original node's immutable sixteen-lane world graph for the requested proof phase.</summary>
    /// <param name="node">Original document node index.</param>
    /// <param name="phase">Full, Start or End.</param>
    /// <returns>The borrowed read-only matrix certificate.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The node or phase is outside this owner.</exception>
    internal ReadOnlySpan<Node> World(int node, int phase)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(node);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(node, Source.Document.Nodes.Count);
        ValidatePhase(phase);
        return _worlds.AsSpan(checked((phase * Source.Document.Nodes.Count + node) * 16), 16);
    }

    /// <summary>Returns one original skin ordinal's immutable complete palette graph.</summary>
    /// <param name="skin">Original skin index.</param>
    /// <param name="joint">Original ordinal within that palette.</param>
    /// <param name="phase">Full, Start or End.</param>
    /// <returns>The borrowed read-only matrix certificate.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A supplied identity is outside this owner.</exception>
    internal ReadOnlySpan<Node> Skin(int skin, int joint, int phase)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(skin);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(skin, Source.Document.Skins.Count);
        ArgumentOutOfRangeException.ThrowIfNegative(joint);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(joint,
            Source.Document.Skins[skin].JointNodeIndices.Count);
        ValidatePhase(phase);
        return _skins.AsSpan(checked((phase * _skinOffsets[^1] + _skinOffsets[skin] + joint) * 16), 16);
    }

    /// <summary>Builds all three synchronized graphs without repeating original native-domain admission.</summary>
    /// <param name="source">The exact completed source-domain owner.</param>
    /// <param name="maximumWorkItems">Positive per-attempt allowance, no greater than the existing source work limit.</param>
    /// <param name="chargeWork">Optional persistent accounting; callback failures always propagate unchanged.</param>
    /// <param name="token">Cancels preflight, graph traversal and final publication.</param>
    /// <returns>A complete owner, or null when an optional arithmetic or interpretation premise is unavailable.</returns>
    /// <exception cref="ArgumentNullException">The source owner is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The work limit is invalid.</exception>
    /// <exception cref="NotSupportedException">A marked work or storage limit is exhausted.</exception>
    /// <exception cref="OperationCanceledException">No partial owner is returned.</exception>
    internal static SceneSourcePoseTaylor? TryCreate(SceneSourcePoseEnclosure source, int maximumWorkItems,
        Action<int>? chargeWork, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(source);
        if (maximumWorkItems is < 1 or > SceneSourcePoseBounds.MaximumWorkItems)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumWorkItems));
        }

        var remaining = maximumWorkItems;
        var callbackFailed = false;

        // Charges this bounded graph stage before work while retaining external callback failure identity.
        // <summary>Charges bounded Taylor propagation while preserving cancellation and external callback failure identity.</summary>
        // <param name="count">The nonnegative work-item charge required before the next graph stage.</param>
        // <exception cref="NotSupportedException">The charge is negative or exceeds the remaining local allowance.</exception>
        // <exception cref="OperationCanceledException">The captured token is canceled before or after external accounting.</exception>
        // <remarks>Decrements local allowance before the optional callback. Callback failures are marked and rethrown so the
        // surrounding optional-arithmetic fallback cannot suppress them; consumed work is not refunded.</remarks>
        void Charge(int count)
        {
            token.ThrowIfCancellationRequested();
            if (count < 0 || count > remaining)
            {
                throw SceneBoundResourceFailure.Create("Source Taylor propagation exhausted its work allowance.");
            }

            remaining -= count;
            try
            {
                chargeWork?.Invoke(count);
            }
            catch
            {
                callbackFailed = true;
                throw;
            }

            token.ThrowIfCancellationRequested();
        }

        try
        {
            var document = source.Document;
            var clip = source.AnimationIndex is { } index ? document.Animations[index] : null;
            if (!SupportsClip(clip, Charge, token))
            {
                return null;
            }

            var count = document.Nodes.Count;
            if (count > SceneHierarchyArithmeticCertificate.MaximumNodes)
            {
                throw SceneBoundResourceFailure.Create("Source Taylor propagation exceeds the hierarchy node limit.");
            }

            var joints = 0;
            foreach (var skin in document.Skins)
            {
                Charge(1);
                joints = checked(joints + skin.JointNodeIndices.Count);
            }

            var retainedBytes = checked(4096L + (long)(count + joints) * 48 * Unsafe.SizeOf<Node>() +
                                        (document.Skins.Count + 1L) * sizeof(int));
            // Includes the simultaneous fixed-size native curve, pose, transform and matrix-product scratch.
            var workingBytes =
                checked(retainedBytes + (long)count * (32 * Unsafe.SizeOf<Node>() + IntPtr.Size + 5) + 65536);
            if (workingBytes > SceneGranny2AnimationSampling.MaximumWorkingBytes)
            {
                throw SceneBoundResourceFailure.Create(
                    "Source Taylor propagation exceeds the bounded working-storage allowance.");
            }

            Charge(checked(count + joints));
            var owner = new SceneSourcePoseTaylor(source, joints, retainedBytes);
            var tracks = new SceneGranny2SrtCurve?[count];
            if (clip is not null)
            {
                foreach (var track in clip.MatrixTracks)
                {
                    tracks[track.NodeIndex] = track.Granny2Srt;
                }
            }

            var locals = new Node[checked(count * 16)];
            var frames = new Node[checked(count * 16)];
            var state = new byte[count];
            var stack = new int[count];
            for (var phase = Full; phase <= End; phase++)
            {
                // Only sampled native tracks execute the additional completed-frame contraction.
                Charge(checked(count + (clip?.MatrixTracks.Count ?? 0)));
                owner.PrepareLocals(phase, tracks, locals, frames, token);
                // Charge composition and completed-world contraction before either pass executes.
                Charge(checked(count * 2));
                owner.ComposeWorlds(phase, locals, frames, state, stack, token);
                Charge(joints);
                owner.ComposeSkins(phase, token);
            }

            token.ThrowIfCancellationRequested();
            return owner;
        }
        catch (Exception error) when (error is NotSupportedException or ArithmeticException &&
                                      !callbackFailed && !SceneBoundResourceFailure.IsResourceFailure(error))
        {
            token.ThrowIfCancellationRequested();
            return null;
        }
    }

    /// <summary>Qualifies channel interpretation before proportional allocation; no curve or clock samples are evaluated.</summary>
    /// <param name="clip">Original clip or rest.</param>
    /// <param name="charge">Bounded channel accounting.</param>
    /// <param name="token">Cancellation during channel visits.</param>
    /// <returns>Whether this initial source-time path applies.</returns>
    private static bool SupportsClip(SceneAnimation? clip, Action<int> charge, CancellationToken token)
    {
        if (clip is null)
        {
            return true;
        }

        if (clip.Clock is not null)
        {
            return false;
        }

        charge(checked(clip.TransformTracks.Count + clip.EulerRotationTracks.Count + clip.TransformBases.Count +
                       clip.MatrixTracks.Count));
        if (clip.EulerRotationTracks.Count != 0 || clip.TransformBases.Count != 0)
        {
            return false;
        }

        foreach (var track in clip.TransformTracks)
        {
            token.ThrowIfCancellationRequested();
            if (track.State != SceneAnimationChannelState.NotDriven)
            {
                return false;
            }
        }

        foreach (var track in clip.MatrixTracks)
        {
            token.ThrowIfCancellationRequested();
            if (track.Granny2Srt is null || track.Clock is not null)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Builds native sampled frames or exact unchanged rest inputs for one synchronized parameter phase.</summary>
    /// <param name="phase">The full window or one endpoint.</param>
    /// <param name="tracks">Original native source by node.</param>
    /// <param name="locals">Private reusable local-matrix scratch.</param>
    /// <param name="frames">Private reusable frame scratch.</param>
    /// <param name="token">Cancellation before every node.</param>
    private void PrepareLocals(int phase, SceneGranny2SrtCurve?[] tracks, Node[] locals, Node[] frames,
        CancellationToken token)
    {
        var start = phase == End ? Source.StopSeconds : Source.StartSeconds;
        var stop = phase == Start ? Source.StartSeconds : Source.StopSeconds;
        for (var node = 0; node < Source.Document.Nodes.Count; node++)
        {
            token.ThrowIfCancellationRequested();
            var local = locals.AsSpan(node * 16, 16);
            var frame = frames.AsSpan(node * 16, 16);
            var definition = Source.Document.Nodes[node];
            if (tracks[node] is { } track)
            {
                var admitted = Source.NativeFrames[node] ??
                               throw new NotSupportedException("A source Taylor track has no admitted native frame.");
                SceneGranny2SrtTaylor.EncloseAdmitted(track, start, stop, admitted.RotationSigns, frame, token);
                SceneMotionRuntimeImages.ContractErrors(frame, admitted.Lanes, token);
                // Source already admitted the original native local composite. ComposeWorlds consumes
                // this frame or a rigid palette replacement; it never reads this node's Taylor local matrix.
            }
            else
            {
                CopyMatrix(definition.LocalTransform, local);
                if (definition.Granny2Transform is { } rest)
                {
                    CopyFrame(rest.Transform, frame);
                }
            }
        }
    }

    /// <summary>Completes and contracts each original world before its children, retaining rigid palette replacement.</summary>
    /// <param name="phase">The synchronized proof phase.</param>
    /// <param name="locals">Prepared local certificates.</param>
    /// <param name="frames">Prepared native frame certificates.</param>
    /// <param name="state">Reusable traversal markers.</param>
    /// <param name="stack">Reusable bounded parent stack.</param>
    /// <param name="token">Cancellation for each edge and node.</param>
    private void ComposeWorlds(int phase, Node[] locals, Node[] frames, byte[] state, int[] stack,
        CancellationToken token)
    {
        Array.Clear(state);
        Span<Node> identity = stackalloc Node[16];
        CopyMatrix(Matrix4x4.Identity, identity);
        for (var index = 0; index < state.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            if (state[index] == 2)
            {
                continue;
            }

            var cursor = index;
            var depth = 0;
            while (state[cursor] != 2)
            {
                token.ThrowIfCancellationRequested();
                if (state[cursor] == 1)
                {
                    throw new InvalidOperationException("The admitted source hierarchy contains a parent cycle.");
                }

                state[cursor] = 1;
                stack[depth++] = cursor;
                var parent = Source.GetParentIndex(cursor);
                if (parent < 0)
                {
                    break;
                }

                cursor = parent;
            }

            while (depth > 0)
            {
                token.ThrowIfCancellationRequested();
                var node = stack[--depth];
                var definition = Source.Document.Nodes[node];
                var parent = Source.GetParentIndex(node);
                var result = _worlds.AsSpan((phase * state.Length + node) * 16, 16);
                if (definition.RigidSkinBinding is { } rigid)
                {
                    ComposeSkin(Source.Document.Skins[rigid.SkinIndex], rigid.JointIndex, phase, result, token);
                }
                else if (Source.NativeFrames[node] is { } native)
                {
                    SceneGranny2TransformTaylor.ComposeWorld(frames.AsSpan(node * 16, 16), native.Components,
                        native.Precision, parent < 0 ? identity : World(parent, phase), result, token);
                }
                else if (parent < 0)
                {
                    locals.AsSpan(node * 16, 16).CopyTo(result);
                }
                else
                {
                    Product(locals.AsSpan(node * 16, 16), World(parent, phase),
                        definition.WorldComposition == SceneWorldComposition.Granny1Pc53, result);
                }

                SceneMotionRuntimeImages.ContractErrors(result, Source.WorldMatrices[node], token);
                state[node] = 2;
            }
        }
    }

    /// <summary>Builds all original palette entries after every source world is complete.</summary>
    /// <param name="phase">The synchronized phase.</param>
    /// <param name="token">Cancellation for every original joint.</param>
    private void ComposeSkins(int phase, CancellationToken token)
    {
        for (var skin = 0; skin < Source.Document.Skins.Count; skin++)
        for (var joint = 0; joint < Source.Document.Skins[skin].JointNodeIndices.Count; joint++)
        {
            token.ThrowIfCancellationRequested();
            var offset = (phase * _skinOffsets[^1] + _skinOffsets[skin] + joint) * 16;
            ComposeSkin(Source.Document.Skins[skin], joint, phase, _skins.AsSpan(offset, 16), token);
        }
    }

    /// <summary>Uses the actual joint's current frame policy and inverse bind, or copies identity-bind worlds unchanged.</summary>
    /// <param name="skin">Original immutable palette.</param>
    /// <param name="joint">Original palette ordinal.</param>
    /// <param name="phase">The synchronized phase.</param>
    /// <param name="result">Private result destination.</param>
    /// <param name="token">Cancellation before native multiplication.</param>
    private void ComposeSkin(SceneSkin skin, int joint, int phase, Span<Node> result, CancellationToken token)
    {
        var node = skin.JointNodeIndices[joint];
        var world = World(node, phase);
        if (skin.BindMode == SceneSkinBindMode.JointLocalIdentity)
        {
            world.CopyTo(result);
        }
        else if (Source.NativeFrames[node] is { } native)
        {
            SceneGranny2TransformTaylor.ComposeSkinMatrix(skin.InverseBindMatrices[joint], world,
                native.Components, native.Precision, result, token);
        }
        else
        {
            Span<Node> bind = stackalloc Node[16];
            CopyMatrix(skin.InverseBindMatrices[joint], bind);
            Product(bind, world, false, result);
        }
    }

    /// <summary>
    ///     Reuses existing ordinary Float32 or explicitly declared Granny 1 source matrix arithmetic with derivatives
    ///     intact.
    /// </summary>
    /// <param name="left">Original local or inverse-bind graph.</param>
    /// <param name="right">Completed parent or joint graph.</param>
    /// <param name="native">Whether the original static node declares Granny 1 PC53 world composition.</param>
    /// <param name="result">Sixteen private result lanes.</param>
    private static void Product(ReadOnlySpan<Node> left, ReadOnlySpan<Node> right, bool native, Span<Node> result)
    {
        var a = left.ToArray();
        var b = right.ToArray();
        var product = native
            ? SceneHierarchyArithmetic.NativeProduct(a, b)
            : SceneHierarchyArithmetic.FloatProduct(a, b);
        product.AsSpan().CopyTo(result);
    }

    /// <summary>Copies original stored matrix values into exact constant certificates without arithmetic.</summary>
    /// <param name="matrix">The admitted original matrix.</param>
    /// <param name="result">Sixteen private lanes.</param>
    private static void CopyMatrix(Matrix4x4 matrix, Span<Node> result)
    {
        for (var lane = 0; lane < 16; lane++)
        {
            result[lane] = Node.Constant(matrix[lane / 4, lane % 4]);
        }
    }

    /// <summary>Copies a rest frame without sampling, quaternion finalization or inferred identity components.</summary>
    /// <param name="frame">The original stored rest frame.</param>
    /// <param name="result">Sixteen private component lanes.</param>
    private static void CopyFrame(SceneGrannySrt frame, Span<Node> result)
    {
        for (var axis = 0; axis < 3; axis++)
        {
            result[axis] = Node.Constant(frame.Translation[axis]);
        }

        result[3] = Node.Constant(frame.Rotation.X);
        result[4] = Node.Constant(frame.Rotation.Y);
        result[5] = Node.Constant(frame.Rotation.Z);
        result[6] = Node.Constant(frame.Rotation.W);
        for (var row = 0; row < 3; row++)
        for (var column = 0; column < 3; column++)
        {
            result[7 + row * 3 + column] = Node.Constant(frame.ScaleShear[row, column]);
        }
    }

    /// <summary>Rejects a phase outside the exact full/start/end allocation.</summary>
    /// <param name="phase">Requested proof phase.</param>
    /// <exception cref="ArgumentOutOfRangeException">The phase is invalid.</exception>
    private static void ValidatePhase(int phase)
    {
        if (phase is < Full or > End)
        {
            throw new ArgumentOutOfRangeException(nameof(phase));
        }
    }
}
