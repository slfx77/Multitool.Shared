// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>
///     Separates an ordinary-route clip's saved-pose rows from its animation rows, and pins their planned form, so a
///     test about a clip's animation rows keeps its count while the saved-pose rows are still checked.
/// </summary>
internal static class BlendOrdinaryClipRows
{
    /// <summary>The rows of one clip other than its two saved-pose rows, in plan order.</summary>
    /// <param name="plan">The plan.</param>
    /// <param name="clip">The animation index.</param>
    /// <returns>The clip's animation rows.</returns>
    internal static IReadOnlyList<ModelFidelityRow> Animation(ModelWritePlan plan, int clip = 0)
    {
        return BlendFidelityRows.Of(plan, BlendFidelityRows.Animation(clip)).Where(static row => !IsSavedPose(row))
            .ToList();
    }

    /// <summary>
    ///     Requires a written clip's planned saved-pose rows: position and normal, Approximated and pending the
    ///     sample, with the 0.5 mm (times the export scale) and 0.1 degree limits as their observed error.
    /// </summary>
    /// <param name="plan">The plan.</param>
    /// <param name="clip">The animation index.</param>
    internal static void ExpectPlanned(ModelWritePlan plan, int clip = 0)
    {
        var rows = BlendFidelityRows.Of(plan, BlendFidelityRows.Animation(clip)).Where(IsSavedPose).ToList();
        Assert.Equal(2, rows.Count);
        var position = Assert.Single(rows, static row => row.FeatureId == BlendOrdinarySampling.PositionFeature);
        BlendFidelityRows.Expect(position, ModelFidelityOutcome.Approximated,
            "ordinary-geometry-position-sample-pending");
        var limit = BlendFidelityBounds.PositionMaximumMeters * plan.Options.Scale;
        Assert.Equal((limit, limit), (position.Bounds!.MaximumError, position.Bounds.ObservedError!.Value));
        var normal = Assert.Single(rows, static row => row.FeatureId == BlendOrdinarySampling.NormalFeature);
        BlendFidelityRows.Expect(normal, ModelFidelityOutcome.Approximated, "ordinary-geometry-normal-sample-pending");
        Assert.Equal((.1, .1), (normal.Bounds!.MaximumError, normal.Bounds.ObservedError!.Value));
    }

    /// <summary>Requires that a clip the package does not write has no saved-pose row.</summary>
    /// <param name="plan">The plan.</param>
    /// <param name="clip">The animation index.</param>
    internal static void ExpectNone(ModelWritePlan plan, int clip)
    {
        Assert.DoesNotContain(BlendFidelityRows.Of(plan, BlendFidelityRows.Animation(clip)), IsSavedPose);
    }

    /// <summary>Requires the document's two saved rest rows: Metadata, not measured, without bounds.</summary>
    /// <param name="plan">The plan.</param>
    internal static void ExpectRestNotMeasured(ModelWritePlan plan)
    {
        var document = BlendFidelityRows.Of(plan, BlendFidelityRows.Document);
        var position = Assert.Single(document,
            static row => row.FeatureId == BlendOrdinarySampling.RestPositionFeature);
        BlendFidelityRows.Expect(position, ModelFidelityOutcome.Metadata, "ordinary-geometry-rest-position-unmeasured");
        Assert.Null(position.Bounds);
        var normal = Assert.Single(document, static row => row.FeatureId == BlendOrdinarySampling.RestNormalFeature);
        BlendFidelityRows.Expect(normal, ModelFidelityOutcome.Metadata, "ordinary-geometry-normal-unmeasured");
        Assert.Null(normal.Bounds);
    }

    /// <summary>Whether a row is one of the ordinary route's per-clip saved-pose rows.</summary>
    private static bool IsSavedPose(ModelFidelityRow row)
    {
        return row.FeatureId is BlendOrdinarySampling.PositionFeature or BlendOrdinarySampling.NormalFeature;
    }
}
