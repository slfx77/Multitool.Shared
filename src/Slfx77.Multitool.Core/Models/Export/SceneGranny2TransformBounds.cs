// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Arithmetic = Slfx77.Multitool.Core.Models.Export.SceneGranny2BoundArithmetic;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Encloses the qualified Granny 2 world and skin matrix operations over stored frame ranges.</summary>
/// <remarks>
///     Ranges describe successful finite evaluations of <see cref="SceneGranny2TransformMath" />.
///     They preserve its flag dispatch, operation order, precision and explicit Float32 stores. They do not
///     prove that every interior input is in the source arithmetic's domain, or bound destination interpolation.
///     Inputs enclose stored Float32 values; endpoints need not themselves be Float32 values. All operations
///     on individual frames take constant time and auxiliary space; complete hierarchy traversal is O(nodes).
///     No quaternion normalization or generic matrix product is added.
/// </remarks>
public static class SceneGranny2TransformBounds
{
    /// <summary>Encloses the native local composite export, which always reads translation and rotation.</summary>
    /// <param name="local">Immutable stored frame ranges and original component and precision policies.</param>
    /// <param name="cancellationToken">Cancels before arithmetic and publication.</param>
    /// <returns>The row-vector affine enclosure, including the optional scale/shear product.</returns>
    /// <exception cref="ArgumentNullException">The frame is null.</exception>
    /// <exception cref="ArithmeticException">A required endpoint operation or Float32 store is not finite.</exception>
    /// <exception cref="OperationCanceledException">Construction is canceled.</exception>
    public static SceneAffineMatrixEnvelope BuildLocalComposite(SceneGranny2FrameBounds local,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(local);
        var result = BuildComposite(local, new Arithmetic(local.Precision));
        cancellationToken.ThrowIfCancellationRequested();
        return new SceneAffineMatrixEnvelope(result);
    }

    /// <summary>Copies the actual stored SSE quaternion basis used by native world composition.</summary>
    /// <param name="local">The original admitted native frame, including contribution-sign alternatives.</param>
    /// <param name="result">At least nine row-vector basis lanes; trailing lanes are untouched.</param>
    /// <param name="token">Cancels before evaluation and atomic publication.</param>
    /// <exception cref="ArgumentNullException">The frame is null.</exception>
    /// <exception cref="ArgumentException">Fewer than nine result lanes are supplied.</exception>
    /// <exception cref="ArithmeticException">An original basis operation cannot remain finite.</exception>
    /// <remarks>
    ///     The caller selects the native SSE world branch. This shares its actual rotation graph rather
    ///     than substituting the different x87 local-composite export. Original basis admission precedes any
    ///     intersection with internally retained normalization evidence. Work and storage are constant.
    /// </remarks>
    internal static void CopySseRotationBounds(SceneGranny2FrameBounds local, Span<Bound> result,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(local);
        if (result.Length < 9)
        {
            throw new ArgumentException("An SSE rotation basis requires nine lanes.", nameof(result));
        }

        Span<Bound> rotation = stackalloc Bound[9];
        EncloseRotation(local, new Arithmetic(local.Precision), true, rotation);
        token.ThrowIfCancellationRequested();
        rotation.CopyTo(result);
    }

    /// <summary>Encloses world composition using the original full, translation-only, copy or SSE branch.</summary>
    /// <param name="local">Stored frame ranges with the native dispatch policies.</param>
    /// <param name="parent">Stored affine parent or explicit model-root matrix ranges.</param>
    /// <param name="cancellationToken">Cancels before arithmetic and publication.</param>
    /// <returns>The immutable world enclosure; zero component flags return the parent unchanged.</returns>
    /// <exception cref="ArgumentNullException">An input is null.</exception>
    /// <exception cref="ArithmeticException">A required endpoint operation or store is not finite.</exception>
    /// <exception cref="OperationCanceledException">Composition is canceled.</exception>
    public static SceneAffineMatrixEnvelope ComposeWorld(SceneGranny2FrameBounds local,
        SceneAffineMatrixEnvelope parent, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(local);
        ArgumentNullException.ThrowIfNull(parent);
        var arithmetic = new Arithmetic(local.Precision);
        Bound[] result;
        if ((local.Components & SceneGranny2TransformComponents.ScaleShear) != 0)
        {
            result = ComposeFull(BuildComposite(local, arithmetic), parent.Components, arithmetic);
        }
        else if (local.Components == SceneGranny2TransformComponents.Translation)
        {
            result = ComposeTranslation(local.Translation, parent.Components, arithmetic);
        }
        else if (local.Components == SceneGranny2TransformComponents.None)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return parent;
        }
        else
        {
            Span<Bound> rotation = stackalloc Bound[9];
            EncloseRotation(local, arithmetic, true, rotation);
            result = ComposeSseAffine(rotation, local.Translation, parent.Components);
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new SceneAffineMatrixEnvelope(result);
    }

