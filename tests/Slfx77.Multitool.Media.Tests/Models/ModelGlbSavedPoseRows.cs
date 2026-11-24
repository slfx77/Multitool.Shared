// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>
///     Compares a resolved GLB report with a written one. Only the saved-pose position and normal rows may differ,
///     because a write measures the saved file and resolution does not.
/// </summary>
internal static class ModelGlbSavedPoseRows
{
    /// <summary>
    ///     Requires the same identities in the same order, equal rows except the two saved-pose rows, and each of those
    ///     planned in the resolved report and measured in the written one: Approximated within its limit, or Degraded
    ///     beyond it when the caller expects a miss. An unmeasured saved-pose row must be written unchanged, and a
    ///     normal row may become unmeasured when the file has no comparable normal.
    /// </summary>
    /// <param name="resolved">The report from ResolveFidelity or ResolvePlan.</param>
    /// <param name="written">The report of the completed write.</param>
    /// <param name="degraded">Whether the saved file's positions are expected to exceed their limit.</param>
    /// <param name="normalDegraded">Whether the saved file's normals are expected to exceed their limit.</param>
    /// <returns>
    ///     The measured saved-pose position row, or null when the document was not sampled: it has no saved-pose row,
    ///     or its unmeasured row is written as resolved.
    /// </returns>
    internal static ModelFidelityRow? AssertWrittenMatchesResolved(ModelFidelityReport resolved,
        ModelFidelityReport written, bool degraded = false, bool normalDegraded = false)
    {
        Assert.Equal(resolved.Rows.Select(static row => (row.Target, row.FeatureId)),
            written.Rows.Select(static row => (row.Target, row.FeatureId)));
        ModelFidelityRow? measured = null;
        for (var index = 0; index < resolved.Rows.Count; index++)
        {
            var before = resolved.Rows[index];
            var after = written.Rows[index];
            if (before.FeatureId == ModelGlbSavedNormalFidelity.FeatureId &&
                before.ReasonCode != ModelGlbSavedNormalFidelity.UnmeasuredReason)
            {
                AssertMeasuredNormal(before, after, normalDegraded);
                continue;
            }

            if (before.FeatureId != ModelGlbSavedPoseFidelity.FeatureId ||
                before.ReasonCode == ModelGlbSavedPoseFidelity.UnmeasuredReason)
            {
                Assert.Equal(before, after);
                continue;
            }

            Assert.Equal(ModelGlbSavedPoseFidelity.Target, before.Target);
            Assert.Equal(ModelGlbSavedPoseFidelity.PlannedReason, before.ReasonCode);
            Assert.Equal(degraded ? ModelGlbSavedPoseFidelity.ExceededReason : ModelGlbSavedPoseFidelity.MeasuredReason,
                after.ReasonCode);
            Assert.Equal(degraded ? ModelFidelityOutcome.Degraded : ModelFidelityOutcome.Approximated, after.Outcome);
            Assert.Equal(before.Bounds!.MaximumError, after.Bounds!.MaximumError);
            Assert.NotNull(after.Bounds.ObservedError);
            Assert.Equal(!degraded, after.Bounds.IsWithinLimit);
            measured = after;
        }

        return measured;
    }

    /// <summary>Requires the written report's measured saved-pose normal row.</summary>
    /// <param name="written">The report of the completed write.</param>
    /// <returns>The measured normal row, Approximated or Degraded.</returns>
    internal static ModelFidelityRow MeasuredNormal(ModelFidelityReport written)
    {
        var row = Assert.Single(written.Rows, static row => row.FeatureId == ModelGlbSavedNormalFidelity.FeatureId);
        Assert.Equal(ModelGlbSavedNormalFidelity.Target, row.Target);
        Assert.Contains(row.ReasonCode,
            new[] { ModelGlbSavedNormalFidelity.MeasuredReason, ModelGlbSavedNormalFidelity.ExceededReason });
        return row;
    }

    /// <summary>Requires a planned normal row to be written as its measurement, or as unmeasured.</summary>
    /// <param name="before">The planned row.</param>
    /// <param name="after">The written row.</param>
    /// <param name="degraded">Whether the normals are expected to exceed the limit.</param>
    private static void AssertMeasuredNormal(ModelFidelityRow before, ModelFidelityRow after, bool degraded)
    {
        Assert.Equal(ModelGlbSavedNormalFidelity.Target, before.Target);
        Assert.Equal(ModelGlbSavedNormalFidelity.PlannedReason, before.ReasonCode);
        if (after.ReasonCode == ModelGlbSavedNormalFidelity.UnmeasuredReason)
        {
            Assert.False(degraded);
            Assert.Equal(ModelFidelityOutcome.Metadata, after.Outcome);
            Assert.Null(after.Bounds);
            return;
        }

        Assert.Equal(degraded ? ModelGlbSavedNormalFidelity.ExceededReason : ModelGlbSavedNormalFidelity.MeasuredReason,
            after.ReasonCode);
        Assert.Equal(degraded ? ModelFidelityOutcome.Degraded : ModelFidelityOutcome.Approximated, after.Outcome);
        Assert.Equal(ModelGlbSavedNormalFidelity.LimitDegrees, after.Bounds!.MaximumError);
        Assert.NotNull(after.Bounds.ObservedError);
        Assert.Equal(!degraded, after.Bounds.IsWithinLimit);
    }
}
