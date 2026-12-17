namespace Slfx77.Multitool.Core.Models;

/// <summary>Retains an alpha comparison separately from blending and an optional original integer threshold.</summary>
/// <remarks>
///     The reference and the evaluated alpha must use the same numeric domain. Construction does not
///     normalize, clamp or round the reference, and RawReference is evidence rather than an alternative threshold.
/// </remarks>
public sealed class SceneAlphaTest
{
    /// <summary>Creates an immutable alpha test without converting the supplied threshold.</summary>
    /// <param name="compare">The comparison applied to incoming alpha on the left and Reference on the right.</param>
    /// <param name="reference">The finite threshold in the adapter's declared alpha domain.</param>
    /// <param name="rawReference">The exact source integer threshold, or null when none is available.</param>
    /// <param name="enabled">Whether the test is enabled; disabling it retains all threshold and comparison fields.</param>
    /// <exception cref="ArgumentOutOfRangeException">The comparison is undefined or the reference is nonfinite.</exception>
    public SceneAlphaTest(SceneCompareFunction compare, double reference, ulong? rawReference = null,
        bool enabled = true)
    {
        if (!Enum.IsDefined(compare))
        {
            throw new ArgumentOutOfRangeException(nameof(compare));
        }

        if (!double.IsFinite(reference))
        {
            throw new ArgumentOutOfRangeException(nameof(reference));
        }

        Compare = compare;
        Reference = reference;
        RawReference = rawReference;
        Enabled = enabled;
    }

    /// <summary>The comparison between incoming alpha and Reference.</summary>
    public SceneCompareFunction Compare { get; }

    /// <summary>The exact finite threshold without normalization or quantization.</summary>
    public double Reference { get; }

    /// <summary>The source integer threshold, if retained by the adapter.</summary>
    public ulong? RawReference { get; }

    /// <summary>Whether the retained alpha comparison is enabled.</summary>
    public bool Enabled { get; }

    /// <summary>Evaluates one finite alpha using exact comparisons without clamping or a tolerance.</summary>
    /// <param name="alpha">The incoming alpha in the same domain as Reference.</param>
    /// <returns>True when testing is disabled or the alpha passes the retained comparison.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The alpha is nonfinite, including for disabled tests, Always and Never.</exception>
    public bool Evaluate(double alpha)
    {
        if (!double.IsFinite(alpha))
        {
            throw new ArgumentOutOfRangeException(nameof(alpha));
        }

        if (!Enabled)
        {
            return true;
        }

        return Compare switch
        {
            SceneCompareFunction.Never => false,
            SceneCompareFunction.Less => alpha < Reference,
            SceneCompareFunction.Equal => alpha == Reference,
            SceneCompareFunction.LessEqual => alpha <= Reference,
            SceneCompareFunction.Greater => alpha > Reference,
            SceneCompareFunction.NotEqual => alpha != Reference,
            SceneCompareFunction.GreaterEqual => alpha >= Reference,
            SceneCompareFunction.Always => true,
            _ => throw new InvalidOperationException("The retained alpha comparison is undefined.")
        };
    }
}
