// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Export;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Unions actual written TRS operands across already admitted key branches in fixed storage.</summary>
/// <remarks>
///     All branches contribute before publication. The quaternion has already undergone destination
///     sanitation. No source/time correlation is inferred, and no track, document or callback is retained.
///     Work is O(1) per branch; auxiliary storage is ten intervals independent of the number of keys.
/// </remarks>
internal sealed class ModelGltfTrsPointOperands
{
    private readonly Bound[] _rotation = new Bound[4];
    private readonly Bound[] _scale = new Bound[3];
    private readonly Bound[] _translation = new Bound[3];
    private bool _complete = true;
    private bool _initial = true;

    /// <summary>Includes one complete branch or disables only the optional point evidence.</summary>
    /// <param name="rotation">Four actual quaternion component ranges after destination sanitation.</param>
    /// <param name="translation">Three actual stored translation ranges.</param>
    /// <param name="scale">Three actual stored scale ranges.</param>
    /// <param name="admitted">Whether the unchanged stored-matrix construction succeeded for this branch.</param>
    internal void Include(IReadOnlyList<Bound> rotation, IReadOnlyList<Bound> translation,
        IReadOnlyList<Bound> scale, bool admitted)
    {
        if (!_complete)
        {
            return;
        }

        if (!admitted)
        {
            _complete = false;
            return;
        }

        Merge(rotation, _rotation);
        Merge(translation, _translation);
        Merge(scale, _scale);
        _initial = false;
    }

    /// <summary>Attaches qualified operand evidence without replacing any admitted matrix interval.</summary>
    /// <param name="matrix">The completed original written matrix envelope for this same window.</param>
    /// <returns>The original envelope on incomplete or unsupported evidence, otherwise its immutable refinement owner.</returns>
    internal SceneAffineMatrixEnvelope Attach(SceneAffineMatrixEnvelope matrix)
    {
        return _complete && !_initial
            ? SceneTrsLocalImages.WithPointEvidence(matrix, _rotation, _translation, _scale)
            : matrix;
    }

    /// <summary>Widens an owned fixed-size operand domain without retaining the branch's arrays.</summary>
    /// <param name="values">The complete admitted branch operands.</param>
    /// <param name="destination">Fixed owned storage of the same size.</param>
    private void Merge(IReadOnlyList<Bound> values, Bound[] destination)
    {
        for (var lane = 0; lane < destination.Length; lane++)
        {
            destination[lane] = _initial
                ? values[lane]
                : Bound.FromBounds(
                    Math.Min(destination[lane].Low, values[lane].Low),
                    Math.Max(destination[lane].High, values[lane].High));
        }
    }
}
