namespace Slfx77.Multitool.Core.Models;

/// <summary>Retains independent depth-test, depth-write, comparison and bias declarations.</summary>
/// <remarks>
///     Disabled tests do not erase the other fields. Comparison uses incoming depth on the left and
///     stored depth on the right. Coordinate reversal and bias conversion require explicit backend handling.
/// </remarks>
public sealed class SceneDepthState
{
    /// <summary>Creates immutable depth state without imposing a graphics API's defaults.</summary>
    /// <param name="test">Whether the depth comparison is enabled.</param>
    /// <param name="write">Whether depth writes are requested, retained independently of Test.</param>
    /// <param name="compare">The comparison in the source's declared depth domain.</param>
    /// <param name="constantBias">The finite constant bias retained without unit conversion.</param>
    /// <param name="slopeBias">The finite slope bias retained without unit conversion.</param>
    /// <exception cref="ArgumentOutOfRangeException">The comparison is undefined or a bias is nonfinite.</exception>
    public SceneDepthState(bool test, bool write, SceneCompareFunction compare,
        double constantBias = 0, double slopeBias = 0)
    {
        if (!Enum.IsDefined(compare))
        {
            throw new ArgumentOutOfRangeException(nameof(compare));
        }

        if (!double.IsFinite(constantBias))
        {
            throw new ArgumentOutOfRangeException(nameof(constantBias));
        }

        if (!double.IsFinite(slopeBias))
        {
            throw new ArgumentOutOfRangeException(nameof(slopeBias));
        }

        Test = test;
        Write = write;
        Compare = compare;
        ConstantBias = constantBias;
        SlopeBias = slopeBias;
    }

    /// <summary>Whether the comparison is enabled.</summary>
    public bool Test { get; }

    /// <summary>The retained write request, including when depth testing is disabled.</summary>
    public bool Write { get; }

    /// <summary>The comparison between incoming and stored depth in the declared depth domain.</summary>
    public SceneCompareFunction Compare { get; }

    /// <summary>The exact constant bias; a backend must admit or explicitly convert its units.</summary>
    public double ConstantBias { get; }

    /// <summary>The exact slope bias; a backend must admit or explicitly convert its units.</summary>
    public double SlopeBias { get; }
}
