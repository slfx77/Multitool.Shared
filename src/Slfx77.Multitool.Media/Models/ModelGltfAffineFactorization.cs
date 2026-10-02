// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Factors a static affine matrix into two ordinary TRS nodes without dropping shear.</summary>
/// <remarks>
///     The bounded double-precision SVD uses at most 32 sweeps over three column pairs.
///     It requires a smallest-to-largest singular-value ratio of at least 1e-8. This is numerical
///     admission, not a position, normal or animation fidelity bound; consumers measure those separately.
/// </remarks>
internal static class ModelGltfAffineFactorization
{
    private const int MaximumSweeps = 32;
    private const double ColumnCorrelationTolerance = 1e-14;
    private const double RotationOrthogonalityTolerance = 1e-10;
    private const double MinimumSingularValueRatio = 1e-8;
    private const double QuaternionLengthTolerance = 1e-6;

    /// <summary>Places a proper rotation on the child and signed scale, rotation and authored translation on its parent.</summary>
    /// <param name="matrix">The original finite, exactly affine row-vector matrix.</param>
    /// <param name="child">On success, the proper U rotation with unit scale and zero translation.</param>
    /// <param name="parent">On success, signed singular values, proper V-transpose rotation and original translation.</param>
    /// <param name="maximumElementError">
    ///     The greatest absolute error over all sixteen matrix elements, multiplying
    ///     the actual float32 child and parent ToMatrix results using double accumulation. Positive infinity on failure.
    /// </param>
    /// <returns>
    ///     False for nonfinite, projective, singular, ill-conditioned, nonconvergent or unrepresentable factors.
    ///     On success, child.ToMatrix() times parent.ToMatrix() reconstructs the source within the reported element error.
    /// </returns>
    /// <remarks>
    ///     Outputs are assigned only after validation. No matrices, geometry or source owners are retained.
    ///     Reflections use signed parent scale; quaternion normalization and float32 storage are included in the measurement.
    ///     This result does not establish a bound on transformed geometry or descendants.
    /// </remarks>
    internal static bool TryFactor(Matrix4x4 matrix, out SceneTrs child, out SceneTrs parent,
        out double maximumElementError)
        => TryFactorCore(matrix, false, out child, out parent, out maximumElementError);

    /// <summary>Offers bounded rank-completed candidates for separately certified animated helper conversion.</summary>
    /// <remarks>The existing singular-value ratio chooses a candidate basis only. Small trailing values may become
    /// zero, so this does not claim exact rank or authorize publication. The animated endpoint certificate must
    /// independently bound the complete original matrix against the stored normalized factors.</remarks>
    internal static bool TryFactorAnimated(Matrix4x4 matrix, out SceneTrs child, out SceneTrs parent,
        out double maximumElementError)
        => TryFactorCore(matrix, true, out child, out parent, out maximumElementError);

    /// <summary>Offers a TRS candidate in the preceding child frame without independently choosing singular axes.</summary>
    /// <param name="matrix">The complete finite affine chord value, without dropping any original component.</param>
    /// <param name="childRotation">The preceding stored child rotation, or identity at the first key.</param>
    /// <param name="child">The unchanged child rotation with unit scale and zero translation.</param>
    /// <param name="parent">A finite nonsingular TRS candidate for the remaining map.</param>
    /// <returns>Whether candidate generation succeeds; this does not establish reconstruction or interpolation accuracy.</returns>
    /// <remarks>Decomposition may omit a residual. The caller must certify every original component and the complete
    /// helper span under its existing allowance, falling back to SVD when this candidate cannot meet that allowance.</remarks>
    internal static bool TryFactorStableAnimated(Matrix4x4 matrix, Quaternion childRotation,
        out SceneTrs child, out SceneTrs parent)
    {
        child = default;
        parent = default;
        if (!SceneAffineTransform.IsFiniteAffine(matrix)) return false;
        var basis = Matrix4x4.CreateFromQuaternion(Quaternion.Normalize(childRotation));
        var remaining = Matrix4x4.Transpose(basis) * matrix;
        if (!SceneAffineTransform.IsFiniteAffine(remaining) ||
            !Matrix4x4.Decompose(remaining, out var scale, out var rotation, out var translation)) return false;
        var maximum = Math.Max(Math.Abs((double)scale.X), Math.Max(Math.Abs((double)scale.Y), Math.Abs((double)scale.Z)));
        var minimum = Math.Min(Math.Abs((double)scale.X), Math.Min(Math.Abs((double)scale.Y), Math.Abs((double)scale.Z)));
        if (!double.IsFinite(maximum) || maximum == 0 || minimum < maximum * MinimumSingularValueRatio) return false;
        var candidateChild = new SceneTrs(Vector3.Zero, childRotation, Vector3.One);
        var candidateParent = new SceneTrs(translation, Quaternion.Normalize(rotation), scale);
        if (!SceneAffineTransform.IsFiniteAffine(candidateChild.ToMatrix()) ||
            !SceneAffineTransform.IsFiniteAffine(candidateParent.ToMatrix())) return false;
        child = candidateChild;
        parent = candidateParent;
        return true;
    }

