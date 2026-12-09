// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>
///     The PlayStation ordering-table inputs of each triangle of one primitive, for a PS1 GPU route: the face's four
///     corners, its bias and its submission rank, under its build's <see cref="ScenePs1OrderingRule" />.
/// </summary>
/// <remarks>
///     <para>
///         Every stream holds one tuple per triangle of the primitive, in triangle order. Both triangles of a quad
///         repeat their face's tuple, as the console sorts the face once; a triangle repeats its third corner as the
///         fourth. The corners are the authored positions in the primitive's vertex space, which may differ from its
///         vertices (a lifted or expanded face keeps the corners the console took its depth from); the placing node's
///         world matrix places them. A sky node's faces take the rule's background depth whatever their corners
///         (<see cref="SceneNodePresentation.IsSky" />).
///     </para>
///     <para>
///         A rank belongs to the primitive, so every node placing it submits the triangle at that rank; a writer whose
///         placements are submitted at different ranks gives each placement its own mesh. GLB and .blend writers ignore
///         the record, as they ignore every PS1 GPU input; only a PS1 GPU route reads it
///         (<see cref="ScenePs1GpuValidation" />).
///     </para>
/// </remarks>
public sealed class ScenePs1Ordering
{
    /// <summary>The values each triangle holds in <see cref="Corners" />: four corners of x, y and z.</summary>
    public const int CornerValues = 12;

    private readonly float[] _corners;
    private readonly int[] _biases;
    private readonly int[] _ranks;

    /// <summary>Copies one primitive's streams.</summary>
    /// <param name="rule">The build's rule; every ordered primitive of a document has an equal one.</param>
    /// <param name="corners">Per triangle, its face's four corners in the primitive's vertex space.</param>
    /// <param name="biases">Per triangle, its face's bias in raw depth units.</param>
    /// <param name="ranks">Per triangle, its face's submission rank: a later submission has a larger rank.</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentException">The streams disagree on the triangle count or a corner is not finite.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A bias or rank is outside the key.</exception>
    public ScenePs1Ordering(ScenePs1OrderingRule rule, IEnumerable<float> corners, IEnumerable<int> biases,
        IEnumerable<int> ranks)
    {
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentNullException.ThrowIfNull(corners);
        ArgumentNullException.ThrowIfNull(biases);
        ArgumentNullException.ThrowIfNull(ranks);
        _corners = corners.ToArray();
        _biases = biases.ToArray();
        _ranks = ranks.ToArray();
        if (_biases.Length != _ranks.Length || _corners.Length != (long)_ranks.Length * CornerValues)
        {
            throw new ArgumentException("Every stream holds one tuple per triangle.", nameof(corners));
        }

        if (Array.Exists(_corners, static value => !float.IsFinite(value)))
        {
            throw new ArgumentException("A corner is not finite.", nameof(corners));
        }

        if (Array.Exists(_biases, static bias => bias is < -ScenePs1OrderingRule.MaximumBias
                or > ScenePs1OrderingRule.MaximumBias))
        {
            throw new ArgumentOutOfRangeException(nameof(biases));
        }

        if (Array.Exists(_ranks, static rank => (uint)rank >= ScenePs1OrderingRule.RankLimit))
        {
            throw new ArgumentOutOfRangeException(nameof(ranks));
        }

        Rule = rule;
        Corners = Array.AsReadOnly(_corners);
        Biases = Array.AsReadOnly(_biases);
        Ranks = Array.AsReadOnly(_ranks);
    }

    /// <summary>The build's rule.</summary>
    public ScenePs1OrderingRule Rule { get; }

    /// <summary>Per triangle, its face's four corners, <see cref="CornerValues" /> values each.</summary>
    public IReadOnlyList<float> Corners { get; }

    /// <summary>Per triangle, its face's bias in raw depth units.</summary>
    public IReadOnlyList<int> Biases { get; }

    /// <summary>Per triangle, its face's submission rank.</summary>
    public IReadOnlyList<int> Ranks { get; }

    /// <summary>The triangles the streams cover.</summary>
    public int TriangleCount => _ranks.Length;

    /// <summary>One triangle's corners.</summary>
    /// <param name="triangle">The triangle.</param>
    /// <returns>Its face's twelve corner values.</returns>
    public ReadOnlySpan<float> GetCorners(int triangle)
    {
        return _corners.AsSpan(checked(triangle * CornerValues), CornerValues);
    }

    /// <summary>Computes one triangle's key as a PS1 GPU route does.</summary>
    /// <param name="triangle">The triangle.</param>
    /// <param name="world">The placing node's world matrix.</param>
    /// <param name="background">Whether the placing node is a sky node.</param>
    /// <param name="eye">The camera position in the world.</param>
    /// <param name="forward">The camera's unit forward axis.</param>
    /// <returns>The key (<see cref="ScenePs1OrderingRule.Key" />).</returns>
    public uint Key(int triangle, Matrix4x4 world, bool background, Vector3 eye, Vector3 forward)
    {
        return Rule.Key(GetCorners(triangle), world, _biases[triangle], _ranks[triangle], background, eye, forward);
    }
}
