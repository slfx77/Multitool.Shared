// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Owns the fixed row references that represent one unchanged Granny scale/shear curve.</summary>
internal static class SceneGrannyScaleRows
{
    /// <summary>Snapshots at most three row references and verifies their original shared degree and knot bits.</summary>
    /// <param name="rows">Optional source row sequence, consumed at most four times.</param>
    /// <param name="cancellationToken">Cancels enumeration and bounded batches of domain comparisons.</param>
    /// <returns>An immutable empty or three-row snapshot sharing already immutable curve payloads.</returns>
    /// <exception cref="ArgumentException">The row count, width, degree or exact knot domain is inconsistent.</exception>
    /// <exception cref="OperationCanceledException">Row enumeration or domain validation is canceled.</exception>
    /// <remarks>
    ///     Time is O(control count) for the fixed three rows and auxiliary ownership is O(1).
    ///     Generic curve duration and knot-selection policies are retained but do not participate in row alignment.
    /// </remarks>
    internal static IReadOnlyList<SceneGrannyCurve> Own(IEnumerable<SceneGrannyCurve>? rows,
        CancellationToken cancellationToken)
    {
        if (rows is null)
        {
            return Array.Empty<SceneGrannyCurve>();
        }

        var result = new List<SceneGrannyCurve>(3);
        foreach (var row in rows)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (result.Count == 3 || row is null || row.ComponentCount != 3)
            {
                throw new ArgumentException("Granny scale/shear requires three width-three rows.", nameof(rows));
            }

            if (result.Count != 0)
            {
                var first = result[0];
                if (row.Degree != first.Degree || row.ControlPointCount != first.ControlPointCount)
                {
                    throw new ArgumentException("Granny scale/shear rows require one source degree and knot domain.",
                        nameof(rows));
                }

                for (var index = 0; index < first.ControlPointCount; index++)
                {
                    if ((index & 1023) == 0)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                    }

                    if (BitConverter.SingleToInt32Bits(row.Times[index]) !=
                        BitConverter.SingleToInt32Bits(first.Times[index]))
                    {
                        throw new ArgumentException("Granny scale/shear rows require identical source knot bits.",
                            nameof(rows));
                    }
                }
            }

            result.Add(row);
        }

        if (result.Count is not (0 or 3))
        {
            throw new ArgumentException("Granny scale/shear requires zero or three rows.", nameof(rows));
        }

        return result.AsReadOnly();
    }
}
