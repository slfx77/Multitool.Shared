// SPDX-License-Identifier: 0BSD

using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using System.Numerics;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;
using static Slfx77.Multitool.Core.Models.Export.SceneGranny2ImageRefinement;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Carries reference derivatives and native arithmetic losses through qualified Granny 2 matrix dispatch.</summary>
/// <remarks>
///     Callers must first admit the original finite native domain, including stored frames and affine parents.
///     Frame lanes contain translation, XYZW quaternion and nine row-major scale/shear components. Matrix lanes
///     are row-major. Reference derivatives retain the caller's shared parameter; no quaternion normalization,
///     generic matrix reduction, FMA, flush-to-zero policy or inferred clock is introduced. Every operation takes
///     constant time and scratch space, and publishes all sixteen output lanes only after successful completion.
/// </remarks>
internal static class SceneGranny2TransformTaylor
{
    /// <summary>Builds the public local composite using x87 operations and the original partial Float32 spills.</summary>
    /// <param name="frame">Sixteen admitted translation, quaternion and scale/shear certificates.</param>
    /// <param name="flags">The retained native mask; this operation consults only scale/shear.</param>
    /// <param name="precision">The qualified x87 operation precision.</param>
    /// <param name="destination">At least sixteen lanes; trailing lanes remain unchanged.</param>
    /// <param name="token">Cancels validation and atomic publication.</param>
    /// <exception cref="ArgumentException">An input or destination has fewer than sixteen lanes.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Flags or precision are undefined.</exception>
    /// <exception cref="NotSupportedException">An input or computed certificate is nonfinite.</exception>
    /// <exception cref="OperationCanceledException">No partial output is published.</exception>
    internal static void BuildLocalComposite(ReadOnlySpan<Node> frame, SceneGranny2TransformComponents flags,
        SceneGranny2Precision precision, Span<Node> destination, CancellationToken token)
    {
        Validate(frame, destination.Length, flags, precision, token);
        Span<Node> result = stackalloc Node[16];
        BuildComposite(frame, flags, precision, result);
        Publish(result, destination, token);
    }

    /// <summary>Preserves full, translation-only, copy and SSE native world-composition branches.</summary>
    /// <param name="frame">Sixteen admitted stored-frame certificates.</param>
    /// <param name="flags">The unchanged native three-bit component mask.</param>
    /// <param name="precision">The x87 precision; SSE operations remain explicitly stored Float32.</param>
    /// <param name="parent">Sixteen admitted affine parent certificates on the same reference parameter.</param>
    /// <param name="destination">At least sixteen lanes; trailing lanes remain unchanged.</param>
    /// <param name="token">Cancels input validation and atomic publication.</param>
    /// <exception cref="ArgumentException">An input or destination has fewer than sixteen lanes.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Flags or precision are undefined.</exception>
    /// <exception cref="NotSupportedException">A complete finite certificate cannot be produced.</exception>
    /// <exception cref="OperationCanceledException">No partial output is published.</exception>
    internal static void ComposeWorld(ReadOnlySpan<Node> frame, SceneGranny2TransformComponents flags,
        SceneGranny2Precision precision, ReadOnlySpan<Node> parent, Span<Node> destination, CancellationToken token)
    {
        Validate(frame, destination.Length, flags, precision, token);
        ValidateLanes(parent);
        Span<Node> result = stackalloc Node[16];
        if ((flags & SceneGranny2TransformComponents.ScaleShear) != 0)
        {
            Span<Node> composite = stackalloc Node[16];
            BuildComposite(frame, flags, precision, composite);
            ComposeFull(composite, parent, precision, result);
        }
        else if (flags == SceneGranny2TransformComponents.Translation)
        {
            parent[..16].CopyTo(result);
            result[12] = TranslationLane(frame[..3], parent, 0, 0, 2, 1, precision);
            result[13] = TranslationLane(frame[..3], parent, 1, 2, 1, 0, precision);
            result[14] = TranslationLane(frame[..3], parent, 2, 0, 2, 1, precision);
        }
        else if (flags == SceneGranny2TransformComponents.None)
        {
            parent[..16].CopyTo(result);
        }
        else
        {
            Span<Node> rotation = stackalloc Node[9];
            SseRotation(frame.Slice(3, 4), rotation);
            ComposeSseAffine(rotation, frame[..3], parent, result);
        }

        Publish(result, destination, token);
    }

