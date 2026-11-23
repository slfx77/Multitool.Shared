// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Retains complete stored-frame dependencies through bounded native world and palette composition.</summary>
/// <remarks>
///     Original source admission must finish first. Every admitted numeric frame tuple executes the existing
///     native world and skin methods before matrix lanes are merged. Work is bounded by 1,024 tuples and 64 native
///     ancestors, with fixed stack storage and no retained tuple cache. Exact-zero inputs need only one representation:
///     these already-finalized matrix graphs use finite addition, subtraction, multiplication and stores, so changing
///     a zero sign can change only output zero signs. This proves numerical ranges, not bitwise zero equivalence.
/// </remarks>
internal static class SceneGranny2HierarchyImages
{
    /// <summary>The maximum complete numeric frame product admitted by this hierarchy refinement.</summary>
    internal const int MaximumTuples = 1024;

    /// <summary>The maximum native chain length before a complete singleton boundary must be reached.</summary>
    internal const int MaximumAncestors = 64;

    private const int MaximumVariableLanes = 10;

    /// <summary>Optionally contracts one admitted palette entry using complete native frame combinations.</summary>
    /// <param name="pose">The completed immutable original source pose, retained without modification.</param>
    /// <param name="skinIndex">The original palette identity.</param>
    /// <param name="jointIndex">The ordinal within that palette, not the document node index.</param>
    /// <param name="tryCharge">
    ///     Admits all tuple world and palette calls before execution; false retains the original.
    ///     Exceptions propagate unchanged, and delivered charges are never rolled back.
    /// </param>
    /// <param name="token">Cancels bounded preflight, each tuple and native edge, and final publication.</param>
    /// <returns>The original envelope on unsupported or incomplete optional work, otherwise a complete no-wider image.</returns>
    /// <exception cref="ArgumentNullException">The pose or accounting callback is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A palette or joint index is outside the original pose.</exception>
    /// <exception cref="OperationCanceledException">No partial image is published after cancellation.</exception>
    /// <remarks>
    ///     Charges Q*(D+1) work items once, for Q complete tuples and D native edges. The bounded preflight
    ///     belongs to the caller's existing joint admission. Unsupported non-singleton ordinary or rigid nodes are
    ///     never replaced by identity; any complete singleton world can supply the unchanged ancestor boundary.
    /// </remarks>
    internal static SceneAffineMatrixEnvelope TryContract(SceneSourcePoseEnclosure pose, int skinIndex,
        int jointIndex, Func<int, bool> tryCharge, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(pose);
        ArgumentNullException.ThrowIfNull(tryCharge);
        ArgumentOutOfRangeException.ThrowIfNegative(skinIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(skinIndex, pose.SkinMatrices.Count);
        ArgumentOutOfRangeException.ThrowIfNegative(jointIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(jointIndex, pose.SkinMatrices[skinIndex].Count);
        var original = pose.SkinMatrices[skinIndex][jointIndex];
        if (IsSingleton(original))
        {
            return original;
        }

        Span<Bound> image = stackalloc Bound[16];
        if (!TryEnclose(pose, skinIndex, jointIndex, [], [], default, [], image, tryCharge, token))
        {
            return original;
        }

        var improved = false;
        for (var lane = 0; lane < image.Length; lane++)
        {
            var prior = original.Components[lane];
            var low = image[lane].Low > prior.Low ? image[lane].Low : prior.Low;
            var high = image[lane].High < prior.High ? image[lane].High : prior.High;
            if (low > high)
            {
                return original;
            }

            improved |= low > prior.Low || high < prior.High;
            image[lane] = Bound.FromBounds(low, high);
        }

        token.ThrowIfCancellationRequested();
        return improved ? new SceneAffineMatrixEnvelope(image.ToArray()) : original;
    }

    /// <summary>Preserves complete native palette tuples until one admitted four-slot point has finished its stores.</summary>
    /// <param name="pose">Exact completed native source owner.</param>
    /// <param name="skinIndex">Original skin identity.</param>
    /// <param name="indices">Four already admitted original ordered slots.</param>
    /// <param name="weights">Their unchanged bytes.</param>
    /// <param name="position">Original stored local point.</param>
    /// <param name="original">Three completed original point bounds, replaced only after a complete strict intersection.</param>
    /// <param name="tryCharge">Admits all tuple work before execution; exceptions propagate.</param>
    /// <param name="token">Cancels preflight, each tuple and atomic publication.</param>
    /// <returns>Whether the completed point image strictly improves at least one axis.</returns>
    /// <remarks>
    ///     Only one byte255 contribution is supported. Original palette-box admission must already have proved
    ///     all four slots and their intermediate stores finite. An exact stored representative inside each inactive
    ///     slot's admitted box then produces numerical zero after its zero weight; only zero signs can differ.
    ///     Every tuple still executes the actual four-slot kernel, including the stored byte reciprocal and pair order.
    ///     Compact slots preserve ordered contributions and duplicate active identities. No identity matrix is substituted.
    /// </remarks>
    [SuppressMessage("Sonar", "S107",
        Justification = "Keeps original point slots, exact source owner and atomic bounded refinement together.")]
    internal static bool TryContractPoint(SceneSourcePoseEnclosure pose, int skinIndex, ReadOnlySpan<int> indices,
        ReadOnlySpan<byte> weights, Vector3 position, Span<Bound> original, Func<int, bool> tryCharge,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var active = -1;
        for (var slot = 0; slot < weights.Length; slot++)
        {
            if (weights[slot] == 0)
            {
                continue;
            }

            if (weights[slot] != 255 || active >= 0)
            {
                return false;
            }

            active = slot;
        }

        if (active < 0)
        {
            return false;
        }

        Span<Matrix4x4> matrices = stackalloc Matrix4x4[4];
        for (var slot = 0; slot < matrices.Length; slot++)
        {
            token.ThrowIfCancellationRequested();
            if (!TryStoredRepresentative(pose.SkinMatrices[skinIndex][indices[slot]], out matrices[slot]))
            {
                return false;
            }
        }

        Span<Bound> image = stackalloc Bound[3];
        if (!TryEnclose(pose, skinIndex, indices[active], indices, weights, position, matrices, image, tryCharge,
                token))
        {
            return false;
        }

        var improved = false;
        for (var axis = 0; axis < image.Length; axis++)
        {
            var low = image[axis].Low > original[axis].Low ? image[axis].Low : original[axis].Low;
            var high = image[axis].High < original[axis].High ? image[axis].High : original[axis].High;
            if (low > high)
            {
                return false;
            }

            improved |= low > original[axis].Low || high < original[axis].High;
            image[axis] = Bound.FromBounds(low, high);
        }

        token.ThrowIfCancellationRequested();
        if (!improved)
        {
            return false;
        }

        image.CopyTo(original);
        return true;
    }

    /// <summary>
    ///     Runs the shared bounded native chain once per complete frame tuple, optionally evaluating a point before
    ///     merging.
    /// </summary>
    /// <param name="pose">Exact completed source owner.</param>
    /// <param name="skinIndex">Original skin.</param>
    /// <param name="jointIndex">Original active joint or matrix target.</param>
    /// <param name="indices">Original point slots, or empty for matrix mode.</param>
    /// <param name="weights">Original point bytes, or empty for matrix mode.</param>
    /// <param name="position">Point-mode local position.</param>
    /// <param name="pointMatrices">Four compact admitted stored representatives for point mode.</param>
    /// <param name="image">Private scratch for three point lanes or sixteen matrix lanes; caller publishes only on success.</param>
    /// <param name="tryCharge">Precharges Q*(D+1) matrix work or Q*(D+10) point work before any tuple.</param>
    /// <param name="token">Cancels bounded preflight and every native edge and tuple.</param>
    /// <returns>True only after the complete finite image; incomplete scratch must be discarded.</returns>
    [SuppressMessage("Sonar", "S107",
        Justification =
            "Shares one native enumeration loop between matrix and four-slot point consumers without retaining tuple caches.")]
    private static bool TryEnclose(SceneSourcePoseEnclosure pose, int skinIndex, int jointIndex,
        ReadOnlySpan<int> indices, ReadOnlySpan<byte> weights, Vector3 position, Span<Matrix4x4> pointMatrices,
        Span<Bound> image, Func<int, bool> tryCharge, CancellationToken token)
    {
        var skin = pose.Document.Skins[skinIndex];
        var leaf = skin.JointNodeIndices[jointIndex];
        var leafFrame = pose.NativeFrames[leaf];
        var identityBind = skin.BindMode == SceneSkinBindMode.JointLocalIdentity;
        if (!identityBind && leafFrame is null)
        {
            return false;
        }

        var pointMode = !indices.IsEmpty;

        Span<float> frameValues = stackalloc float[MaximumAncestors * 16];
        Span<int> chain = stackalloc int[MaximumAncestors];
        Span<int> variableOffsets = stackalloc int[MaximumVariableLanes];
        Span<uint> variableStarts = stackalloc uint[MaximumVariableLanes];
        Span<int> variableCounts = stackalloc int[MaximumVariableLanes];
        var variableCount = 0;
        var tuples = 1;
        var depth = 0;
        var current = leaf;
        var boundary = Matrix4x4.Identity;
        while (true)
        {
            token.ThrowIfCancellationRequested();
            if (TryStoredMatrix(pose.WorldMatrices[current], out boundary))
            {
                break;
            }

            if (depth == MaximumAncestors || pose.Document.Nodes[current].RigidSkinBinding is not null ||
                pose.NativeFrames[current] is not { } frame)
            {
                return false;
            }

            chain[depth] = current;
            for (var lane = 0; lane < 16; lane++)
            {
                if (!SceneStoredFloatDomain.TryCreate(frame.Lanes[lane], MaximumTuples / tuples, false,
                        out var start, out var count))
                {
                    return false;
                }

                var offset = depth * 16 + lane;
                frameValues[offset] = SceneStoredFloatDomain.FromOrdered(start);
                if (count == 1)
                {
                    continue;
                }

                if (variableCount == MaximumVariableLanes)
                {
                    return false;
                }

                variableOffsets[variableCount] = offset;
                variableStarts[variableCount] = start;
                variableCounts[variableCount++] = count;
                tuples *= count;
            }

            depth++;
            current = pose.GetParentIndex(current);
            if (current >= 0)
            {
                continue;
            }

            boundary = Matrix4x4.Identity;
            break;
        }

        // Caller accounting is deliberately outside every optional arithmetic catch.
        var admitted = tryCharge(tuples * (depth + (pointMode ? 10 : 1)));
        token.ThrowIfCancellationRequested();
        if (!admitted)
        {
            return false;
        }

        Span<float> stored = stackalloc float[16];
        try
        {
            for (var tuple = 0; tuple < tuples; tuple++)
            {
                token.ThrowIfCancellationRequested();
                var remaining = tuple;
                for (var variable = 0; variable < variableCount; variable++)
                {
                    var digit = (uint)(remaining % variableCounts[variable]);
                    remaining /= variableCounts[variable];
                    frameValues[variableOffsets[variable]] =
                        SceneStoredFloatDomain.FromOrdered(variableStarts[variable] + digit);
                }

                var world = boundary;
                for (var edge = depth - 1; edge >= 0; edge--)
                {
                    var frame = BuildFrame(frameValues.Slice(edge * 16, 16), pose.NativeFrames[chain[edge]]!);
                    world = frame.ComposeWorld(world, token);
                }

                var palette = identityBind
                    ? world
                    : SceneGranny2TransformMath.ComposeSkinMatrix(
                        skin.InverseBindMatrices[jointIndex], world, leafFrame!.Components, leafFrame.Precision, token);
                if (pointMode)
                {
                    for (var slot = 0; slot < indices.Length; slot++)
                    {
                        if (indices[slot] == jointIndex)
                        {
                            pointMatrices[slot] = palette;
                        }
                    }

                    var point = SceneGranny2SkinMath.TransformPosition(position, [0, 1, 2, 3], weights, pointMatrices,
                        token);
                    stored[0] = point.X;
                    stored[1] = point.Y;
                    stored[2] = point.Z;
                }
                else
                {
                    CopyMatrix(palette, stored);
                }

                for (var lane = 0; lane < image.Length; lane++)
                {
                    if (!float.IsFinite(stored[lane]))
                    {
                        return false;
                    }

                    image[lane] = tuple == 0
                        ? Bound.Exact(stored[lane])
                        : Bound.FromBounds(
                            Math.Min(image[lane].Low, stored[lane]), Math.Max(image[lane].High, stored[lane]));
                }
            }
        }
        catch (NotSupportedException)
        {
            token.ThrowIfCancellationRequested();
            return false;
        }
        catch (ArithmeticException)
        {
            token.ThrowIfCancellationRequested();
            return false;
        }
        catch (ArgumentException) when (pointMode)
        {
            token.ThrowIfCancellationRequested();
            return false;
        }

        token.ThrowIfCancellationRequested();
        return true;
    }

    /// <summary>Selects an exact stored lower-corner representative only inside an already admitted finite palette box.</summary>
    /// <param name="matrix">Original palette image whose complete point arithmetic already passed admission.</param>
    /// <param name="result">Exact stored representative on success.</param>
    /// <returns>False if any selected endpoint is not exactly Float32 or lies outside its finite ordered range.</returns>
    [SuppressMessage("Sonar", "S1244", Justification =
        "The representative must equal an exact stored endpoint; a tolerance could admit a value outside the source range.")]
    private static bool TryStoredRepresentative(SceneAffineMatrixEnvelope matrix, out Matrix4x4 result)
    {
        result = default;
        Span<float> values = stackalloc float[16];
        for (var lane = 0; lane < values.Length; lane++)
        {
            var range = matrix.Components[lane];
            var value = (float)range.Low;
            if (!float.IsFinite(value) || !((double)value).Equals(range.Low) ||
                !double.IsFinite(range.High) || range.Low > range.High)
            {
                return false;
            }

            values[lane] = value;
        }

        result = new Matrix4x4(values[0], values[1], values[2], values[3], values[4], values[5], values[6], values[7],
            values[8], values[9], values[10], values[11], values[12], values[13], values[14], values[15]);
        return true;
    }

    /// <summary>Identifies an admitted numerical singleton that an intersection cannot improve.</summary>
    /// <param name="matrix">A finite original matrix envelope.</param>
    /// <returns>Whether every lane is a singleton.</returns>
    [SuppressMessage("Sonar", "S1244",
        Justification =
            "A numeric singleton requires exactly equal finite bounds; a tolerance could discard an actual output.")]
    private static bool IsSingleton(SceneAffineMatrixEnvelope matrix)
    {
        return matrix.Components.All(value => value.Low.Equals(value.High));
    }

    /// <summary>Reads a complete exactly stored singleton boundary without rounding interval endpoints.</summary>
    /// <param name="matrix">An admitted original world image.</param>
    /// <param name="result">The stored matrix on complete success; otherwise the default value.</param>
    /// <returns>Whether every lane is exactly one finite numerical Float32 value.</returns>
    private static bool TryStoredMatrix(SceneAffineMatrixEnvelope matrix, out Matrix4x4 result)
    {
        result = default;
        Span<float> values = stackalloc float[16];
        for (var lane = 0; lane < values.Length; lane++)
        {
            if (!SceneStoredFloatDomain.TryCreate(matrix.Components[lane], 1, false,
                    out var start, out _))
            {
                return false;
            }

            values[lane] = SceneStoredFloatDomain.FromOrdered(start);
        }

        result = new Matrix4x4(values[0], values[1], values[2], values[3], values[4], values[5], values[6], values[7],
            values[8], values[9], values[10], values[11], values[12], values[13], values[14], values[15]);
        return true;
    }

    /// <summary>Rebuilds one already-finalized stored frame without changing normalization, flags or precision.</summary>
    /// <param name="values">Sixteen complete numeric frame lanes in translation, quaternion and scale/shear order.</param>
    /// <param name="source">The original frame's native dispatch policies.</param>
    /// <returns>A finite runtime frame with an exact structural scale/shear border.</returns>
    private static SceneGranny2Frame BuildFrame(ReadOnlySpan<float> values, SceneGranny2FrameBounds source)
    {
        var transform = new SceneGrannySrt(new Vector3(values[0], values[1], values[2]),
            new Quaternion(values[3], values[4], values[5], values[6]),
            new Matrix4x4(values[7], values[8], values[9], 0, values[10], values[11], values[12], 0,
                values[13], values[14], values[15], 0, 0, 0, 0, 1));
        return new SceneGranny2Frame(transform, source.Components, source.Precision);
    }

    /// <summary>Copies all stored matrix lanes into fixed scratch without changing zero representations.</summary>
    /// <param name="matrix">The complete runtime palette matrix.</param>
    /// <param name="result">Sixteen writable lanes.</param>
    private static void CopyMatrix(Matrix4x4 matrix, Span<float> result)
    {
        result[0] = matrix.M11;
        result[1] = matrix.M12;
        result[2] = matrix.M13;
        result[3] = matrix.M14;
        result[4] = matrix.M21;
        result[5] = matrix.M22;
        result[6] = matrix.M23;
        result[7] = matrix.M24;
        result[8] = matrix.M31;
        result[9] = matrix.M32;
        result[10] = matrix.M33;
        result[11] = matrix.M34;
        result[12] = matrix.M41;
        result[13] = matrix.M42;
        result[14] = matrix.M43;
        result[15] = matrix.M44;
    }
}
