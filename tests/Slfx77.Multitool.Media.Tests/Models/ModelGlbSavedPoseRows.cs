// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>
///     Compares a resolved GLB report with a written one. Only the saved-pose row may differ, because a write measures
///     the saved file and resolution does not.
/// </summary>
internal static class ModelGlbSavedPoseRows
{
    /// <summary>
    ///     Requires the same identities in the same order, equal rows except the saved-pose row, and that row
    ///     planned in the resolved report and measured in the written one: Approximated within the limit, or
    ///     Degraded beyond it when the caller expects a miss. An unmeasured saved-pose row must be written unchanged.
    /// </summary>
    /// <param name="resolved">The report from ResolveFidelity or ResolvePlan.</param>
    /// <param name="written">The report of the completed write.</param>
    /// <param name="degraded">Whether the saved file is expected to exceed the limit.</param>
    /// <returns>
    ///     The measured saved-pose row, or null when the document was not sampled: it has no saved-pose row, or its
    ///     unmeasured row is written as resolved.
    /// </returns>
    internal static ModelFidelityRow? AssertWrittenMatchesResolved(ModelFidelityReport resolved,
        ModelFidelityReport written, bool degraded = false)
    {
        Assert.Equal(resolved.Rows.Select(static row => (row.Target, row.FeatureId)),
            written.Rows.Select(static row => (row.Target, row.FeatureId)));
        ModelFidelityRow? measured = null;
        for (var index = 0; index < resolved.Rows.Count; index++)
        {
            var before = resolved.Rows[index];
            var after = written.Rows[index];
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
}
