// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>
///     Builds saved-pose measurements for writer tests that stub the sampling process, so the default run never starts
///     Blender.
/// </summary>
internal static class BlendSavedPoseStub
{
    /// <summary>A sampling stub whose every requested clip compares one vertex exactly equal to its source.</summary>
    /// <param name="check">The writer's prepared check.</param>
    /// <param name="stagedPath">The staged file, which must exist.</param>
    /// <param name="token">Unused; the stub does no work.</param>
    /// <returns>A measurement within the limit for every clip.</returns>
    internal static Task<BlendSavedPoseMeasurement> Matching(BlendSavedPoseAcceptance check, string stagedPath,
        CancellationToken token)
    {
        Xunit.Assert.True(File.Exists(stagedPath));
        return Task.FromResult(Measured(check, 0));
    }

    /// <summary>A measurement whose every requested clip compares one vertex at the given distance.</summary>
    /// <param name="check">The writer's prepared check, supplying the route, clips and option scale.</param>
    /// <param name="offset">The distance in saved-file units (metres times the option scale).</param>
    /// <returns>One measured clip per requested clip.</returns>
    internal static BlendSavedPoseMeasurement Measured(BlendSavedPoseAcceptance check, float offset)
    {
        var scale = check.OptionScale;
        var clips = check.Request.Clips.Select(clip =>
        {
            var scan = new SceneVertexDeviationScan(BlendSavedPoseAcceptance.LimitMetres * scale, scale);
            _ = scan.Observe(clip.ClipIndex, clip.Times[0], 0, [Vector3.Zero], [new Vector3(offset, 0, 0)]);
            return new BlendSavedPoseMeasurement.Clip(clip.ClipIndex, "stub clip", scan,
                new ScenePoseInstance(0, 0, 0, null), "stub object");
        }).ToArray();
        return new BlendSavedPoseMeasurement(clips, scale, BlendSavedPoseRows.Prefix(check.Route));
    }
}