    /// <summary>Shares the original static SVD while isolating animated rank-completion candidate generation.</summary>
    private static bool TryFactorCore(Matrix4x4 matrix, bool completeRank, out SceneTrs child,
        out SceneTrs parent, out double maximumElementError)
    {
        child = default;
        parent = default;
        maximumElementError = double.PositiveInfinity;
        if (!SceneAffineTransform.IsFiniteAffine(matrix)) return false;

        Span<double> left = stackalloc double[9]
        {
            matrix.M11, matrix.M12, matrix.M13,
            matrix.M21, matrix.M22, matrix.M23,
            matrix.M31, matrix.M32, matrix.M33
        };
        double magnitude = 0;
        foreach (var value in left) magnitude = Math.Max(magnitude, Math.Abs(value));
        if (magnitude == 0)
        {
            if (!completeRank) return false;
            child = new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
            parent = new SceneTrs(matrix.Translation, Quaternion.Identity, Vector3.Zero);
            maximumElementError = 0;
            return true;
        }
        for (var index = 0; index < left.Length; index++) left[index] /= magnitude;

        Span<double> right = stackalloc double[9];
        right.Clear();
        right[0] = right[4] = right[8] = 1;
        if (!Diagonalize(left, right)) return false;
        Span<double> singular = stackalloc double[3];
        for (var column = 0; column < 3; column++) singular[column] = Math.Sqrt(ColumnDot(left, column, column));
        SortColumns(left, right, singular);
        if (!double.IsFinite(singular[0]) || singular[0] <= 0) return false;
        if (!completeRank && singular[2] < singular[0] * MinimumSingularValueRatio) return false;
        var rank = 3;
        if (completeRank)
            while (rank > 1 && singular[rank - 1] < singular[0] * MinimumSingularValueRatio) rank--;
        for (var row = 0; row < 3; row++)
        {
            for (var column = 0; column < rank; column++) left[row * 3 + column] /= singular[column];
        }
        if (rank < 3) CompleteRank(left, singular, rank);

        if (!MakeProperRotation(left, singular) || !MakeProperRotation(right, singular)) return false;
        if (!TryQuaternion(left, false, out var childRotation) ||
            !TryQuaternion(right, true, out var parentRotation)) return false;

        var scale = new Vector3((float)(singular[0] * magnitude),
            (float)(singular[1] * magnitude), (float)(singular[2] * magnitude));
        if (!float.IsFinite(scale.X) || !float.IsFinite(scale.Y) || !float.IsFinite(scale.Z) ||
            (!completeRank && (scale.X == 0 || scale.Y == 0 || scale.Z == 0))) return false;
        var childResult = new SceneTrs(Vector3.Zero, childRotation, Vector3.One);
        var parentResult = new SceneTrs(matrix.Translation, parentRotation, scale);
        var childMatrix = childResult.ToMatrix();
        var parentMatrix = parentResult.ToMatrix();
        if (!SceneAffineTransform.IsFiniteAffine(childMatrix) || !SceneAffineTransform.IsFiniteAffine(parentMatrix) ||
            (!completeRank && !IsNonsingular(parentMatrix))) return false;
        var error = MeasureError(matrix, childMatrix, parentMatrix);
        if (!double.IsFinite(error)) return false;
        child = childResult;
        parent = parentResult;
        maximumElementError = error;
        return true;
    }

