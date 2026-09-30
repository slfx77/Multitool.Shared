// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Node = Slfx77.Multitool.Core.Models.Export.SceneGranny1SrtCertificateTerm;
using Scalar = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;
using Arithmetic = Slfx77.Multitool.Core.Models.Export.SceneGranny1SrtCertificateArithmetic;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Encloses the full qualified SRT composition graph with the sampler's individual arithmetic and store order.</summary>
internal ref struct SceneGranny1SrtCertificateMath
{
    private SceneGranny1SrtCertificateTrace _trace;

    /// <summary>Retains caller-owned fixed-capacity scratch for the optional correlated error certificate.</summary>
    /// <param name="steps">Scratch that cannot escape this single source interval evaluation.</param>
    private SceneGranny1SrtCertificateMath(Span<SceneGranny1SrtCertificateTraceStep> steps)
    {
        _trace = new SceneGranny1SrtCertificateTrace(steps);
    }

    /// <summary>Builds all row-vector local matrix lanes in private fixed-size storage.</summary>
    /// <param name="source">Raw source channels and the actual prepared Float32 rest mapping.</param>
    /// <param name="start">Inclusive stable-selector source start.</param>
    /// <param name="stop">Inclusive stable-selector source stop.</param>
    /// <param name="matrix">Sixteen private row-major lane outputs.</param>
    /// <param name="token">Cancels between bounded arithmetic stages and before publication.</param>
    /// <remarks>
    /// After the ordinary proof, one sequential optional graph removes only the common caller-time error.
    /// For the full exact-real matrix f and native execution g, |g(Float32(t)) - f(t)| is bounded by the
    /// zero-caller-error graph plus sup|f'| times the one time-store allowance. Monotonic rounding keeps both times
    /// within the original Float32 endpoint domain, whose source selectors were already proved stable. Every
    /// coefficient, normalization, mapping, scale/shear and final matrix operation retains its original rounding.
    /// The matrix derivatives and reference are never replaced, and each valid alternative only reduces Error.
    /// Existing fixed scratch is reused after the first trace is fully consumed; this does not retain two graphs.
    /// </remarks>
    internal static void Enclose(SceneGranny1SrtCurve source, float start, float stop, Span<Scalar> matrix,
        CancellationToken token)
    {
        Span<SceneGranny1SrtCertificateTraceStep> steps = stackalloc SceneGranny1SrtCertificateTraceStep[SceneGranny1SrtCertificateTrace.Capacity];
        Span<SceneClockInterval> adjoints = stackalloc SceneClockInterval[SceneGranny1SrtCertificateTrace.Capacity];
        Span<Node> values = stackalloc Node[16];
        var graph = new SceneGranny1SrtCertificateMath(steps);
        graph.Evaluate(source, start, stop, values, null, token);
        for (var lane = 0; lane < 16; lane++)
        {
            token.ThrowIfCancellationRequested();
            matrix[lane] = graph._trace.Refine(values[lane], adjoints);
        }
        var time = SceneGranny1SrtCertificateTime.Enclose(start, stop);
        if (time.Error <= 0 || !time.IsFinite) return;
        try
        {
            // Every rounded caller time remains in the same Float32 endpoint interval. The first pass proved
            // each source selector stable there. Reuse the scratch only after all first-pass terms are consumed.
            graph = new SceneGranny1SrtCertificateMath(steps);
            var storedTime = new Scalar(time.Value, time.First, time.Second, 0);
            graph.Evaluate(source, start, stop, values, storedTime, token);
            for (var lane = 0; lane < 16; lane++)
            {
                token.ThrowIfCancellationRequested();
                var original = matrix[lane];
                var stored = graph._trace.Refine(values[lane], adjoints);
                if (!original.IsFinite || !stored.IsFinite) continue;
                var displacement = Math.BitIncrement(original.First.Magnitude() * time.Error);
                var error = Math.BitIncrement(stored.Error + displacement);
                matrix[lane] = new Scalar(original.Value, original.First, original.Second, Math.Min(original.Error, error));
            }
        }
        catch (NotSupportedException)
        {
            // This is an optional alternative certificate; finite first-pass lane bounds remain valid.
        }
    }

    /// <summary>Evaluates the same expression using only its independently valid scalar bounds.</summary>
    /// <param name="source">The unchanged qualified source and mapping.</param>
    /// <param name="start">The inclusive stable-selector start.</param>
    /// <param name="stop">The inclusive stable-selector stop.</param>
    /// <param name="matrix">Sixteen original scalar certificates.</param>
    /// <param name="token">Cancels between fixed-size expression stages.</param>
    /// <remarks>This is the empty-trace fallback and permits exact reference/derivative invariance checks.</remarks>
    internal static void EncloseScalar(SceneGranny1SrtCurve source, float start, float stop, Span<Scalar> matrix,
        CancellationToken token)
    {
        Span<Node> values = stackalloc Node[16];
        var graph = new SceneGranny1SrtCertificateMath([]);
        graph.Evaluate(source, start, stop, values, null, token);
        for (var lane = 0; lane < 16; lane++) matrix[lane] = values[lane].Taylor;
    }

    /// <summary>Executes the existing Taylor graph once while recording the same native operations for error correlation.</summary>
    /// <param name="source">The unchanged qualified source and mapping.</param>
    /// <param name="start">The inclusive stable-selector start.</param>
    /// <param name="stop">The inclusive stable-selector stop.</param>
    /// <param name="matrix">Sixteen private output terms.</param>
    /// <param name="suppliedTime">Null for the ordinary caller proof, or the same parameter with caller-store error removed.</param>
    /// <param name="token">Cancels between fixed-size expression stages.</param>
    private void Evaluate(SceneGranny1SrtCurve source, float start, float stop, scoped Span<Node> matrix,
        Scalar? suppliedTime, CancellationToken token)
    {
        Span<Node> position = stackalloc Node[3];
        Span<Node> rotation = stackalloc Node[4];
        Span<Node> scale = stackalloc Node[9];
        position.Fill(Node.Constant(0));
        rotation.Fill(Node.Constant(0));
        rotation[3] = Node.Constant(1);
        ReadColumnMatrix(Matrix4x4.Identity, scale);
        if (source.Translation is { } translation)
            ReadCurve(translation, start, stop, suppliedTime, position);
        token.ThrowIfCancellationRequested();
        if (source.Rotation is { } orientation)
        {
            ReadCurve(orientation, start, stop, suppliedTime, rotation);
            Normalize(rotation, composed: false);
        }
        if (source.ScaleRows.Count != 0)
        {
            Span<Node> rows = stackalloc Node[9];
            for (var row = 0; row < 3; row++)
            {
                token.ThrowIfCancellationRequested();
                ReadCurve(source.ScaleRows[row], start, stop, suppliedTime, rows.Slice(row * 3, 3));
            }
            Transpose(rows, scale);
        }
        token.ThrowIfCancellationRequested();
        Compose(source.Mapping, position, rotation, scale);
        token.ThrowIfCancellationRequested();
        Normalize(rotation, composed: false);
        Span<Node> rotationMatrix = stackalloc Node[9];
        Span<Node> geometry = stackalloc Node[9];
        RotationMatrix(rotation, rotationMatrix);
        MatrixProduct(rotationMatrix, scale, geometry, [0, 1, 2, 0, 1, 2, 0, 1, 2]);
        matrix.Fill(Node.Constant(0));
        for (var row = 0; row < 3; row++)
        {
            for (var column = 0; column < 3; column++) matrix[row * 4 + column] = geometry[column * 3 + row];
            matrix[12 + row] = position[row];
        }
        matrix[15] = Node.Constant(1);
        token.ThrowIfCancellationRequested();
    }

    /// <summary>Composes sampled SRT with the unchanged prepared mapping, including its full shear correction.</summary>
    /// <param name="mapping">Exact prepared Float32 source constants.</param>
    /// <param name="position">Three sampled position nodes, replaced with composed output.</param>
    /// <param name="rotation">Four sampled quaternion nodes, replaced with the composed nonunit quaternion.</param>
    /// <param name="scale">Nine sampled native column-layout scale nodes, replaced with corrected scale/shear.</param>
    private void Compose(SceneGrannySrt mapping, scoped Span<Node> position, scoped Span<Node> rotation, scoped Span<Node> scale)
    {
        Span<Node> mapRotation = stackalloc Node[4];
        ReadRotation(mapping.Rotation, mapRotation);
        ComposeRotation(rotation, mapRotation);
        Span<Node> composedMatrix = stackalloc Node[9];
        Span<Node> mapMatrix = stackalloc Node[9];
        Span<Node> mapScale = stackalloc Node[9];
        Span<Node> temporary = stackalloc Node[9];
        Span<Node> middle = stackalloc Node[9];
        Span<Node> transpose = stackalloc Node[9];
        RotationMatrix(rotation, composedMatrix);
        RotationMatrix(mapRotation, mapMatrix);
        ReadColumnMatrix(mapping.ScaleShear, mapScale);
        MatrixProduct(composedMatrix, scale, temporary, [1, 2, 0, 1, 2, 0, 1, 0, 2]);
        MatrixProduct(mapScale, temporary, middle, [0, 1, 2, 0, 2, 1, 2, 1, 0]);
        Transpose(composedMatrix, transpose);
        MatrixProduct(transpose, middle, scale, [0, 1, 2, 0, 2, 1, 2, 1, 0]);
        Span<Node> intermediate = stackalloc Node[3];
        Apply(mapScale, position, intermediate);
        Apply(mapMatrix, intermediate, position);
        position[0] = Store(Add(Node.Constant(mapping.Translation.X), position[0]));
        position[1] = Store(Add(Node.Constant(mapping.Translation.Y), position[1]));
        position[2] = Store(Add(Node.Constant(mapping.Translation.Z), position[2]));
    }

    /// <summary>Preserves composed quaternion xyz spills and its reversed scalar normalization sum.</summary>
    /// <param name="source">Four source quaternion nodes, replaced after all original operands are captured.</param>
    /// <param name="mapping">Four original mapping quaternion constants.</param>
    private void ComposeRotation(scoped Span<Node> source, scoped ReadOnlySpan<Node> mapping)
    {
        var ax = source[0]; var ay = source[1]; var az = source[2]; var aw = source[3];
        var bx = mapping[0]; var by = mapping[1]; var bz = mapping[2]; var bw = mapping[3];
        var x = Store(Add(Add(Subtract(Multiply(az, by), Multiply(ay, bz)), Multiply(ax, bw)), Multiply(aw, bx)));
        var y = Store(Add(Add(Subtract(Multiply(ax, bz), Multiply(az, bx)), Multiply(ay, bw)), Multiply(aw, by)));
        var z = Store(Add(Add(Subtract(Multiply(ay, bx), Multiply(ax, by)), Multiply(az, bw)), Multiply(aw, bz)));
        var w = Subtract(Multiply(aw, bw), Add(Add(Multiply(ax, bx), Multiply(az, bz)), Multiply(ay, by)));
        source[0] = x; source[1] = y; source[2] = z; source[3] = w;
        Normalize(source, composed: true);
    }

    /// <summary>Builds the unrenormalized quaternion matrix with exactly the four native partial-product stores.</summary>
    /// <param name="rotation">Four original XYZW nodes.</param>
    /// <param name="result">Nine private column-layout matrix nodes.</param>
    private void RotationMatrix(scoped ReadOnlySpan<Node> rotation, scoped Span<Node> result)
    {
        var x = rotation[0]; var y = rotation[1]; var z = rotation[2]; var w = rotation[3];
        var xx = Multiply(x, x); var yy = Multiply(y, y); var zz = Multiply(z, z);
        var xy = Multiply(x, y); var zw = Multiply(z, w);
        var xz = Store(Multiply(x, z)); var yz = Store(Multiply(y, z));
        var xw = Store(Multiply(x, w)); var yw = Store(Multiply(y, w));
        var one = Node.Constant(1); var two = Node.Constant(2);
        result[0] = Store(Subtract(one, Multiply(two, Add(yy, zz))));
        result[1] = Store(Multiply(two, Subtract(xy, zw)));
        result[2] = Store(Multiply(two, Add(yw, xz)));
        result[3] = Store(Multiply(two, Add(zw, xy)));
        result[4] = Store(Subtract(one, Multiply(two, Add(zz, xx))));
        result[5] = Store(Multiply(two, Subtract(yz, xw)));
        result[6] = Store(Multiply(two, Subtract(xz, yw)));
        result[7] = Store(Multiply(two, Add(xw, yz)));
        result[8] = Store(Subtract(one, Multiply(two, Add(yy, xx))));
    }

    /// <summary>Multiplies three-by-three matrices with the native per-column reduction order and final stores.</summary>
    /// <param name="left">Nine left operand nodes.</param>
    /// <param name="right">Nine right operand nodes.</param>
    /// <param name="result">Nine separate output nodes.</param>
    /// <param name="order">Three independent three-index reduction permutations.</param>
    private void MatrixProduct(scoped ReadOnlySpan<Node> left, scoped ReadOnlySpan<Node> right, scoped Span<Node> result,
        scoped ReadOnlySpan<int> order)
    {
        for (var row = 0; row < 3; row++)
        {
            for (var column = 0; column < 3; column++)
            {
                var first = order[column * 3]; var second = order[column * 3 + 1]; var third = order[column * 3 + 2];
                result[row * 3 + column] = Store(Add(Add(Multiply(left[row * 3 + first], right[first * 3 + column]),
                    Multiply(left[row * 3 + second], right[second * 3 + column])),
                    Multiply(left[row * 3 + third], right[third * 3 + column])));
            }
        }
    }

    /// <summary>Applies a three-by-three matrix using the native (z+y)+x position reduction.</summary>
    /// <param name="matrix">Nine column-layout nodes.</param>
    /// <param name="position">Three input position nodes.</param>
    /// <param name="result">Three separate output nodes.</param>
    private void Apply(scoped ReadOnlySpan<Node> matrix, scoped ReadOnlySpan<Node> position, scoped Span<Node> result)
    {
        for (var row = 0; row < 3; row++)
        {
            result[row] = Store(Add(Add(Multiply(position[2], matrix[row * 3 + 2]),
                Multiply(position[1], matrix[row * 3 + 1])), Multiply(position[0], matrix[row * 3])));
        }
    }

    /// <summary>Copies exact Float32 mapping quaternion components without renormalization.</summary>
    /// <param name="value">The prepared mapping quaternion.</param>
    /// <param name="result">Four constant output nodes.</param>
    private static void ReadRotation(Quaternion value, Span<Node> result)
    {
        result[0] = Node.Constant(value.X); result[1] = Node.Constant(value.Y);
        result[2] = Node.Constant(value.Z); result[3] = Node.Constant(value.W);
    }

    /// <summary>Transposes exact row-vector source matrix constants into native column-layout scratch.</summary>
    /// <param name="value">The complete original scale/shear matrix.</param>
    /// <param name="result">Nine exact constant nodes.</param>
    private static void ReadColumnMatrix(Matrix4x4 value, Span<Node> result)
    {
        result[0] = Node.Constant(value.M11); result[1] = Node.Constant(value.M21); result[2] = Node.Constant(value.M31);
        result[3] = Node.Constant(value.M12); result[4] = Node.Constant(value.M22); result[5] = Node.Constant(value.M32);
        result[6] = Node.Constant(value.M13); result[7] = Node.Constant(value.M23); result[8] = Node.Constant(value.M33);
    }

    /// <summary>Transposes separate fixed-size node arrays without arithmetic or new rounding charges.</summary>
    /// <param name="source">Nine original nodes.</param>
    /// <param name="destination">Nine separate output nodes.</param>
    private static void Transpose(ReadOnlySpan<Node> source, Span<Node> destination)
    {
        for (var row = 0; row < 3; row++)
        {
            for (var column = 0; column < 3; column++) destination[row * 3 + column] = source[column * 3 + row];
        }
    }

    /// <summary>Records unchanged native normalization and then applies the independently valid scalar refinement.</summary>
    /// <param name="rotation">The four original quaternion expression terms.</param>
    /// <param name="composed">Selects the native WZYX sum after quaternion composition.</param>
    private void Normalize(scoped Span<Node> rotation, bool composed)
    {
        Span<Scalar> scalar = stackalloc Scalar[4];
        for (var lane = 0; lane < 4; lane++) scalar[lane] = rotation[lane].Taylor;
        Node sum;
        if (composed)
            sum = Add(Add(Add(Multiply(rotation[3], rotation[3]), Multiply(rotation[2], rotation[2])),
                Multiply(rotation[1], rotation[1])), Multiply(rotation[0], rotation[0]));
        else
            sum = Add(Add(Add(Multiply(rotation[0], rotation[0]), Multiply(rotation[1], rotation[1])),
                Multiply(rotation[2], rotation[2])), Multiply(rotation[3], rotation[3]));
        var factor = Multiply(Subtract(Node.Constant(3), sum), Node.Constant(.5));
        for (var lane = 0; lane < 4; lane++) rotation[lane] = Store(Multiply(rotation[lane], factor));
        if (composed) SceneGranny1SrtCertificateNormalization.ApplyComposed(scalar);
        else SceneGranny1SrtCertificateNormalization.Apply(scalar);
        for (var lane = 0; lane < 4; lane++) rotation[lane] = new Node(scalar[lane], rotation[lane].Index);
    }

    /// <summary>Retains numeric source bounds without changing their interpolation, time store or original controls.</summary>
    /// <param name="curve">One immutable original numeric channel.</param>
    /// <param name="start">The inclusive stable-selector start.</param>
    /// <param name="stop">The inclusive stable-selector stop.</param>
    /// <param name="suppliedTime">An explicit stored-time proof for the optional pass, or null to retain caller-time rounding.</param>
    /// <param name="result">Three or four private source terms.</param>
    private void ReadCurve(SceneGrannyCurve curve, float start, float stop, Scalar? suppliedTime, scoped Span<Node> result)
    {
        if (suppliedTime is { } time)
            SceneGranny1SrtCertificateCurveTrace.Enclose(ref _trace, curve, start, stop, time, result);
        else
            SceneGranny1SrtCertificateCurveTrace.EncloseCallerTime(ref _trace, curve, start, stop, result);
    }

    /// <summary>Records exactly one qualified addition while retaining its original Taylor result.</summary>
    /// <param name="first">The first source term.</param><param name="second">The second source term.</param>
    /// <returns>The unchanged sum and its optional trace identity.</returns>
    private Node Add(Node first, Node second) => _trace.Sum(first, second, Arithmetic.Add(first.Taylor, second.Taylor), false);

    /// <summary>Records exactly one qualified subtraction while retaining its original Taylor result.</summary>
    /// <param name="first">The minuend.</param><param name="second">The subtrahend.</param>
    /// <returns>The unchanged difference and its optional trace identity.</returns>
    private Node Subtract(Node first, Node second) => _trace.Sum(first, second, Arithmetic.Subtract(first.Taylor, second.Taylor), true);

    /// <summary>Records exactly one qualified multiplication, including repeated use of the same source term.</summary>
    /// <param name="first">The first factor.</param><param name="second">The second factor.</param>
    /// <returns>The unchanged product and its optional trace identity.</returns>
    private Node Multiply(Node first, Node second) => _trace.Product(first, second, Arithmetic.Multiply(first.Taylor, second.Taylor));

    /// <summary>Records exactly one native Float32 store without changing the original scalar admission.</summary>
    /// <param name="value">The original unstored term.</param>
    /// <returns>The unchanged stored node and its optional trace identity.</returns>
    private Node Store(Node value) => _trace.Store(value, Arithmetic.Store(value.Taylor));
}
