using System.Collections.Generic;
using SharpGLTF.Transforms;

namespace SharpGLTF.Schema2;

/// <summary>
///     Extensions used internally.
/// </summary>
internal static partial class _Schema2Extensions
{
    #region morph weights

    public static void SetMorphWeights(this IList<double> list, int maxCount, SparseWeight8 weights)
    {
        while (list.Count > maxCount) list.RemoveAt(list.Count - 1);
        while (list.Count < maxCount) list.Add(0);

        if (list.Count > 0)
        {
            for (var i = 0; i < list.Count; ++i)
            {
                list[i] = 0;
            }

            foreach (var (index, weight) in weights.GetNonZeroWeights())
            {
                list[index] = weight;
            }
        }
    }

    public static void SetMorphWeights(this IList<double> list, IReadOnlyList<float> weights)
    {
        if (weights == null)
        {
            list.Clear();
            return;
        }

        while (list.Count > weights.Count) list.RemoveAt(list.Count - 1);
        while (list.Count < weights.Count) list.Add(0);

        if (list.Count > 0)
        {
            for (var i = 0; i < list.Count; ++i)
            {
                list[i] = weights[i];
            }
        }
    }

    #endregion
}