    /// <summary>Completes unresolved left singular vectors with a proper orthonormal basis and zero candidate scales.</summary>
    private static void CompleteRank(Span<double> left, Span<double> singular, int rank)
    {
        if (rank == 1)
        {
            var axis = Math.Abs(left[3]) <= Math.Abs(left[6]) ? 1 : 2;
            if (Math.Abs(left[0]) <= Math.Abs(left[3]) && Math.Abs(left[0]) <= Math.Abs(left[6])) axis = 0;
            // Cross the retained unit column with its least-aligned coordinate axis.
            var (x, y, z) = axis switch
            {
                0 => (0d, left[6], -left[3]),
                1 => (-left[6], 0d, left[0]),
                _ => (left[3], -left[0], 0d)
            };
            var length = Math.Sqrt(x * x + y * y + z * z);
            left[1] = x / length;
            left[4] = y / length;
            left[7] = z / length;
        }
        left[2] = left[3] * left[7] - left[6] * left[4];
        left[5] = left[6] * left[1] - left[0] * left[7];
        left[8] = left[0] * left[4] - left[3] * left[1];
        for (var column = rank; column < 3; column++) singular[column] = 0;
    }

    /// <summary>Accumulates right Jacobi rotations until normalized column correlations meet the fixed tolerance.</summary>
    /// <param name="matrix">Receives A times V, whose columns become mutually orthogonal.</param>
    /// <param name="right">Receives V, starting from identity.</param>
    /// <returns>Whether the fixed sweep budget reaches the convergence criterion.</returns>
    private static bool Diagonalize(Span<double> matrix, Span<double> right)
    {
        for (var sweep = 0; sweep < MaximumSweeps; sweep++)
        {
            var changed = RotatePair(matrix, right, 0, 1);
            changed |= RotatePair(matrix, right, 0, 2);
            changed |= RotatePair(matrix, right, 1, 2);
            if (!changed) return true;
        }

        return ColumnsAreOrthogonal(matrix, ColumnCorrelationTolerance);
    }

    /// <summary>Applies one stable Jacobi angle to the same two columns of A-times-V and V.</summary>
    /// <param name="matrix">The scaled source matrix under column rotations.</param>
    /// <param name="right">The accumulated right rotation.</param>
    /// <param name="first">The first column index.</param>
    /// <param name="second">The second column index.</param>
    /// <returns>Whether a rotation was necessary.</returns>
    private static bool RotatePair(Span<double> matrix, Span<double> right, int first, int second)
    {
        var a = ColumnDot(matrix, first, first);
        var b = ColumnDot(matrix, second, second);
        var cross = ColumnDot(matrix, first, second);
        if (Math.Abs(cross) <= ColumnCorrelationTolerance * Math.Sqrt(a) * Math.Sqrt(b)) return false;
        var delta = (b - a) * 0.5;
        var maximum = Math.Max(Math.Abs(delta), Math.Abs(cross));
        var scaledDelta = delta / maximum;
        var scaledCross = cross / maximum;
        var hypotenuse = maximum * Math.Sqrt(scaledDelta * scaledDelta + scaledCross * scaledCross);
        var tangent = cross / (delta + (delta < 0 ? -hypotenuse : hypotenuse));
        var cosine = 1 / Math.Sqrt(1 + tangent * tangent);
        var sine = cosine * tangent;
        RotateColumns(matrix, first, second, cosine, sine);
        RotateColumns(right, first, second, cosine, sine);
        return true;
    }

    /// <summary>Multiplies a three-by-three matrix on the right by a plane rotation.</summary>
    /// <param name="matrix">The row-major matrix to update in place.</param>
    /// <param name="first">The first rotated column.</param>
    /// <param name="second">The second rotated column.</param>
    /// <param name="cosine">The rotation cosine.</param>
    /// <param name="sine">The rotation sine.</param>
    private static void RotateColumns(Span<double> matrix, int first, int second, double cosine, double sine)
    {
        for (var row = 0; row < 3; row++)
        {
            var a = matrix[row * 3 + first];
            var b = matrix[row * 3 + second];
            matrix[row * 3 + first] = cosine * a - sine * b;
            matrix[row * 3 + second] = sine * a + cosine * b;
        }
    }

