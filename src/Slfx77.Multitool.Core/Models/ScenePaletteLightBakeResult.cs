// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>A palette light bake's document and its fidelity counts.</summary>
/// <remarks>
///     Exact triangles are exact to the per-point model at the stated state and moment by proof (a constant row, or a
///     Perspective vertex row split along its iso-lines). Approximated triangles carry a proved bound: their rows and
///     post levels lie in a range derived from the vertex values (convexity and monotone floors), and the largest color
///     difference over that range and the image's used indices is computed, not sampled. Unsupported triangles have no
///     proved bound: Pixel rows (whose figures are observed errors at the three vertices and 16 interior samples, never
///     a bound), meshes drawn by several nodes (kept as their fallback) and triangles whose post level range is not
///     proved (no figure); <see cref="IsQualified" /> is false. Every count is of source triangles: a triangle split
///     along its iso-lines counts once, by its least exact piece.
/// </remarks>
public sealed class ScenePaletteLightBakeResult
{
    /// <summary>Retains a result.</summary>
    /// <param name="document">The baked document.</param>
    /// <param name="exact">Triangles exact by proof.</param>
    /// <param name="approximated">Triangles with a proved bound.</param>
    /// <param name="unsupported">Triangles without a proved bound.</param>
    /// <param name="largestProvedColorDifference">The largest proved per-channel bound over approximated triangles.</param>
    /// <param name="largestObservedColorDifference">The largest observed per-channel difference over unsupported triangles.</param>
    internal ScenePaletteLightBakeResult(ModelDocument document, int exact, int approximated, int unsupported,
        int largestProvedColorDifference, int largestObservedColorDifference)
    {
        Document = document;
        ExactTriangles = exact;
        ApproximatedTriangles = approximated;
        UnsupportedTriangles = unsupported;
        LargestProvedColorDifference = largestProvedColorDifference;
        LargestObservedColorDifference = largestObservedColorDifference;
    }

    /// <summary>The baked document, with every bake row as a diagnostic.</summary>
    public ModelDocument Document { get; }

    /// <summary>Triangles exact by proof.</summary>
    public int ExactTriangles { get; }

    /// <summary>Triangles with a proved bound.</summary>
    public int ApproximatedTriangles { get; }

    /// <summary>Triangles without a proved bound.</summary>
    public int UnsupportedTriangles { get; }

    /// <summary>The largest proved per-channel bound over approximated triangles.</summary>
    public int LargestProvedColorDifference { get; }

    /// <summary>The largest observed (not proved) per-channel difference over unsupported triangles.</summary>
    public int LargestObservedColorDifference { get; }

    /// <summary>Whether every triangle is exact or carries a proved bound.</summary>
    public bool IsQualified => UnsupportedTriangles == 0;
}
