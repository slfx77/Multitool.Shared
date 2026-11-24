// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>States how a Granny 1 local SRT conversion that has no analytic certificate placed its keys.</summary>
/// <remarks>
///     The values are measurements at probe times, not bounds: between probes the written chord is not compared with
///     the source. The deviation of a lane is the distance between the LINEAR chord through the two neighbouring keys
///     and the qualified runtime's own local matrix at the probe, divided by max(1, |runtime component|), the same
///     normalization as the analytic component budget. The 1e-6 allowance is the target that places keys, not an
///     acceptance: a writer's saved-pose check measures the written file and alone decides whether it is degraded.
///     Only <see cref="BudgetIntervals" /> means the lowering gave up, holding fewer keys than its rule asked for.
/// </remarks>
public sealed class SceneGranny1SrtSampledEvidence
{
    /// <summary>Retains one completed sampled lowering's measurement.</summary>
    /// <param name="allowance">The normalized deviation an interval had to meet to stop being cut.</param>
    /// <param name="maximumDeviation">The largest normalized deviation measured at any probe of a kept interval.</param>
    /// <param name="worstSeconds">The probe time of that deviation, in source seconds.</param>
    /// <param name="resolutionIntervals">Kept intervals above the allowance with no lattice time strictly inside.</param>
    /// <param name="budgetIntervals">Kept intervals above the allowance because the key bound was full.</param>
    /// <param name="probeCount">The number of probe samples taken.</param>
    /// <param name="latticeSteps">The number of equal Float32 steps of the window that cuts may land on.</param>
    /// <param name="certificateRefusal">Why the analytic certificate was not used for this window.</param>
    internal SceneGranny1SrtSampledEvidence(double allowance, double maximumDeviation, float worstSeconds,
        int resolutionIntervals, int budgetIntervals, int probeCount, int latticeSteps, string certificateRefusal)
    {
        Allowance = allowance;
        MaximumDeviation = maximumDeviation;
        WorstSeconds = worstSeconds;
        ResolutionIntervals = resolutionIntervals;
        BudgetIntervals = budgetIntervals;
        ProbeCount = probeCount;
        LatticeSteps = latticeSteps;
        CertificateRefusal = certificateRefusal;
    }

    /// <summary>The normalized chord deviation that places keys, 1e-6, the old component budget, as a target.</summary>
    public double Allowance { get; }

    /// <summary>The largest measured normalized deviation of any kept interval, zero when nothing was probed.</summary>
    public double MaximumDeviation { get; }

    /// <summary>The source time of the largest measured deviation.</summary>
    public float WorstSeconds { get; }

    /// <summary>
    ///     Kept intervals whose measured deviation exceeds the allowance because no lattice time lies strictly inside
    ///     them: the lattice that bounds the clip's key union is as fine as the rule goes.
    /// </summary>
    public int ResolutionIntervals { get; }

    /// <summary>
    ///     Kept intervals whose measured deviation exceeds the allowance because the 65,536-key bound was full: the
    ///     lowering gave up there and the keys are fewer than its rule asked for.
    /// </summary>
    public int BudgetIntervals { get; }

    /// <summary>The number of probe samples of the qualified runtime that the lowering took.</summary>
    public int ProbeCount { get; }

    /// <summary>The number of equal steps of the source window that new keys are placed on.</summary>
    public int LatticeSteps { get; }

    /// <summary>Why the analytic certificate was not used: its own refusal message, quoted unchanged.</summary>
    public string CertificateRefusal { get; }

    /// <summary>Whether every kept interval met the allowance at its probes.</summary>
    public bool IsWithinAllowance => ResolutionIntervals == 0 && BudgetIntervals == 0;

    /// <summary>Whether the key bound stopped the lowering before its rule was satisfied.</summary>
    public bool IsBudgetLimited => BudgetIntervals != 0;
}