    /// <summary>Measures a column inner product without constructing temporary vectors.</summary>
    /// <param name="matrix">Nine row-major components.</param>
    /// <param name="first">The first column.</param>
    /// <param name="second">The second column.</param>
    /// <returns>The double-precision column dot product.</returns>
    private static double ColumnDot(ReadOnlySpan<double> matrix, int first, int second)
    {
        return matrix[first] * matrix[second] + matrix[3 + first] * matrix[3 + second] +
               matrix[6 + first] * matrix[6 + second];
    }

    /// <summary>Checks all three column pairs against their relative dot-product limit.</summary>
    /// <param name="matrix">Nine row-major components, with no required column length.</param>
    /// <param name="tolerance">The largest admitted normalized correlation.</param>
    /// <returns>Whether every pair has a finite correlation within the limit.</returns>
    private static bool ColumnsAreOrthogonal(ReadOnlySpan<double> matrix, double tolerance)
    {
        for (var first = 0; first < 2; first++)
        {
            for (var second = first + 1; second < 3; second++)
            {
                var cross = Math.Abs(ColumnDot(matrix, first, second));
                var limit = tolerance * Math.Sqrt(ColumnDot(matrix, first, first)) *
                            Math.Sqrt(ColumnDot(matrix, second, second));
                if (!double.IsFinite(cross) || !double.IsFinite(limit) || cross > limit) return false;
            }
        }

        return true;
    }

    /// <summary>Orders singular values from greatest to least, applying identical column swaps to both factors.</summary>
    /// <param name="left">A-times-V, not yet divided by its column lengths.</param>
    /// <param name="right">The accumulated V rotation.</param>
    /// <param name="singular">The three positive column lengths.</param>
    private static void SortColumns(Span<double> left, Span<double> right, Span<double> singular)
    {
        for (var first = 0; first < 2; first++)
        {
            var largest = first;
            for (var second = first + 1; second < 3; second++)
                if (singular[second] > singular[largest])
                    largest = second;
            if (largest == first) continue;
            (singular[first], singular[largest]) = (singular[largest], singular[first]);
            for (var row = 0; row < 3; row++)
            {
                var a = row * 3 + first;
                var b = row * 3 + largest;
                (left[a], left[b]) = (left[b], left[a]);
                (right[a], right[b]) = (right[b], right[a]);
            }
        }
    }

    /// <summary>Admits an orthonormal factor and transfers a negative determinant to the smallest signed scale.</summary>
    /// <param name="matrix">The candidate U or V matrix, whose final column may be negated.</param>
    /// <param name="singular">The signed diagonal whose final entry changes with the factor's sign.</param>
    /// <returns>Whether a finite proper rotation is obtained without discarding a determinant sign.</returns>
    private static bool MakeProperRotation(Span<double> matrix, Span<double> singular)
    {
        if (!ColumnsAreOrthogonal(matrix, RotationOrthogonalityTolerance)) return false;
        for (var column = 0; column < 3; column++)
            if (Math.Abs(ColumnDot(matrix, column, column) - 1) > RotationOrthogonalityTolerance)
                return false;
        var determinant = Determinant(matrix);
        if (!double.IsFinite(determinant) || Math.Abs(Math.Abs(determinant) - 1) > 4 * RotationOrthogonalityTolerance)
            return false;
        if (determinant < 0)
        {
            for (var row = 0; row < 3; row++) matrix[row * 3 + 2] = -matrix[row * 3 + 2];
            singular[2] = -singular[2];
        }

        return true;
    }

    /// <summary>Evaluates a three-by-three determinant entirely in double precision.</summary>
    /// <param name="matrix">Nine row-major components.</param>
    /// <returns>The signed determinant.</returns>
    private static double Determinant(ReadOnlySpan<double> matrix)
    {
        return matrix[0] * (matrix[4] * matrix[8] - matrix[5] * matrix[7]) -
               matrix[1] * (matrix[3] * matrix[8] - matrix[5] * matrix[6]) +
               matrix[2] * (matrix[3] * matrix[7] - matrix[4] * matrix[6]);
    }

