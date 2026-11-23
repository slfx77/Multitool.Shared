// SPDX-License-Identifier: 0BSD

using System.Collections.ObjectModel;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Owns ordered source polygon sizes and their flattened primitive-vertex indices.</summary>
/// <remarks>
///     Faces retain source order, winding and repeated indices. No welding, triangulation or
///     geometric validity inference occurs; the reader supplies any separate rendering triangulation.
///     This contract does not establish geometric equivalence between source faces and that triangulation.
/// </remarks>
public sealed class SceneFaceList
{
    /// <summary>The default maximum number of retained source faces.</summary>
    public const int DefaultMaximumFaces = 1024 * 1024;

    /// <summary>The default maximum number of retained source corners.</summary>
    public const int DefaultMaximumCorners = 16 * 1024 * 1024;

    /// <summary>Snapshots bounded polygon topology without retaining mutable caller storage or enumerators.</summary>
    /// <param name="faceSizes">The number of consecutive corners in each face, at least three per face.</param>
    /// <param name="cornerIndices">Flattened indices into the owning primitive's vertex domain.</param>
    /// <param name="maximumFaces">A positive limit on the number of face declarations.</param>
    /// <param name="maximumCorners">A positive limit on the sum of face sizes and retained corner indices.</param>
    /// <exception cref="ArgumentNullException">A source sequence is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     A limit is not positive, a declared budget is exceeded,
    ///     a face has fewer than three corners, or a corner index is negative.
    /// </exception>
    /// <exception cref="ArgumentException">The corner sequence length differs from the checked sum of face sizes.</exception>
    /// <remarks>
    ///     Empty topology is valid. Primitive validation checks the upper vertex-index bound.
    ///     Enumerators are disposed on completion or failure, and source enumeration errors propagate unchanged.
    /// </remarks>
    public SceneFaceList(IEnumerable<int> faceSizes, IEnumerable<int> cornerIndices,
        int maximumFaces = DefaultMaximumFaces, int maximumCorners = DefaultMaximumCorners)
    {
        ArgumentNullException.ThrowIfNull(faceSizes);
        ArgumentNullException.ThrowIfNull(cornerIndices);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumFaces);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumCorners);

        FaceSizes = CopyFaceSizes(faceSizes, maximumFaces, maximumCorners, out var cornerCount);
        CornerIndices = CopyCornerIndices(cornerIndices, cornerCount);
    }

    /// <summary>Owned source face sizes in their original order, each at least three.</summary>
    public IReadOnlyList<int> FaceSizes { get; }

    /// <summary>Owned flattened primitive-vertex indices, preserving exact source order and repetitions.</summary>
    public IReadOnlyList<int> CornerIndices { get; }

    /// <summary>The number of source polygons, independent of any rendering triangle count.</summary>
    public int FaceCount => FaceSizes.Count;

    /// <summary>The sum of source face sizes and length of the flattened corner-index sequence.</summary>
    public int CornerCount => CornerIndices.Count;

    /// <summary>Copies bounded face sizes while validating the total before any corner storage is allocated.</summary>
    /// <param name="faceSizes">The ordered source face sizes.</param>
    /// <param name="maximumFaces">The maximum allowed face count.</param>
    /// <param name="maximumCorners">The maximum allowed total corner count.</param>
    /// <param name="cornerCount">Receives the checked sum of all retained face sizes.</param>
    /// <returns>An immutable owned snapshot of the source face sizes.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A face is too small or either declared budget is exceeded.</exception>
    private static ReadOnlyCollection<int> CopyFaceSizes(IEnumerable<int> faceSizes, int maximumFaces,
        int maximumCorners, out int cornerCount)
    {
        var copy = new List<int>(Math.Min(4, maximumFaces));
        long total = 0;
        foreach (var size in faceSizes)
        {
            if (copy.Count == maximumFaces)
            {
                throw new ArgumentOutOfRangeException(nameof(faceSizes), "The source face budget was exceeded.");
            }

            if (size < 3)
            {
                throw new ArgumentOutOfRangeException(nameof(faceSizes),
                    "Each source face must contain at least three corners.");
            }

            total = checked(total + size);
            if (total > maximumCorners)
            {
                throw new ArgumentOutOfRangeException(nameof(faceSizes), "The source corner budget was exceeded.");
            }

            if (copy.Count == copy.Capacity)
            {
                copy.Capacity = (int)Math.Min(maximumFaces, (long)copy.Capacity * 2);
            }

            copy.Add(size);
        }

        cornerCount = (int)total;
        return copy.AsReadOnly();
    }

    /// <summary>Copies exactly the declared number of nonnegative corners and stops on the first surplus value.</summary>
    /// <param name="cornerIndices">The flattened source vertex indices.</param>
    /// <param name="cornerCount">The already checked sum of face sizes.</param>
    /// <returns>An immutable owned corner-index snapshot.</returns>
    /// <exception cref="ArgumentException">The source contains fewer or more values than declared by the face sizes.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A retained corner index is negative.</exception>
    private static ReadOnlyCollection<int> CopyCornerIndices(IEnumerable<int> cornerIndices, int cornerCount)
    {
        var copy = new int[cornerCount];
        var count = 0;
        foreach (var index in cornerIndices)
        {
            if (count == cornerCount)
            {
                throw new ArgumentException("The corner sequence exceeds the declared face sizes.",
                    nameof(cornerIndices));
            }

            ArgumentOutOfRangeException.ThrowIfNegative(index, nameof(cornerIndices));
            copy[count++] = index;
        }

        if (count != cornerCount)
        {
            throw new ArgumentException("The corner sequence is shorter than the declared face sizes.",
                nameof(cornerIndices));
        }

        return Array.AsReadOnly(copy);
    }
}
