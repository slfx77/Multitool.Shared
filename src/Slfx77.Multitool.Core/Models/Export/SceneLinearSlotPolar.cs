// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Factors a 3x3 linear slot in binary64 for writers that report a rotation in place of the stored slot.</summary>
/// <remarks>
///     Every span is row-major (entry 3r + c), and the factorization is A = U * diag(singular values) * V^T. One-sided
///     Jacobi rotations orthogonalize the columns of a working copy in the fixed cyclic order (0, 1), (0, 2), (1, 2), so
///     the same input always yields the same bits. The working copy is scaled by an exact power of two, which changes no
///     rounding for ordinary magnitudes and keeps squared column norms finite for every finite input. Core pose
///     semantics never use this type; only the writer-side linear-rest measurement factors a slot.
/// </remarks>
internal static class SceneLinearSlotPolar
{
    /// <summary>The upper bound on cyclic Jacobi sweeps; a sweep that rotates no column pair ends the iteration earlier.</summary>
    internal const int MaximumSweeps = 32;

    /// <summary>The single refusal for a wrongly sized span or a nonfinite entry.</summary>
    private const string EntriesMessage = "A linear-slot factorization requires nine finite row-major entries.";

    /// <summary>The relative column-orthogonality threshold, 2^-52, below which a column pair is not rotated.</summary>
    private const double ColumnTolerance = 1d / (1L << 52);

    /// <summary>Above this magnitude 1 + zeta^2 equals zeta^2 in binary64, so the root is zeta itself without overflow.</summary>
    private const double LargeZeta = 1e150;

    /// <summary>Computes U, the descending singular values and V of a row-major 3x3 matrix.</summary>
    /// <param name="matrix">Nine finite row-major entries; the span is not changed.</param>
    /// <param name="u">Receives the orthonormal left factor, row-major; columns of zero singular values are completed.</param>
    /// <param name="singularValues">Receives the three nonnegative singular values in descending order.</param>
    /// <param name="v">Receives the orthonormal right factor, row-major, accumulated from the Jacobi rotations.</param>
    /// <exception cref="ArgumentException">A span has the wrong length or the matrix has a nonfinite entry.</exception>
    /// <remarks>
    ///     A column pair is skipped when either squared norm is zero or when its dot product is at most 2^-52 times the
    ///     geometric mean of the squared norms. A sweep that rotates no pair ends the iteration; at most
    ///     <see cref="MaximumSweeps" /> sweeps run, and slower convergence raises no exception. The singular values are
    ///     the final column norms sorted descending, stable by column index, and U's columns are those columns divided by
    ///     their norms. Zero-norm columns are completed by Gram-Schmidt over e1, e2 and e3 in order, accepting the first
    ///     residual whose squared length is at least one half; the last completed column is the cross product of the
    ///     other two, so U then has determinant +1.
    /// </remarks>
    internal static void Decompose(ReadOnlySpan<double> matrix, Span<double> u, Span<double> singularValues,
        Span<double> v)
    {
        RequireEntries(matrix);
        if (u.Length != 9)
        {
            throw new ArgumentException(EntriesMessage, nameof(u));
        }

        if (singularValues.Length != 3)
        {
            throw new ArgumentException(EntriesMessage, nameof(singularValues));
        }

        if (v.Length != 9)
        {
            throw new ArgumentException(EntriesMessage, nameof(v));
        }

        Span<double> work = stackalloc double[9];
        Span<double> rotations = stackalloc double[9];
        var exponent = Exponent(matrix);
        for (var index = 0; index < 9; index++)
        {
            work[index] = Math.ScaleB(matrix[index], -exponent);
        }

        rotations.Clear();
        rotations[0] = 1;
        rotations[4] = 1;
        rotations[8] = 1;
        for (var sweep = 0; sweep < MaximumSweeps; sweep++)
        {
            var rotated = Rotate(work, rotations, 0, 1);
            rotated |= Rotate(work, rotations, 0, 2);
            rotated |= Rotate(work, rotations, 1, 2);
            if (!rotated)
            {
                break;
            }
        }

        Span<double> norms = stackalloc double[3];
        for (var column = 0; column < 3; column++)
        {
            norms[column] = Math.Sqrt(work[column] * work[column] + work[3 + column] * work[3 + column] +
                                      work[6 + column] * work[6 + column]);
        }

        Span<int> order = stackalloc int[3];
        Order(norms, order);
        var present = 0;
        for (var rank = 0; rank < 3; rank++)
        {
            var column = order[rank];
            singularValues[rank] = Math.ScaleB(norms[column], exponent);
            for (var row = 0; row < 3; row++)
            {
                v[3 * row + rank] = rotations[3 * row + column];
                u[3 * row + rank] = 0;
            }

            if (!(norms[column] > 0))
            {
                continue;
            }

            present++;
            for (var row = 0; row < 3; row++)
            {
                u[3 * row + rank] = work[3 * row + column] / norms[column];
            }
        }

        Complete(u, present);
    }