    /// <summary>Converts an admitted proper matrix to a finite, normalized float32 quaternion with a stable sign.</summary>
    /// <param name="matrix">Nine row-major rotation components.</param>
    /// <param name="transpose">Whether to represent V-transpose rather than the supplied matrix.</param>
    /// <param name="rotation">The normalized quaternion on success, otherwise default.</param>
    /// <returns>Whether float32 conversion produces a finite unit quaternion.</returns>
    private static bool TryQuaternion(ReadOnlySpan<double> matrix, bool transpose, out Quaternion rotation)
    {
        rotation = default;
        var value = new Matrix4x4((float)matrix[0], (float)matrix[1], (float)matrix[2], 0,
            (float)matrix[3], (float)matrix[4], (float)matrix[5], 0,
            (float)matrix[6], (float)matrix[7], (float)matrix[8], 0, 0, 0, 0, 1);
        if (transpose) value = Matrix4x4.Transpose(value);
        var candidate = Quaternion.CreateFromRotationMatrix(value);
        double x = candidate.X, y = candidate.Y, z = candidate.Z, w = candidate.W;
        var length = Math.Sqrt(x * x + y * y + z * z + w * w);
        if (!double.IsFinite(length) || length == 0) return false;
        var sign = w < 0 || (w == 0 && (x < 0 || (x == 0 && (y < 0 || (y == 0 && z < 0))))) ? -1 : 1;
        candidate = new Quaternion((float)(sign * x / length), (float)(sign * y / length),
            (float)(sign * z / length), (float)(sign * w / length));
        x = candidate.X;
        y = candidate.Y;
        z = candidate.Z;
        w = candidate.W;
        var squaredLength = x * x + y * y + z * z + w * w;
        if (!double.IsFinite(squaredLength) || Math.Abs(squaredLength - 1) > QuaternionLengthTolerance) return false;
        rotation = candidate;
        return true;
    }

    /// <summary>Rejects a factor that becomes singular after float32 scale and rotation composition.</summary>
    /// <param name="matrix">The finite, already composed parent matrix.</param>
    /// <returns>Whether its actual stored linear map has a nonzero double determinant.</returns>
    private static bool IsNonsingular(Matrix4x4 matrix)
    {
        Span<double> linear = stackalloc double[9]
        {
            matrix.M11, matrix.M12, matrix.M13, matrix.M21, matrix.M22, matrix.M23, matrix.M31, matrix.M32, matrix.M33
        };
        var determinant = Determinant(linear);
        return double.IsFinite(determinant) && determinant != 0;
    }

    /// <summary>Measures the actual returned factors using double accumulation rather than ideal SVD matrices.</summary>
    /// <param name="original">The exact float32 source matrix.</param>
    /// <param name="child">The actual child ToMatrix result.</param>
    /// <param name="parent">The actual parent ToMatrix result.</param>
    /// <returns>The largest absolute difference over every composed element.</returns>
    private static double MeasureError(Matrix4x4 original, Matrix4x4 child, Matrix4x4 parent)
    {
        Span<double> expected = stackalloc double[16];
        Span<double> left = stackalloc double[16];
        Span<double> right = stackalloc double[16];
        CopyMatrix(original, expected);
        CopyMatrix(child, left);
        CopyMatrix(parent, right);
        double maximum = 0;
        for (var row = 0; row < 4; row++)
        {
            for (var column = 0; column < 4; column++)
            {
                double actual = 0;
                for (var inner = 0; inner < 4; inner++) actual += left[row * 4 + inner] * right[inner * 4 + column];
                maximum = Math.Max(maximum, Math.Abs(actual - expected[row * 4 + column]));
            }
        }

        return maximum;
    }

    /// <summary>Promotes all stored row-major float32 components without matrix arithmetic or layout assumptions.</summary>
    /// <param name="matrix">The source matrix value.</param>
    /// <param name="destination">Sixteen destination components.</param>
    private static void CopyMatrix(Matrix4x4 matrix, Span<double> destination)
    {
        destination[0] = matrix.M11;
        destination[1] = matrix.M12;
        destination[2] = matrix.M13;
        destination[3] = matrix.M14;
        destination[4] = matrix.M21;
        destination[5] = matrix.M22;
        destination[6] = matrix.M23;
        destination[7] = matrix.M24;
        destination[8] = matrix.M31;
        destination[9] = matrix.M32;
        destination[10] = matrix.M33;
        destination[11] = matrix.M34;
        destination[12] = matrix.M41;
        destination[13] = matrix.M42;
        destination[14] = matrix.M43;
        destination[15] = matrix.M44;
    }
}
