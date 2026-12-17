namespace Slfx77.Multitool.Core.Models;

/// <summary>Owned vertex-major skin influences with no implicit pruning or renormalization.</summary>
public sealed class SceneSkinInfluences
{
    /// <summary>Copies parallel joint and weight buffers with an explicit per-vertex stride.</summary>
    /// <param name="influencesPerVertex">The positive stride; the final vertex domain is validated with its primitive.</param>
    /// <param name="jointIndices">Indices into the bound skin's joint palette, including zero-weight slots.</param>
    /// <param name="weights">
    ///     Finite authored weights, including signed values, repeated slots and non-unit sums.
    ///     Structural validation preserves them; legacy consumers require nonnegative normalized weights without
    ///     repeated nonzero contributions for the same joint.
    /// </param>
    public SceneSkinInfluences(int influencesPerVertex, IEnumerable<int> jointIndices, IEnumerable<float> weights)
    {
        InfluencesPerVertex = influencesPerVertex;
        JointIndices = SceneCollections.Copy(jointIndices);
        Weights = SceneCollections.Copy(weights);
    }

    /// <summary>Owns four-slot source buffers and their exact native binary32 byte conversion.</summary>
    /// <param name="jointIndices">Owned complete ordered joint rows.</param>
    /// <param name="weights">Owned parallel original byte rows.</param>
    private SceneSkinInfluences(int[] jointIndices, byte[] weights)
    {
        InfluencesPerVertex = 4;
        JointIndices = Array.AsReadOnly(jointIndices);
        Granny2FourWeightBytes = Array.AsReadOnly(weights);
        var decoded = new float[weights.Length];
        var scale = BitConverter.Int32BitsToSingle(0x3b808081);
        for (var index = 0; index < weights.Length; index++)
        {
            decoded[index] = SceneGrannyCurveArithmetic.Store((double)weights[index] * scale);
        }

        Weights = Array.AsReadOnly(decoded);
    }

    /// <summary>The number of ordered slots per vertex; more than four influences remain representable.</summary>
    public int InfluencesPerVertex { get; }

    /// <summary>Vertex-major joint-palette indices, without vertex welding or reordering.</summary>
    public IReadOnlyList<int> JointIndices { get; }

    /// <summary>Exact vertex-major weights, parallel to joint indices, without normalization or duplicate merging.</summary>
    public IReadOnlyList<float> Weights { get; }

    /// <summary>
    ///     Original ordered bytes selecting the qualified four-weight SSE position/normal policy; null uses ordinary skin
    ///     arithmetic.
    /// </summary>
    public IReadOnlyList<byte>? Granny2FourWeightBytes { get; }

    /// <summary>Copies the original slots for the qualified LCP Granny 2.4.0.10 aligned four-weight SSE policy.</summary>
    /// <param name="jointIndices">Four ordered palette indices per vertex, including zero-weight slots and duplicates.</param>
    /// <param name="weights">Parallel original byte weights; no normalization or sum constraint is applied.</param>
    /// <returns>An immutable source policy that requires explicit conversion before legacy export.</returns>
    /// <exception cref="ArgumentNullException">Either source sequence is null.</exception>
    /// <exception cref="ArgumentException">The buffers differ in length, contain incomplete rows or negative joint indices.</exception>
    /// <remarks>
    ///     Choosing this factory declares an arithmetic policy, not detection of a game, DLL revision or processor path.
    ///     Other Granny kernels are not implied. Source positions and directions retain four ordered contributions;
    ///     the decoded weights alone do not capture their native operation order.
    /// </remarks>
    public static SceneSkinInfluences FromGranny2FourWeightSse(IEnumerable<int> jointIndices, IEnumerable<byte> weights)
    {
        ArgumentNullException.ThrowIfNull(jointIndices);
        ArgumentNullException.ThrowIfNull(weights);
        var indices = jointIndices.ToArray();
        var bytes = weights.ToArray();
        if (indices.Length != bytes.Length || indices.Length % 4 != 0)
        {
            throw new ArgumentException("Granny 2 skin buffers require parallel complete four-slot rows.",
                nameof(weights));
        }

        if (Array.Exists(indices, static index => index < 0))
        {
            throw new ArgumentException("Every original joint slot must have a nonnegative palette index.",
                nameof(jointIndices));
        }

        return new SceneSkinInfluences(indices, bytes);
    }
}