    /// <summary>Returns the proper polar rotation of a row-major 3x3 matrix and reports whether the matrix is reflected.</summary>
    /// <param name="matrix">Nine finite row-major entries; the span is not changed.</param>
    /// <param name="rotation">Receives a proper rotation (determinant +1), row-major.</param>
    /// <param name="singularValues">Receives the matrix's three singular values in descending order.</param>
    /// <returns>
    ///     True when the matrix is reflected and has no zero singular value; the rotation is then the proper polar
    ///     factor of the negated matrix.
    /// </returns>
    /// <exception cref="ArgumentException">A span has the wrong length or the matrix has a nonfinite entry.</exception>
    /// <remarks>
    ///     With R0 = U V^T from <see cref="Decompose" />: when det(U) * det(V) is not negative the rotation is R0. When it
    ///     is negative and the smallest singular value is positive the matrix is reflected and the rotation is -R0. When it
    ///     is negative and the smallest singular value is zero, U's last column is negated instead, which leaves U * Sigma
    ///     unchanged and gives a proper completion that is not reported as reflected.
    /// </remarks>
    internal static bool ProperPolar(ReadOnlySpan<double> matrix, Span<double> rotation, Span<double> singularValues)
    {
        RequireEntries(matrix);
        if (rotation.Length != 9)
        {
            throw new ArgumentException(EntriesMessage, nameof(rotation));
        }

        if (singularValues.Length != 3)
        {
            throw new ArgumentException(EntriesMessage, nameof(singularValues));
        }

        Span<double> u = stackalloc double[9];
        Span<double> v = stackalloc double[9];
        Decompose(matrix, u, singularValues, v);
        var reflected = Determinant(u) * Determinant(v) < 0;
        if (reflected && !(singularValues[2] > 0))
        {
            u[2] = -u[2];
            u[5] = -u[5];
            u[8] = -u[8];
            reflected = false;
        }

        for (var row = 0; row < 3; row++)
        {
            for (var column = 0; column < 3; column++)
            {
                var value = u[3 * row] * v[3 * column] + u[3 * row + 1] * v[3 * column + 1] +
                            u[3 * row + 2] * v[3 * column + 2];
                rotation[3 * row + column] = reflected ? -value : value;
            }
        }

        return reflected;
    }

    /// <summary>Returns the spectral norm, the largest singular value, of a row-major 3x3 matrix.</summary>
    /// <param name="matrix">Nine finite row-major entries; the span is not changed.</param>
    /// <returns>The largest singular value from <see cref="Decompose" />.</returns>
    /// <exception cref="ArgumentException">The span does not hold nine finite entries.</exception>
    internal static double SpectralNorm(ReadOnlySpan<double> matrix)
    {
        Span<double> u = stackalloc double[9];
        Span<double> singularValues = stackalloc double[3];
        Span<double> v = stackalloc double[9];
        Decompose(matrix, u, singularValues, v);
        return singularValues[0];
    }

    /// <summary>Rejects a wrongly sized or nonfinite input before any factorization work.</summary>
    /// <param name="matrix">The candidate row-major entries.</param>
    /// <exception cref="ArgumentException">The span does not hold nine finite entries.</exception>
    private static void RequireEntries(ReadOnlySpan<double> matrix)
    {
        if (matrix.Length != 9)
        {
            throw new ArgumentException(EntriesMessage, nameof(matrix));
        }

        foreach (var value in matrix)
        {
            if (!double.IsFinite(value))
            {
                throw new ArgumentException(EntriesMessage, nameof(matrix));
            }
        }
    }

    /// <summary>Finds the binary exponent of the largest magnitude, so scaling by its negation is exact.</summary>
    /// <param name="matrix">Nine finite entries.</param>
    /// <returns>The exponent of the largest magnitude, or zero for a zero matrix.</returns>
    private static int Exponent(ReadOnlySpan<double> matrix)
    {
        var maximum = 0d;
        foreach (var value in matrix)
        {
            maximum = Math.Max(maximum, Math.Abs(value));
        }

        return maximum > 0 ? Math.ILogB(maximum) : 0;
    }

