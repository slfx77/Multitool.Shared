namespace Slfx77.Multitool.Core.Models;

/// <summary>Declares reconstruction of a normal's missing Z component from the stored R/G pair.</summary>
/// <remarks>
///     Signed input uses R/G directly; unsigned input first maps each component with 2v - 1.
///     Z is the selected sign times sqrt(max(0, 1 - X*X - Y*Y)). Original encoded bytes are never changed.
/// </remarks>
public sealed class SceneNormalZReconstruction : SceneImageDisplayTransform
{
    /// <summary>Records the component domain and hemisphere without decoding or baking them.</summary>
    /// <param name="inputSigned">Whether the stored decoded R/G values already lie in the signed normal domain.</param>
    /// <param name="positiveZ">Whether reconstruction selects the positive hemisphere.</param>
    /// <param name="provenance">The rule's source or verification status.</param>
    /// <param name="evidence">Optional exact evidence for the interpretation.</param>
    public SceneNormalZReconstruction(bool inputSigned = false, bool positiveZ = true,
        SceneValueProvenance provenance = SceneValueProvenance.Unknown, string? evidence = null)
        : base(provenance, evidence)
    {
        InputSigned = inputSigned;
        PositiveZ = positiveZ;
    }

    /// <summary>Whether signed decoding already supplied normal-domain R/G values.</summary>
    public bool InputSigned { get; }

    /// <summary>Whether the missing component belongs to the positive hemisphere.</summary>
    public bool PositiveZ { get; }
}