    /// <summary>Copies the original SSE rotation graph with all inherited component and native operation errors.</summary>
    /// <param name="rotation">Exactly four admitted finalized quaternion certificates.</param>
    /// <param name="destination">Exactly nine row-major coefficient lanes, atomically published.</param>
    /// <param name="token">Cancels validation, execution and publication.</param>
    /// <exception cref="ArgumentException">A quaternion or basis span has the wrong cardinality.</exception>
    /// <exception cref="NotSupportedException">An input or source operation cannot be enclosed finitely.</exception>
    /// <exception cref="OperationCanceledException">No partial basis is published.</exception>
    /// <remarks>
    ///     This O(1) wrapper reuses the same separately stored products, doubling and sums as ComposeWorld.
    ///     It neither normalizes the quaternion nor substitutes the different x87 local-composite expression.
    /// </remarks>
    internal static void CopySseRotation(ReadOnlySpan<Node> rotation, Span<Node> destination, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (rotation.Length != 4 || destination.Length != 9)
        {
            throw new ArgumentException("An SSE rotation requires four quaternion and nine basis lanes.");
        }

        foreach (var lane in rotation)
        {
            lane.RequireFinite();
        }

        Span<Node> result = stackalloc Node[9];
        SseRotation(rotation, result);
        foreach (var lane in result)
        {
            lane.RequireFinite();
        }

        token.ThrowIfCancellationRequested();
        result.CopyTo(destination);
    }

