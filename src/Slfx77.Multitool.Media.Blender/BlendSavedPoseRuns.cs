// SPDX-License-Identifier: 0BSD

using System.Globalization;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Divides a saved-pose request into consecutive Blender runs whose receipts each fit the bound.</summary>
/// <remarks>
///     <para>
///         One run's receipt holds its identity section and one block per sampled time. When the whole request fits
///         the bound, the request itself is the only run. Otherwise each run takes as many consecutive times as fit,
///         continuing a clip across runs when needed, so concatenating the runs' clips and times in order gives the
///         request's clips and times exactly. Every run is a request of its own (route, normal selection, hash), so a
///         receipt can answer only the run it was written for.
///     </para>
///     <para>
///         This bounds the disk the receipt of one Blender process occupies; it does not bound the total sampling work,
///         which the schedule's own bound (<see cref="Slfx77.Multitool.Core.Models.Export.SceneDenseSampleSchedule" />)
///         and the writer's deadline limit.
///     </para>
/// </remarks>
internal static class BlendSavedPoseRuns
{
    /// <summary>Divides a request into runs whose receipts each fit the bound, keeping clip and time order.</summary>
    /// <param name="request">The full request.</param>
    /// <param name="identityBytes">The largest identity section one run's receipt can hold.</param>
    /// <param name="blockBytes">The largest time block one run's receipt can hold.</param>
    /// <param name="maximumBytes">The bound of one run's receipt.</param>
    /// <param name="token">Cancels slicing and serialization.</param>
    /// <returns>The request itself when it fits one run, otherwise the runs in sampling order.</returns>
    /// <exception cref="NotSupportedException">Not even one time block fits beside the identity section.</exception>
    internal static IReadOnlyList<BlendSavedPoseRequest> Split(BlendSavedPoseRequest request, long identityBytes,
        long blockBytes, long maximumBytes, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (BlendSavedPoseReceipt.LayoutBytes(request.TimeCount, blockBytes, identityBytes) <= maximumBytes)
        {
            return [request];
        }

        var perRun = blockBytes <= 0 ? long.MaxValue : (maximumBytes - identityBytes) / blockBytes;
        if (perRun < 1)
        {
            throw new NotSupportedException(string.Format(CultureInfo.InvariantCulture,
                "One sampled time needs {0} bytes beside a {1}-byte identity section, beyond the saved-pose bound " +
                "of {2} bytes per run.", blockBytes, identityBytes, maximumBytes));
        }

        var runs = new List<BlendSavedPoseRequest>();
        var pending = new List<BlendSavedPoseRequest.Clip>();
        var room = perRun;
        foreach (var clip in request.Clips)
        {
            var start = 0;
            while (start < clip.Times.Length)
            {
                token.ThrowIfCancellationRequested();
                var take = (int)Math.Min(room, clip.Times.Length - start);
                pending.Add(new BlendSavedPoseRequest.Clip(clip.ClipIndex, clip.Times[start..(start + take)]));
                start += take;
                room -= take;
                if (room == 0)
                {
                    runs.Add(new BlendSavedPoseRequest(request.Route, pending, request.Normals, token));
                    pending = [];
                    room = perRun;
                }
            }
        }

        if (pending.Count != 0)
        {
            runs.Add(new BlendSavedPoseRequest(request.Route, pending, request.Normals, token));
        }

        return runs;
    }
}