    /// <summary>Applies one Jacobi rotation that makes columns p and q orthogonal, unless they already are.</summary>
    /// <param name="work">The scaled working copy whose columns are orthogonalized.</param>
    /// <param name="rotations">The accumulated right factor, rotated by the same plane rotation.</param>
    /// <param name="p">The first column, less than <paramref name="q" />.</param>
    /// <param name="q">The second column.</param>
    /// <returns>Whether a rotation was applied.</returns>
    private static bool Rotate(Span<double> work, Span<double> rotations, int p, int q)
    {
        var a = work[p] * work[p] + work[3 + p] * work[3 + p] + work[6 + p] * work[6 + p];
        var b = work[q] * work[q] + work[3 + q] * work[3 + q] + work[6 + q] * work[6 + q];
        var c = work[p] * work[q] + work[3 + p] * work[3 + q] + work[6 + p] * work[6 + q];
        var product = a * b;
        if (!(product > 0) || Math.Abs(c) <= ColumnTolerance * Math.Sqrt(product))
        {
            return false;
        }

        var zeta = (b - a) / (2 * c);
        var magnitude = Math.Abs(zeta);
        var root = magnitude < LargeZeta ? Math.Sqrt(1 + zeta * zeta) : magnitude;
        var tangent = (zeta >= 0 ? 1d : -1d) / (magnitude + root);
        var cosine = 1 / Math.Sqrt(1 + tangent * tangent);
        var sine = cosine * tangent;
        Apply(work, p, q, cosine, sine);
        Apply(rotations, p, q, cosine, sine);
        return true;
    }

    /// <summary>Rotates columns p and q of a row-major 3x3 matrix by one plane rotation.</summary>
    /// <param name="matrix">The matrix whose two columns change.</param>
    /// <param name="p">The first column.</param>
    /// <param name="q">The second column.</param>
    /// <param name="cosine">The rotation cosine.</param>
    /// <param name="sine">The rotation sine.</param>
    private static void Apply(Span<double> matrix, int p, int q, double cosine, double sine)
    {
        for (var row = 0; row < 9; row += 3)
        {
            var left = matrix[row + p];
            var right = matrix[row + q];
            matrix[row + p] = cosine * left - sine * right;
            matrix[row + q] = sine * left + cosine * right;
        }
    }

    /// <summary>Sorts column indices by descending norm, keeping equal norms in column order.</summary>
    /// <param name="norms">The three column norms.</param>
    /// <param name="order">Receives the column index of each rank.</param>
    private static void Order(ReadOnlySpan<double> norms, Span<int> order)
    {
        order[0] = 0;
        order[1] = 1;
        order[2] = 2;
        for (var index = 1; index < 3; index++)
        {
            for (var position = index; position > 0 && norms[order[position - 1]] < norms[order[position]]; position--)
            {
                (order[position - 1], order[position]) = (order[position], order[position - 1]);
            }
        }
    }

    /// <summary>Completes the columns of zero singular values so U is orthonormal with determinant +1.</summary>
    /// <param name="u">The left factor whose first <paramref name="present" /> columns are already unit columns.</param>
    /// <param name="present">The number of nonzero singular values, which precede every zero one.</param>
    private static void Complete(Span<double> u, int present)
    {
        for (var rank = present; rank < 3; rank++)
        {
            if (rank == 2)
            {
                u[2] = u[3] * u[7] - u[6] * u[4];
                u[5] = u[6] * u[1] - u[0] * u[7];
                u[8] = u[0] * u[4] - u[3] * u[1];
                continue;
            }

            for (var axis = 0; axis < 3; axis++)
            {
                double x = axis == 0 ? 1 : 0;
                double y = axis == 1 ? 1 : 0;
                double z = axis == 2 ? 1 : 0;
                for (var previous = 0; previous < rank; previous++)
                {
                    var dot = x * u[previous] + y * u[3 + previous] + z * u[6 + previous];
                    x -= dot * u[previous];
                    y -= dot * u[3 + previous];
                    z -= dot * u[6 + previous];
                }

                var squared = x * x + y * y + z * z;
                if (squared < 0.5)
                {
                    continue;
                }

                var length = Math.Sqrt(squared);
                u[rank] = x / length;
                u[3 + rank] = y / length;
                u[6 + rank] = z / length;
                break;
            }
        }
    }

    /// <summary>Returns the determinant of a row-major 3x3 matrix by cofactor expansion along the first row.</summary>
    /// <param name="matrix">Nine row-major entries.</param>
    /// <returns>The determinant in binary64.</returns>
    private static double Determinant(ReadOnlySpan<double> matrix)
    {
        return matrix[0] * (matrix[4] * matrix[8] - matrix[5] * matrix[7]) -
               matrix[1] * (matrix[3] * matrix[8] - matrix[5] * matrix[6]) +
               matrix[2] * (matrix[3] * matrix[7] - matrix[4] * matrix[6]);
    }
}