    /// <summary>Separates reused doubled-product errors from the complete terminal SSE operations.</summary>
    /// <param name="stored">Four actual stored quaternion images, without recharging their incoming uncertainty.</param>
    /// <param name="productErrors">Nine errors in xx, yy, zz, xy, xz, yz, xw, yw, zw order, published together.</param>
    /// <param name="terminalErrors">Nine row-major terminal errors, published with the product errors.</param>
    /// <param name="token">Cancels fixed-size evaluation and atomic publication.</param>
    /// <returns>False when this optional separation cannot enclose every original operation finitely.</returns>
    /// <exception cref="ArgumentException">A span has the wrong shape or the destinations overlap.</exception>
    /// <exception cref="OperationCanceledException">Neither destination is changed.</exception>
    /// <remarks>
    ///     The caller retains the complete original SSE basis proof. Each actual doubled-product image is
    ///     reseeded with zero incoming error before the same terminal graph executes. Thus its shared product
    ///     residual is counted once per signed contraction, while both diagonal operations and every terminal
    ///     store remain independently bounded. No absolute error bounds are subtracted.
    /// </remarks>
    internal static bool TryCopySseProductErrors(ReadOnlySpan<Bound> stored, Span<double> productErrors,
        Span<double> terminalErrors, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (stored.Length != 4 || productErrors.Length != 9 || terminalErrors.Length != 9 ||
            productErrors.Overlaps(terminalErrors))
        {
            throw new ArgumentException("Separated SSE errors require four inputs and two disjoint nine-lane outputs.");
        }

        Span<Node> inputs = stackalloc Node[4];
        Span<Node> products = stackalloc Node[9];
        Span<Node> terminal = stackalloc Node[9];
        Span<double> completedProducts = stackalloc double[9];
        Span<double> completedTerminal = stackalloc double[9];
        try
        {
            for (var lane = 0; lane < inputs.Length; lane++)
            {
                inputs[lane] = ExactImage(stored[lane]);
                inputs[lane].RequireFinite();
            }

            SseRotationProducts(inputs, products);
            for (var lane = 0; lane < products.Length; lane++)
            {
                token.ThrowIfCancellationRequested();
                var product = products[lane];
                product.RequireFinite();
                completedProducts[lane] = product.Error;
                products[lane] = ExactImage(
                    Bound.FromBounds(product.LowInclusive, product.HighInclusive));
            }

            SseRotationBasis(products, terminal);
            for (var lane = 0; lane < terminal.Length; lane++)
            {
                terminal[lane].RequireFinite();
                completedTerminal[lane] = terminal[lane].Error;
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

        token.ThrowIfCancellationRequested();
        completedProducts.CopyTo(productErrors);
        completedTerminal.CopyTo(terminalErrors);
        return true;
    }

    /// <summary>Retains the original inverse bind and native scale-bit dispatch when forming a skin palette matrix.</summary>
    /// <param name="inverseBind">The original finite affine inverse bind, without reconstruction.</param>
    /// <param name="world">Sixteen admitted stored-world certificates.</param>
    /// <param name="flags">The current source frame's native component mask.</param>
    /// <param name="precision">The qualified x87 precision for the scale/shear branch.</param>
    /// <param name="destination">At least sixteen output lanes; trailing lanes remain unchanged.</param>
    /// <param name="token">Cancels validation and atomic publication.</param>
    /// <exception cref="ArgumentException">A matrix is nonaffine or nonfinite, or a span is too short.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Flags or precision are undefined.</exception>
    /// <exception cref="NotSupportedException">A complete finite certificate cannot be produced.</exception>
    /// <exception cref="OperationCanceledException">No partial output is published.</exception>
    internal static void ComposeSkinMatrix(Matrix4x4 inverseBind, ReadOnlySpan<Node> world,
        SceneGranny2TransformComponents flags, SceneGranny2Precision precision, Span<Node> destination,
        CancellationToken token)
    {
        Validate(world, destination.Length, flags, precision, token);
        if (!SceneValidation.IsFiniteAffine(inverseBind))
        {
            throw new ArgumentException("A finite affine original inverse bind is required.", nameof(inverseBind));
        }

        Span<Node> bind = stackalloc Node[16];
        for (var lane = 0; lane < bind.Length; lane++)
        {
            bind[lane] = Node.Constant(inverseBind[lane / 4, lane % 4]);
        }

        Span<Node> result = stackalloc Node[16];
        if ((flags & SceneGranny2TransformComponents.ScaleShear) != 0)
        {
            ComposeFull(bind, world, precision, result);
        }
        else
        {
            Span<Node> basis = stackalloc Node[9];
            for (var row = 0; row < 3; row++)
            {
                bind.Slice(row * 4, 3).CopyTo(basis.Slice(row * 3, 3));
            }

            ComposeSseAffine(basis, bind.Slice(12, 3), world, result);
        }

        Publish(result, destination, token);
    }

    /// <summary>Validates all lanes and policy values before any native flag shortcut.</summary>
    /// <param name="input">The complete frame or matrix.</param>
    /// <param name="capacity">Available output lanes.</param>
    /// <param name="flags">The retained native mask.</param>
    /// <param name="precision">The x87 policy.</param>
    /// <param name="token">Cancellation before validation.</param>
    private static void Validate(ReadOnlySpan<Node> input, int capacity, SceneGranny2TransformComponents flags,
        SceneGranny2Precision precision, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (capacity < 16)
        {
            throw new ArgumentException("A native matrix destination requires sixteen lanes.", nameof(capacity));
        }

        ValidateLanes(input);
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
    }

    /// <summary>Requires all sixteen admitted input certificates, including unused components, to remain finite.</summary>
    /// <param name="input">A complete private or caller-owned input span.</param>
    private static void ValidateLanes(ReadOnlySpan<Node> input)
    {
        if (input.Length < 16)
        {
            throw new ArgumentException("A native transform input requires sixteen lanes.", nameof(input));
        }

        foreach (var lane in input[..16])
        {
            lane.RequireFinite();
        }
    }

    /// <summary>Checks complete output and cancellation before the sole caller-visible write.</summary>
    /// <param name="result">Sixteen privately computed matrix lanes.</param>
    /// <param name="destination">The caller destination.</param>
    /// <param name="token">Cancellation before atomic publication.</param>
    private static void Publish(ReadOnlySpan<Node> result, Span<Node> destination, CancellationToken token)
    {
        foreach (var lane in result)
        {
            lane.RequireFinite();
        }

        token.ThrowIfCancellationRequested();
        result.CopyTo(destination);
    }

    /// <summary>Builds and transpose-packs the native x87 column block with copied translation and literal borders.</summary>
    /// <param name="frame">Sixteen admitted frame lanes.</param>
    /// <param name="flags">Native scale/shear dispatch.</param>
    /// <param name="precision">The retained x87 policy.</param>
    /// <param name="result">Private row-major output.</param>
    private static void BuildComposite(ReadOnlySpan<Node> frame, SceneGranny2TransformComponents flags,
        SceneGranny2Precision precision, Span<Node> result)
    {
        Span<Node> rotation = stackalloc Node[9];
        X87Rotation(frame.Slice(3, 4), precision, rotation);
        Span<Node> block = stackalloc Node[9];
        if ((flags & SceneGranny2TransformComponents.ScaleShear) != 0)
        {
            Span<Node> scale = stackalloc Node[9];
            for (var row = 0; row < 3; row++)
            for (var column = 0; column < 3; column++)
            {
                scale[row * 3 + column] = frame[7 + column * 3 + row];
            }

            X87Product(rotation, scale, 3, precision, block);
        }
        else
        {
            rotation.CopyTo(block);
        }

        for (var row = 0; row < 3; row++)
        {
            for (var column = 0; column < 3; column++)
            {
                result[row * 4 + column] = block[column * 3 + row];
            }

            result[row * 4 + 3] = Node.Constant(0);
        }

        frame[..3].CopyTo(result.Slice(12, 3));
        result[15] = Node.Constant(1);
    }

    /// <summary>Retains the x87 quaternion polynomial's four partial stores and nine final stores.</summary>
    /// <param name="q">Unchanged XYZW certificates.</param>
    /// <param name="precision">The source x87 policy.</param>
    /// <param name="result">Nine native column-block lanes.</param>
    private static void X87Rotation(ReadOnlySpan<Node> q, SceneGranny2Precision precision, Span<Node> result)
    {
        var xx = Multiply(q[0], q[0], precision);
        var yy = Multiply(q[1], q[1], precision);
        var zz = Multiply(q[2], q[2], precision);
        var xy = Multiply(q[1], q[0], precision);
        var xz = Store(Multiply(q[2], q[0], precision));
        var yz = Store(Multiply(q[2], q[1], precision));
        var xw = Store(Multiply(q[3], q[0], precision));
        var yw = Store(Multiply(q[1], q[3], precision));
        var zw = Multiply(q[2], q[3], precision);
        result[0] = Store(Subtract(Node.Constant(1), Twice(Add(zz, yy, precision), precision), precision));
        result[1] = Store(Twice(Subtract(xy, zw, precision), precision));
        result[2] = Store(Twice(Add(yw, xz, precision), precision));
        result[3] = Store(Twice(Add(zw, xy, precision), precision));
        result[4] = Store(Subtract(Node.Constant(1), Twice(Add(zz, xx, precision), precision), precision));
        result[5] = Store(Twice(Subtract(yz, xw, precision), precision));
        result[6] = Store(Twice(Subtract(xz, yw, precision), precision));
        result[7] = Store(Twice(Add(xw, yz, precision), precision));
        result[8] = Store(Subtract(Node.Constant(1), Twice(Add(yy, xx, precision), precision), precision));
    }

    /// <summary>Preserves each native three-term product's distinct reduction order and final Float32 store.</summary>
    /// <param name="left">The native row-packed left block.</param>
    /// <param name="right">The matching right block.</param>
    /// <param name="stride">Three for column blocks or four for row-major affine matrices.</param>
    /// <param name="precision">The retained x87 policy.</param>
    /// <param name="result">Separate private output.</param>
    private static void X87Product(ReadOnlySpan<Node> left, ReadOnlySpan<Node> right, int stride,
        SceneGranny2Precision precision, Span<Node> result)
    {
        ReadOnlySpan<int> order = [0, 2, 1, 1, 0, 2, 2, 1, 0, 2, 1, 0, 1, 2, 0, 2, 0, 1, 2, 1, 0, 1, 2, 0, 2, 0, 1];
        for (var row = 0; row < 3; row++)
        for (var column = 0; column < 3; column++)
        {
            var offset = (row * 3 + column) * 3;
            var a = order[offset];
            var b = order[offset + 1];
            var c = order[offset + 2];
            var first = Multiply(left[row * stride + a], right[a * stride + column], precision);
            var second = Multiply(left[row * stride + b], right[b * stride + column], precision);
            var third = Multiply(left[row * stride + c], right[c * stride + column], precision);
            result[row * stride + column] = Store(Add(Add(first, second, precision), third, precision));
        }
    }

    /// <summary>Preserves full-scale affine x87 composition and its three translation reduction orders.</summary>
    /// <param name="local">The admitted stored local matrix.</param>
    /// <param name="parent">The admitted stored parent.</param>
    /// <param name="precision">The x87 operation policy.</param>
    /// <param name="result">Private row-major output.</param>
    private static void ComposeFull(ReadOnlySpan<Node> local, ReadOnlySpan<Node> parent,
        SceneGranny2Precision precision, Span<Node> result)
    {
        X87Product(local, parent, 4, precision, result);
        result[3] = result[7] = result[11] = Node.Constant(0);
        result[12] = TranslationLane(local.Slice(12, 3), parent, 0, 2, 0, 1, precision);
        result[13] = TranslationLane(local.Slice(12, 3), parent, 1, 2, 0, 1, precision);
        result[14] = TranslationLane(local.Slice(12, 3), parent, 2, 1, 2, 0, precision);
        result[15] = Node.Constant(1);
    }

    /// <summary>Applies one original x87 translation reduction before its sole final Float32 store.</summary>
    /// <param name="translation">Three stored local translation lanes.</param>
    /// <param name="parent">Stored affine parent.</param>
    /// <param name="axis">The spatial output column.</param>
    /// <param name="first">First product's row.</param>
    /// <param name="second">Second product's row.</param>
    /// <param name="third">Third product's row.</param>
    /// <param name="precision">The retained x87 operation policy.</param>
    /// <returns>The stored translated lane.</returns>
    private static Node TranslationLane(ReadOnlySpan<Node> translation, ReadOnlySpan<Node> parent, int axis,
        int first, int second, int third, SceneGranny2Precision precision)
    {
        var sum = Add(Multiply(translation[first], parent[first * 4 + axis], precision),
            Multiply(translation[second], parent[second * 4 + axis], precision), precision);
        sum = Add(sum, Multiply(translation[third], parent[third * 4 + axis], precision), precision);
        return Store(Add(sum, parent[12 + axis], precision));
    }

    /// <summary>Preserves separately stored SSE products, additions and translation-before-third-product ordering.</summary>
    /// <param name="basis">Nine stored row-vector basis lanes.</param>
    /// <param name="translation">Three stored translation lanes.</param>
    /// <param name="parent">Sixteen stored affine right-operand lanes.</param>
    /// <param name="result">Private complete output.</param>
    private static void ComposeSseAffine(ReadOnlySpan<Node> basis, ReadOnlySpan<Node> translation,
        ReadOnlySpan<Node> parent, Span<Node> result)
    {
        for (var row = 0; row < 3; row++)
        for (var column = 0; column < 4; column++)
        {
            var a = SseMultiply(basis[row * 3], parent[column]);
            var b = SseMultiply(basis[row * 3 + 1], parent[4 + column]);
            var c = SseMultiply(basis[row * 3 + 2], parent[8 + column]);
            result[row * 4 + column] = SseAdd(SseAdd(a, b), c);
        }

        for (var column = 0; column < 4; column++)
        {
            var a = SseMultiply(translation[0], parent[column]);
            var b = SseMultiply(translation[1], parent[4 + column]);
            var c = SseMultiply(translation[2], parent[8 + column]);
            result[12 + column] = SseAdd(SseAdd(SseAdd(a, b), parent[12 + column]), c);
        }
    }

    /// <summary>Retains separately doubled binary32 products in the native SSE quaternion basis.</summary>
    /// <param name="q">The unchanged stored XYZW quaternion.</param>
    /// <param name="result">Nine stored row-vector lanes.</param>
    private static void SseRotation(ReadOnlySpan<Node> q, Span<Node> result)
    {
        Span<Node> products = stackalloc Node[9];
        SseRotationProducts(q, products);
        SseRotationBasis(products, result);
    }

    /// <summary>Evaluates each reused native doubled product once, retaining the original operand order.</summary>
    /// <param name="q">The unchanged stored XYZW quaternion.</param>
    /// <param name="products">Nine certificates in xx, yy, zz, xy, xz, yz, xw, yw, zw order.</param>
    private static void SseRotationProducts(ReadOnlySpan<Node> q, Span<Node> products)
    {
        products[0] = SseDoubledProduct(q[0], q[0]);
        products[1] = SseDoubledProduct(q[1], q[1]);
        products[2] = SseDoubledProduct(q[2], q[2]);
        products[3] = SseDoubledProduct(q[1], q[0]);
        products[4] = SseDoubledProduct(q[0], q[2]);
        products[5] = SseDoubledProduct(q[2], q[1]);
        products[6] = SseDoubledProduct(q[0], q[3]);
        products[7] = SseDoubledProduct(q[3], q[1]);
        products[8] = SseDoubledProduct(q[3], q[2]);
    }

    /// <summary>Preserves every original terminal operation and store over the supplied doubled products.</summary>
    /// <param name="p">Nine doubled-product certificates in their original shared order.</param>
    /// <param name="result">Nine stored row-vector lanes.</param>
    private static void SseRotationBasis(ReadOnlySpan<Node> p, Span<Node> result)
    {
        result[0] = SseSubtract(Node.Constant(1), SseAdd(p[2], p[1]));
        result[1] = SseAdd(p[3], p[8]);
        result[2] = SseSubtract(p[4], p[7]);
        result[3] = SseSubtract(p[3], p[8]);
        result[4] = SseSubtract(Node.Constant(1), SseAdd(p[0], p[2]));
        result[5] = SseAdd(p[5], p[6]);
        result[6] = SseAdd(p[4], p[7]);
        result[7] = SseSubtract(p[5], p[6]);
        result[8] = SseSubtract(Node.Constant(1), SseAdd(p[0], p[1]));
    }

    /// <summary>Charges the original retained x87 addition.</summary>
    /// <param name="a">Left operand.</param>
    /// <param name="b">Right operand.</param>
    /// <param name="precision">Native precision.</param>
    /// <returns>The sum reference with propagated native loss.</returns>
    private static Node Add(Node a, Node b, SceneGranny2Precision precision)
    {
        return Round(a.Add(b), precision);
    }

    /// <summary>Charges the original retained x87 subtraction.</summary>
    /// <param name="a">Minuend.</param>
    /// <param name="b">Subtrahend.</param>
    /// <param name="precision">Native precision.</param>
    /// <returns>The difference reference with propagated native loss.</returns>
    private static Node Subtract(Node a, Node b, SceneGranny2Precision precision)
    {
        return Round(a.Subtract(b), precision);
    }

    /// <summary>Charges the original retained x87 multiplication.</summary>
    /// <param name="a">First factor.</param>
    /// <param name="b">Second factor.</param>
    /// <param name="precision">Native precision.</param>
    /// <returns>The product reference with propagated native loss.</returns>
    private static Node Multiply(Node a, Node b, SceneGranny2Precision precision)
    {
        return Round(a.Multiply(b), precision);
    }

    /// <summary>Retains native doubling as an addition to itself.</summary>
    /// <param name="value">The retained value.</param>
    /// <param name="precision">The native precision.</param>
    /// <returns>The doubled reference with the original addition loss.</returns>
    private static Node Twice(Node value, SceneGranny2Precision precision)
    {
        return Add(value, value, precision);
    }

    /// <summary>Charges a binary64 primitive and its separate binary32 store for SSE addition.</summary>
    /// <param name="a">First stored operand.</param>
    /// <param name="b">Second stored operand.</param>
    /// <returns>The separately stored sum certificate.</returns>
    private static Node SseAdd(Node a, Node b)
    {
        return Store(Add(a, b, SceneGranny2Precision.Pc53));
    }

    /// <summary>Charges a binary64 primitive and its separate binary32 store for SSE subtraction.</summary>
    /// <param name="a">Stored minuend.</param>
    /// <param name="b">Stored subtrahend.</param>
    /// <returns>The separately stored difference certificate.</returns>
    private static Node SseSubtract(Node a, Node b)
    {
        return Store(Subtract(a, b, SceneGranny2Precision.Pc53));
    }

    /// <summary>Charges a binary64 primitive and its separate binary32 store for SSE multiplication.</summary>
    /// <param name="a">First stored factor.</param>
    /// <param name="b">Second stored factor.</param>
    /// <returns>The separately stored product certificate.</returns>
    private static Node SseMultiply(Node a, Node b)
    {
        return Store(Multiply(a, b, SceneGranny2Precision.Pc53));
    }

    /// <summary>Stores the SSE product before its independently stored addition to itself.</summary>
    /// <param name="a">First stored factor.</param>
    /// <param name="b">Second stored factor.</param>
    /// <returns>The native doubled-product certificate.</returns>
    /// <remarks>
    ///     Doubling a stored Float32 value is exact whenever the result remains finite, including gradual
    ///     underflow values in the original source model without FTZ. The original addition and store still admit
    ///     their complete finite domain first. Only newly charged rounding is removed; the unchanged sum reference,
    ///     both derivatives and twice the carried product error remain represented.
    /// </remarks>
    private static Node SseDoubledProduct(Node a, Node b)
    {
        var product = SseMultiply(a, b);
        var unrounded = product.Add(product);
        var original = Store(Round(unrounded, SceneGranny2Precision.Pc53));
        return new Node(original.Value, original.First, original.Second, Math.Min(original.Error, unrounded.Error));
    }

    /// <summary>Charges one explicit Float32 store without changing the reference derivatives.</summary>
    /// <param name="value">The finite retained register graph.</param>
    /// <returns>A finite stored certificate.</returns>
    /// <exception cref="NotSupportedException">The widened input cannot be stored finitely.</exception>
    private static Node Store(Node value)
    {
        var result = value.StoreFloat32();
        result.RequireFinite();
        return result;
    }
}