    /// <summary>Composes a bounded native-frame forest without recursion, retaining original node indices.</summary>
    /// <param name="frames">One immutable native frame enclosure per node for the same source window.</param>
    /// <param name="parents">Original parent indices, or null for roots; input ordering is unrestricted.</param>
    /// <param name="rootParent">The explicit model-root range shared by roots; null executes an identity parent.</param>
    /// <param name="cancellationToken">Cancels snapshot copying, each traversal step and publication.</param>
    /// <returns>Immutable completed world ranges in the unchanged input order.</returns>
    /// <exception cref="ArgumentNullException">A list is null.</exception>
    /// <exception cref="ArgumentException">Counts differ, a frame is null, or a parent or cycle is invalid.</exception>
    /// <exception cref="NotSupportedException">The existing hierarchy node budget is exceeded.</exception>
    /// <exception cref="ArithmeticException">A required endpoint operation or store is not finite.</exception>
    /// <exception cref="OperationCanceledException">No partial hierarchy is published after cancellation.</exception>
    /// <remarks>
    ///     Work and owned space are O(nodes), bounded by the existing hierarchy certificate budget.
    ///     Callers supply already enclosed synchronized frames and their actual native parent forest. This method
    ///     does not infer clock domains, ordinary matrix nodes, rigid palette attachments or complete source
    ///     definedness. Input lists must not be concurrently mutated during their bounded snapshot copy.
    /// </remarks>
    public static IReadOnlyList<SceneAffineMatrixEnvelope> ComposeWorlds(IReadOnlyList<SceneGranny2FrameBounds> frames,
        IReadOnlyList<int?> parents, SceneAffineMatrixEnvelope? rootParent = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(frames);
        ArgumentNullException.ThrowIfNull(parents);
        cancellationToken.ThrowIfCancellationRequested();
        if (frames.Count != parents.Count)
        {
            throw new ArgumentException("Every native frame requires a parent declaration.", nameof(parents));
        }

        if (frames.Count > SceneHierarchyArithmeticCertificate.MaximumNodes)
        {
            throw new NotSupportedException("Granny 2 world ranges exceed the hierarchy node budget.");
        }

        var source = new SceneGranny2FrameBounds[frames.Count];
        var parentIndices = new int?[source.Length];
        for (var index = 0; index < source.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            source[index] = frames[index] ??
                            throw new ArgumentException("A native frame range is null.", nameof(frames));
            var parent = parents[index];
            if (parent is { } value && (value < 0 || value >= source.Length))
            {
                throw new ArgumentException("A native parent is outside the original node array.", nameof(parents));
            }

            parentIndices[index] = parent;
        }

        var root = rootParent ?? SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        var results = new SceneAffineMatrixEnvelope[source.Length];
        var state = new byte[source.Length];
        var stack = new int[source.Length];
        for (var index = 0; index < source.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (state[index] == 2)
            {
                continue;
            }

            var cursor = index;
            var depth = 0;
            while (state[cursor] != 2)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (state[cursor] == 1)
                {
                    throw new ArgumentException("The native hierarchy contains a parent cycle.", nameof(parents));
                }

                state[cursor] = 1;
                stack[depth++] = cursor;
                if (parentIndices[cursor] is not { } parent)
                {
                    break;
                }

                cursor = parent;
            }

            while (depth > 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var current = stack[--depth];
                var parent = parentIndices[current] is { } parentIndex ? results[parentIndex] : root;
                results[current] = ComposeWorld(source[current], parent, cancellationToken);
                state[current] = 2;
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        return Array.AsReadOnly(results);
    }

    /// <summary>Encloses the original inverse-bind product with the native palette dispatch.</summary>
    /// <param name="inverseBind">The finite affine original inverse bind, retained without reconstruction.</param>
    /// <param name="world">The stored world matrix enclosure.</param>
    /// <param name="flags">The current frame's component bits; only scale/shear selects the x87 branch.</param>
    /// <param name="precision">The explicit x87 precision; SSE operations always round to binary32.</param>
    /// <param name="cancellationToken">Cancels before arithmetic and publication.</param>
    /// <returns>The row-vector skin matrix enclosure, including every native affine border operation.</returns>
    /// <exception cref="ArgumentNullException">The world is null.</exception>
    /// <exception cref="ArgumentException">The inverse bind is nonfinite or nonaffine.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The flags or precision are unknown.</exception>
    /// <exception cref="ArithmeticException">A required endpoint operation or store is not finite.</exception>
    /// <exception cref="OperationCanceledException">Composition is canceled.</exception>
    public static SceneAffineMatrixEnvelope ComposeSkinMatrix(Matrix4x4 inverseBind, SceneAffineMatrixEnvelope world,
        SceneGranny2TransformComponents flags, SceneGranny2Precision precision,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(world);
        const SceneGranny2TransformComponents known = SceneGranny2TransformComponents.Translation |
                                                      SceneGranny2TransformComponents.Rotation |
                                                      SceneGranny2TransformComponents.ScaleShear;
        if ((flags & ~known) != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(flags));
        }

        if (!Enum.IsDefined(precision))
        {
            throw new ArgumentOutOfRangeException(nameof(precision));
        }

        var inverse = SceneAffineMatrixEnvelope.FromMatrix(inverseBind).Components;
        Bound[] result;
        if ((flags & SceneGranny2TransformComponents.ScaleShear) != 0)
        {
            result = ComposeFull(inverse, world.Components, new Arithmetic(precision));
        }
        else
        {
            ReadOnlySpan<Bound> basis =
            [
                inverse[0], inverse[1], inverse[2], inverse[4], inverse[5], inverse[6],
                inverse[8], inverse[9], inverse[10]
            ];
            Bound[] translation = [inverse[12], inverse[13], inverse[14]];
            result = ComposeSseAffine(basis, translation, world.Components);
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new SceneAffineMatrixEnvelope(result);
    }

    /// <summary>Builds the native column-vector block and transpose-packs its optionally scaled coefficients.</summary>
    /// <param name="local">Validated stored frame ranges.</param>
    /// <param name="arithmetic">Original x87 policy.</param>
    /// <returns>Sixteen affine row-vector lanes with copied translation and literal border constants.</returns>
    private static Bound[] BuildComposite(SceneGranny2FrameBounds local, Arithmetic arithmetic)
    {
        Span<Bound> rotation = stackalloc Bound[9];
        EncloseRotation(local, arithmetic, false, rotation);
        if ((local.Components & SceneGranny2TransformComponents.ScaleShear) != 0)
        {
            var scale = local.ScaleShear;
            ReadOnlySpan<Bound> transposed =
            [
                scale[0], scale[3], scale[6], scale[1], scale[4], scale[7],
                scale[2], scale[5], scale[8]
            ];
            Span<Bound> scaled = stackalloc Bound[9];
            X87Product(rotation, transposed, 3, arithmetic, scaled);
            scaled.CopyTo(rotation);
        }

        return
        [
            rotation[0], rotation[3], rotation[6], Bound.Exact(0),
            rotation[1], rotation[4], rotation[7], Bound.Exact(0),
            rotation[2], rotation[5], rotation[8], Bound.Exact(0),
            local.Translation[0], local.Translation[1], local.Translation[2], Bound.Exact(1)
        ];
    }

    /// <summary>Encloses the quaternion polynomial with its four partial Float32 spills and final stores.</summary>
    /// <param name="rotation">Four stored raw quaternion ranges.</param>
    /// <param name="arithmetic">Original x87 policy.</param>
    /// <param name="result">Nine private native column-vector coefficients.</param>
    private static void X87Rotation(ReadOnlySpan<Bound> rotation, Arithmetic arithmetic, Span<Bound> result)
    {
        var xx = arithmetic.Square(rotation[0]);
        var yy = arithmetic.Square(rotation[1]);
        var zz = arithmetic.Square(rotation[2]);
        var xy = arithmetic.Multiply(rotation[1], rotation[0]);
        var xz = Arithmetic.Store(arithmetic.Multiply(rotation[2], rotation[0]));
        var yz = Arithmetic.Store(arithmetic.Multiply(rotation[2], rotation[1]));
        var xw = Arithmetic.Store(arithmetic.Multiply(rotation[3], rotation[0]));
        var yw = Arithmetic.Store(arithmetic.Multiply(rotation[1], rotation[3]));
        var zw = arithmetic.Multiply(rotation[2], rotation[3]);
        var one = Bound.Exact(1);
        result[0] = Arithmetic.Store(arithmetic.Subtract(one, Twice(arithmetic.Add(zz, yy), arithmetic)));
        result[1] = Arithmetic.Store(Twice(arithmetic.Subtract(xy, zw), arithmetic));
        result[2] = Arithmetic.Store(Twice(arithmetic.Add(yw, xz), arithmetic));
        result[3] = Arithmetic.Store(Twice(arithmetic.Add(zw, xy), arithmetic));
        result[4] = Arithmetic.Store(arithmetic.Subtract(one, Twice(arithmetic.Add(zz, xx), arithmetic)));
        result[5] = Arithmetic.Store(Twice(arithmetic.Subtract(yz, xw), arithmetic));
        result[6] = Arithmetic.Store(Twice(arithmetic.Subtract(xz, yw), arithmetic));
        result[7] = Arithmetic.Store(Twice(arithmetic.Add(xw, yz), arithmetic));
        result[8] = Arithmetic.Store(arithmetic.Subtract(one, Twice(arithmetic.Add(yy, xx), arithmetic)));
    }

    /// <summary>Runs each complete quaternion alternative through the original graph before hulling matrix lanes.</summary>
    /// <param name="local">Stored ranges and at most two correlated contribution-sign alternatives.</param>
    /// <param name="arithmetic">Original x87 precision.</param>
    /// <param name="sse">Selects the existing SSE graph.</param>
    /// <param name="result">Nine rotation coefficients, before unchanged scale and parent composition.</param>
    /// <remarks>
    ///     Fixed scratch and at most two graphs; alternatives never multiply across hierarchy nodes.
    ///     After the complete original graph succeeds, only SSE may intersect independently proved normalization
    ///     evidence. An unavailable intersection retains all original lanes; x87 coefficients remain unchanged.
    /// </remarks>
    private static void EncloseRotation(SceneGranny2FrameBounds local, Arithmetic arithmetic, bool sse,
        Span<Bound> result)
    {
        Span<Bound> rotation = stackalloc Bound[4];
        Span<Bound> alternative = stackalloc Bound[9];
        var first = true;
        for (var sign = SceneGranny2FrameBounds.KeepRotationSign;
             sign <= SceneGranny2FrameBounds.NegateRotationSign;
             sign <<= 1)
        {
            if ((local.RotationSigns & sign) == 0)
            {
                continue;
            }

            local.CopyRotationAlternative(sign, rotation);
            var destination = first ? result : alternative;
            if (sse)
            {
                SseRotation(rotation, destination);
            }
            else
            {
                X87Rotation(rotation, arithmetic, destination);
            }

            if (!first)
            {
                for (var lane = 0; lane < result.Length; lane++)
                {
                    result[lane] = Arithmetic.Union(result[lane], alternative[lane]);
                }
            }

            first = false;
        }

        if (sse && local.SseRotationImage is { } image)
        {
            ContractSseRotation(result, image);
        }
    }

    /// <summary>Atomically intersects an admitted SSE basis with its optional complete source-normalization image.</summary>
    /// <param name="original">Nine original stored coefficient ranges after complete SSE admission.</param>
    /// <param name="image">Nine immutable independently proved coefficients from the same admitted source window.</param>
    /// <remarks>
    ///     No graph operation is skipped. Strict comparisons preserve original endpoint bits on ties;
    ///     coefficients have mandatory Float32 stores, so the intersection retains only contained stored values.
    ///     Any unavailable, disjoint or empty stored lane retains the entire original basis. Work and scratch storage are
    ///     O(1).
    ///     The surrounding operation checks cancellation before publishing any caller-visible result.
    /// </remarks>
    private static void ContractSseRotation(Span<Bound> original, IReadOnlyList<Bound> image)
    {
        if (image.Count != 9)
        {
            return;
        }

        Span<Bound> candidate = stackalloc Bound[9];
        for (var lane = 0; lane < candidate.Length; lane++)
        {
            var low = image[lane].Low > original[lane].Low ? image[lane].Low : original[lane].Low;
            var high = image[lane].High < original[lane].High ? image[lane].High : original[lane].High;
            if (!double.IsFinite(low) || !double.IsFinite(high) || low > high)
            {
                return;
            }

            if (!SceneHierarchyFloatImages.TryStoredRange(Bound.FromBounds(low, high), out var first, out var last))
            {
                return;
            }

            candidate[lane] = Bound.FromBounds(first, last);
        }

        candidate.CopyTo(original);
    }

    /// <summary>Doubles an interval with the source's retained addition rather than a fused operation.</summary>
    private static Bound Twice(Bound value, Arithmetic arithmetic)
    {
        return arithmetic.Add(value, value);
    }

    /// <summary>Encloses the nine independently ordered native three-term matrix reductions.</summary>
    /// <param name="left">Private left lanes.</param>
    /// <param name="right">Private right lanes.</param>
    /// <param name="stride">Three for native blocks or four for affine rows.</param>
    /// <param name="arithmetic">Original x87 policy.</param>
    /// <param name="result">Private output with the same stride.</param>
    private static void X87Product(ReadOnlySpan<Bound> left, ReadOnlySpan<Bound> right, int stride,
        Arithmetic arithmetic, Span<Bound> result)
    {
        ReadOnlySpan<int> order = [0, 2, 1, 1, 0, 2, 2, 1, 0, 2, 1, 0, 1, 2, 0, 2, 0, 1, 2, 1, 0, 1, 2, 0, 2, 0, 1];
        for (var row = 0; row < 3; row++)
        {
            for (var column = 0; column < 3; column++)
            {
                var offset = (row * 3 + column) * 3;
                var first = order[offset];
                var second = order[offset + 1];
                var third = order[offset + 2];
                var a = arithmetic.Multiply(left[row * stride + first], right[first * stride + column]);
                var b = arithmetic.Multiply(left[row * stride + second], right[second * stride + column]);
                var c = arithmetic.Multiply(left[row * stride + third], right[third * stride + column]);
                result[row * stride + column] = Arithmetic.Store(arithmetic.Add(arithmetic.Add(a, b), c));
            }
        }
    }

    /// <summary>Encloses the full x87 affine product, retaining its distinct spatial translation orders.</summary>
    /// <param name="local">Sixteen stored left ranges.</param>
    /// <param name="parent">Sixteen stored right ranges.</param>
    /// <param name="arithmetic">Original x87 policy.</param>
    /// <returns>Sixteen stored affine output ranges.</returns>
    private static Bound[] ComposeFull(IReadOnlyList<Bound> local, IReadOnlyList<Bound> parent, Arithmetic arithmetic)
    {
        var result = new Bound[16];
        X87Product(local.ToArray(), parent.ToArray(), 4, arithmetic, result);
        result[12] = TranslationLane(local[14], parent[8], local[12], parent[0], local[13], parent[4], parent[12],
            arithmetic);
        result[13] = TranslationLane(local[14], parent[9], local[12], parent[1], local[13], parent[5], parent[13],
            arithmetic);
        result[14] = TranslationLane(local[13], parent[6], local[14], parent[10], local[12], parent[2], parent[14],
            arithmetic);
        result[15] = Bound.Exact(1);
        return result;
    }

    /// <summary>Copies the parent while replacing translation using the translation-only native reductions.</summary>
    /// <param name="translation">Three stored local ranges.</param>
    /// <param name="parent">Sixteen stored parent ranges.</param>
    /// <param name="arithmetic">Original x87 policy.</param>
    /// <returns>The copied basis and newly stored translation.</returns>
    private static Bound[] ComposeTranslation(IReadOnlyList<Bound> translation, IReadOnlyList<Bound> parent,
        Arithmetic arithmetic)
    {
        var result = parent.ToArray();
        result[12] = TranslationLane(translation[0], parent[0], translation[2], parent[8], translation[1], parent[4],
            parent[12], arithmetic);
        result[13] = TranslationLane(translation[2], parent[9], translation[1], parent[5], translation[0], parent[1],
            parent[13], arithmetic);
        result[14] = TranslationLane(translation[0], parent[2], translation[2], parent[10], translation[1], parent[6],
            parent[14], arithmetic);
        return result;
    }

    /// <summary>Encloses three ordered x87 products followed by parent translation and a single Float32 store.</summary>
    /// <param name="first">First local range.</param>
    /// <param name="firstParent">First parent range.</param>
    /// <param name="second">Second local range.</param>
    /// <param name="secondParent">Second parent range.</param>
    /// <param name="third">Third local range.</param>
    /// <param name="thirdParent">Third parent range.</param>
    /// <param name="parentTranslation">Parent translation added last.</param>
    /// <param name="arithmetic">Original x87 policy.</param>
    /// <returns>The finite stored translation range.</returns>
    private static Bound TranslationLane(Bound first, Bound firstParent, Bound second, Bound secondParent,
        Bound third, Bound thirdParent, Bound parentTranslation, Arithmetic arithmetic)
    {
        var sum = arithmetic.Add(arithmetic.Multiply(first, firstParent), arithmetic.Multiply(second, secondParent));
        sum = arithmetic.Add(sum, arithmetic.Multiply(third, thirdParent));
        return Arithmetic.Store(arithmetic.Add(sum, parentTranslation));
    }

    /// <summary>Encloses all sixteen SSE affine lanes, including the computed signed-zero border.</summary>
    /// <param name="basis">Nine stored row-vector left basis ranges.</param>
    /// <param name="translation">Three stored left translation ranges.</param>
    /// <param name="parent">Sixteen stored affine right ranges.</param>
    /// <returns>Separately stored output ranges.</returns>
    private static Bound[] ComposeSseAffine(ReadOnlySpan<Bound> basis, IReadOnlyList<Bound> translation,
        IReadOnlyList<Bound> parent)
    {
        var result = new Bound[16];
        for (var row = 0; row < 3; row++)
        {
            for (var column = 0; column < 4; column++)
            {
                var first = SseMultiply(basis[row * 3], parent[column]);
                var second = SseMultiply(basis[row * 3 + 1], parent[4 + column]);
                var third = SseMultiply(basis[row * 3 + 2], parent[8 + column]);
                result[row * 4 + column] = SseAdd(SseAdd(first, second), third);
            }
        }

        for (var column = 0; column < 4; column++)
        {
            var first = SseMultiply(translation[0], parent[column]);
            var second = SseMultiply(translation[1], parent[4 + column]);
            var third = SseMultiply(translation[2], parent[8 + column]);
            result[12 + column] = SseAdd(SseAdd(SseAdd(first, second), parent[12 + column]), third);
        }

        return result;
    }

    /// <summary>Encloses the row-vector SSE quaternion polynomial with each operation stored separately.</summary>
    /// <param name="rotation">Four stored raw quaternion ranges.</param>
    /// <param name="result">Nine private output ranges.</param>
    private static void SseRotation(ReadOnlySpan<Bound> rotation, Span<Bound> result)
    {
        var xx = SseDoubledSquare(rotation[0]);
        var yy = SseDoubledSquare(rotation[1]);
        var zz = SseDoubledSquare(rotation[2]);
        var xy = SseDoubledProduct(rotation[1], rotation[0]);
        var xz = SseDoubledProduct(rotation[0], rotation[2]);
        var yz = SseDoubledProduct(rotation[2], rotation[1]);
        var xw = SseDoubledProduct(rotation[0], rotation[3]);
        var yw = SseDoubledProduct(rotation[3], rotation[1]);
        var zw = SseDoubledProduct(rotation[3], rotation[2]);
        var one = Bound.Exact(1);
        result[0] = SseSubtract(one, SseAdd(zz, yy));
        result[1] = SseAdd(xy, zw);
        result[2] = SseSubtract(xz, yw);
        result[3] = SseSubtract(xy, zw);
        result[4] = SseSubtract(one, SseAdd(xx, zz));
        result[5] = SseAdd(yz, xw);
        result[6] = SseAdd(xz, yw);
        result[7] = SseSubtract(yz, xw);
        result[8] = SseSubtract(one, SseAdd(xx, yy));
    }

    /// <summary>Retains self-product correlation before two separate binary32 stores.</summary>
    private static Bound SseDoubledSquare(Bound value)
    {
        var product = Arithmetic.Store(new Arithmetic(SceneGranny2Precision.Pc53).Square(value));
        return SseAdd(product, product);
    }

    /// <summary>Stores the product before separately rounding its addition to itself.</summary>
    private static Bound SseDoubledProduct(Bound left, Bound right)
    {
        var product = SseMultiply(left, right);
        return SseAdd(product, product);
    }

    /// <summary>Encloses one binary32 sum using the same binary64 operation followed by storage as the runtime.</summary>
    private static Bound SseAdd(Bound left, Bound right)
    {
        return Arithmetic.Store(new Arithmetic(SceneGranny2Precision.Pc53).Add(left, right));
    }

    /// <summary>Encloses one independently stored binary32 difference.</summary>
    private static Bound SseSubtract(Bound left, Bound right)
    {
        return Arithmetic.Store(new Arithmetic(SceneGranny2Precision.Pc53).Subtract(left, right));
    }

    /// <summary>Encloses one independently stored binary32 product with gradual underflow.</summary>
    private static Bound SseMultiply(Bound left, Bound right)
    {
        return Arithmetic.Store(new Arithmetic(SceneGranny2Precision.Pc53).Multiply(left, right));
    }
}
