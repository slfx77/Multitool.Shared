// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Blender.Package;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>
///     Measures a staged animated .blend by sampling the saved file densely in Blender and comparing every saved
///     vertex with its source vertex, before the writer commits the file.
/// </summary>
/// <remarks>
///     <para>
///         Every route that writes clips is sampled: the direct editable-action route, the matrix-controller route and
///         the ordinary route. None of them runs a geometry proof that decides the file; this measurement is what the
///         write reports. The ordinary route also compares corner normals (<see cref="BlendSavedPoseNormals" />).
///     </para>
///     <para>
///         A clip whose worst vertex or normal is beyond its limit does not refuse the file: the measurement
///         (<see cref="BlendSavedPoseMeasurement" />) reports that clip's row as Degraded and the writer publishes the
///         file. The check refuses only what it cannot measure: a saved structure the route does not write (refused by
///         <see cref="BlendSavedPoseReceipt" />), a failed or malformed sampling run, a rig or mesh object that does
///         not correspond to the source, a clip that compared no vertex, and a position that is not finite in the
///         source or in the saved file. A non-finite saved position is refused rather than reported, because it is not
///         a distance that a row could state, and a file whose skin reaches NaN or infinity is unusable rather than
///         imprecise.
///     </para>
///     <para>
///         Times: every clip is sampled at the <see cref="BlendSavedPoseRequest" /> schedule (every source and Blender
///         key time exactly, 32 equal steps between adjacent key times, and the clip end).
///     </para>
///     <para>
///         Runs: one Blender run's receipt is bounded by <see cref="BlendSavedPoseReceipt.MaximumReceiptBytes" />. A
///         request whose receipt would exceed it is sampled in consecutive runs (<see cref="Runs" />), each over a
///         slice of the same times; the session (<see cref="BlendSavedPoseSession" />) keeps one scan per clip across
///         them, so the measurement is the same as one run's. Only one run's receipt exists at a time. A check whose
///         single time block cannot fit beside its identity section, or with more vertices than
///         <see cref="BlendSavedPoseReceipt.MaximumVertices" /> or corner normals than
///         <see cref="BlendSavedPoseReceipt.MaximumCorners" />, is refused before Blender runs.
///     </para>
///     <para>
///         Depth bias: the importer's mt_depth_bias DISPLACE modifier moves a depth-biased primitive exactly 0.5 mm
///         times the option scale along its normal, an offset the writer reports separately as an approved
///         approximation. Because it equals the limit, the sampling process hides those modifiers before the first
///         evaluation (it never saves the file) and reports the count as depthBiasHidden in the receipt index, so this
///         check measures the skinned surface alone. For the same reason of evaluation, it clears hide_viewport and
///         its drivers on every object and collection, which change no position and no normal of the source pose.
///     </para>
///     <para>
///         Limit: 0.5 mm times the option scale, in the saved file's units (metres times the option scale), and 0.1
///         degree for a normal. Memory: one source workspace reused for every time, one time block of saved positions
///         and normals, and two scratch arrays of the largest draw; each clip keeps one scan holding only its running
///         worst case. A miss does not stop the sampling, so every clip is measured; a non-finite position stops it at
///         the end of its clip.
///     </para>
/// </remarks>
internal sealed class BlendSavedPoseAcceptance
{
    /// <summary>The largest accepted distance from a saved vertex to its source, in metres before scale.</summary>
    internal const double LimitMetres = BlendFidelityBounds.PositionMaximumMeters;

    private readonly ModelDocument _source;
    private readonly double[] _root;

    private BlendSavedPoseAcceptance(ModelDocument source, double optionScale, double[] root,
        BlendSavedPoseRequest request, IReadOnlyList<BlendSavedPoseRequest> runs)
    {
        _source = source;
        OptionScale = optionScale;
        _root = root;
        Request = request;
        Runs = runs;
    }

    /// <summary>The route, clips and times Blender samples.</summary>
    internal BlendSavedPoseRequest Request { get; }

    /// <summary>The consecutive runs that sample <see cref="Request" />; the request alone when one run fits.</summary>
    internal IReadOnlyList<BlendSavedPoseRequest> Runs { get; }

    /// <summary>The route that built the saved file.</summary>
    internal BlendExportRoute Route => Request.Route;

    /// <summary>The output scale the distances and the limit are stated in.</summary>
    internal double OptionScale { get; }

    /// <summary>Prepares the check for the direct rigs the writer is about to save.</summary>
    /// <param name="set">The prepared direct rigs, holding the exact source and option scale.</param>
    /// <param name="token">Cancels scheduling.</param>
    /// <returns>The check to run on the staged file.</returns>
    /// <exception cref="NotSupportedException">
    ///     A clip cannot be scheduled or one time block exceeds the receipt bound.
    /// </exception>
    internal static BlendSavedPoseAcceptance Create(BlendDirectRigSet set, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(set);
        return Create(set.Source, set.OptionScale, set.Rigs, token);
    }

    /// <summary>Prepares the direct-route check for a source, an option scale and optional written channels.</summary>
    /// <param name="source">The exact document being exported.</param>
    /// <param name="optionScale">The finite positive output scale.</param>
    /// <param name="rigs">The written editable actions whose key times join the schedule, or null.</param>
    /// <param name="token">Cancels scheduling.</param>
    /// <returns>The check to run on the staged file.</returns>
    /// <exception cref="NotSupportedException">
    ///     A clip cannot be scheduled or one time block exceeds the receipt bound.
    /// </exception>
    internal static BlendSavedPoseAcceptance Create(ModelDocument source, double optionScale,
        IReadOnlyList<BlendDirectRigActions>? rigs, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(source);
        return ForRequest(source, optionScale, BlendSavedPoseRequest.FromSource(source, rigs, token), token);
    }

    /// <summary>Prepares the check for a matrix-controller write.</summary>
    /// <param name="source">The exact document being exported.</param>
    /// <param name="optionScale">The finite positive output scale.</param>
    /// <param name="preparation">The plan's candidate owner, whose native keys the package writes.</param>
    /// <param name="token">Cancels scheduling.</param>
    /// <returns>The check to run on the staged file.</returns>
    /// <exception cref="NotSupportedException">
    ///     A clip cannot be scheduled or one time block exceeds the receipt bound.
    /// </exception>
    internal static BlendSavedPoseAcceptance CreateForMatrixControllers(ModelDocument source, double optionScale,
        BlendGrannySrtPreparation preparation, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(source);
        return ForRequest(source, optionScale,
            BlendSavedPoseRequest.FromMatrixControllers(source, preparation, token), token);
    }

    /// <summary>Prepares the check for an ordinary write from the request its plan scheduled.</summary>
    /// <param name="source">The exact document being exported.</param>
    /// <param name="optionScale">The finite positive output scale.</param>
    /// <param name="request">The ordinary request the plan built (<see cref="BlendOrdinarySampling" />).</param>
    /// <param name="token">Cancels the layout count.</param>
    /// <returns>The check to run on the staged file.</returns>
    /// <exception cref="ArgumentException">The request is not an ordinary request.</exception>
    /// <exception cref="NotSupportedException">One time block exceeds the receipt bound.</exception>
    internal static BlendSavedPoseAcceptance CreateForOrdinary(ModelDocument source, double optionScale,
        BlendSavedPoseRequest request, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(request);
        if (request.Route != BlendExportRoute.Ordinary)
        {
            throw new ArgumentException("The request does not sample an ordinary file.", nameof(request));
        }

        return ForRequest(source, optionScale, request, token);
    }

    /// <summary>States why a request cannot be sampled at all, or returns null when its runs fit the bounds.</summary>
    /// <param name="source">The exact document being exported.</param>
    /// <param name="request">The request.</param>
    /// <param name="token">Cancels the count.</param>
    /// <returns>A sentence fragment naming the exceeded bound, or null.</returns>
    internal static string? Unaffordable(ModelDocument source, BlendSavedPoseRequest request, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(request);
        var (vertices, corners) = Layout(source, request.Normals, token);
        var identity = vertices * 16;
        var block = vertices * 12 + corners * 16;
        if (vertices > BlendSavedPoseReceipt.MaximumVertices || corners > BlendSavedPoseReceipt.MaximumCorners ||
            identity + block > BlendSavedPoseReceipt.MaximumReceiptBytes)
        {
            return string.Format(CultureInfo.InvariantCulture,
                "sampling the saved file needs {0} vertices and {1} corner normals per time, beyond the saved-pose " +
                "bound of {2} vertices, {3} corners and {4} bytes per run", vertices, corners,
                BlendSavedPoseReceipt.MaximumVertices, BlendSavedPoseReceipt.MaximumCorners,
                BlendSavedPoseReceipt.MaximumReceiptBytes);
        }

        return null;
    }

    /// <summary>Samples the staged file in Blender, run after run, and measures it.</summary>
    /// <param name="environment">The located Blender and the writer's execution limits.</param>
    /// <param name="executable">The writer's pinned executable, or null.</param>
    /// <param name="stagedPath">The complete staged .blend.</param>
    /// <param name="workingDirectory">The writer's temporary directory for the request and receipt.</param>
    /// <param name="token">The writer's deadline and caller cancellation.</param>
    /// <returns>The measurement of every clip, within the limit or not, with each clip's worst place.</returns>
    /// <exception cref="InvalidOperationException">
    ///     The saved structure is refused, nothing was compared, or a position is not finite.
    /// </exception>
    /// <exception cref="InvalidDataException">
    ///     Sampling failed, its receipt is malformed, or a rig or mesh object does not correspond to the source.
    /// </exception>
    internal async Task<BlendSavedPoseMeasurement> MeasureAsync(BlendWriterEnvironment environment,
        BlendExecutableLease? executable, string stagedPath, string workingDirectory, CancellationToken token)
    {
        var session = new BlendSavedPoseSession(_source, OptionScale, _root, Request, token);
        foreach (var run in Runs)
        {
            _ = await BlendSavedPoseSampler.SampleAsync(environment, executable, stagedPath, workingDirectory, run,
                (receipt, cancel) =>
                {
                    session.Consume(receipt, cancel);
                    return true;
                }, token).ConfigureAwait(false);
        }

        return session.Finish(token);
    }

    /// <summary>Compares every sampled saved vertex with its source vertex at the same time, clip by clip.</summary>
    /// <param name="receipt">The receipt answering <see cref="Request" /> in one run, at its first time block.</param>
    /// <param name="token">Cancels evaluation and reading.</param>
    /// <returns>One measured scan per requested clip, in request order, with its worst place and object.</returns>
    /// <exception cref="ArgumentException">The receipt answers another request, or the check needs runs.</exception>
    /// <exception cref="InvalidOperationException">
    ///     A position is not finite in the source or the saved file, naming side, instance, vertex, clip, time and
    ///     object; or a clip compared no vertex, or no clip was requested.
    /// </exception>
    /// <exception cref="InvalidDataException">A rig or mesh object does not correspond to the source.</exception>
    internal BlendSavedPoseMeasurement Measure(BlendSavedPoseReceipt receipt, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        if (Runs.Count != 1 || !ReferenceEquals(receipt.Request, Request))
        {
            throw new ArgumentException("The receipt answers another saved-pose request.", nameof(receipt));
        }

        var session = new BlendSavedPoseSession(_source, OptionScale, _root, Request, token);
        session.Consume(receipt, token);
        return session.Finish(token);
    }

    /// <summary>Builds the check for a request and divides it into runs before Blender runs.</summary>
    /// <exception cref="NotSupportedException">One time block exceeds a bound.</exception>
    private static BlendSavedPoseAcceptance ForRequest(ModelDocument source, double optionScale,
        BlendSavedPoseRequest request, CancellationToken token)
    {
        var matrix = BlenderPackageRootManifest.FromDocument(source, optionScale).Matrix;
        var root = new double[16];
        for (var index = 0; index < root.Length; index++)
        {
            root[index] = matrix[index];
        }

        if (Unaffordable(source, request, token) is { } reason)
        {
            throw new NotSupportedException(char.ToUpperInvariant(reason[0]) + reason[1..] + ".");
        }

        // The identity section holds at most 16 bytes per vertex; the corners are an upper count of what the
        // importer keeps (it drops faces that repeat a vertex), so every run's actual receipt fits its bound.
        var (vertices, corners) = Layout(source, request.Normals, token);
        var runs = BlendSavedPoseRuns.Split(request, vertices * 16, vertices * 12 + corners * 16,
            BlendSavedPoseReceipt.MaximumReceiptBytes, token);
        return new BlendSavedPoseAcceptance(source, optionScale, root, request, runs);
    }

    /// <summary>
    ///     Counts the vertices the importer creates (one per distinct point when welded, else one each) and, when
    ///     normals are read, an upper count of the corners of every unwelded Vertex-normal primitive.
    /// </summary>
    private static (long Vertices, long Corners) Layout(ModelDocument source, bool normals, CancellationToken token)
    {
        long vertices = 0;
        long corners = 0;
        foreach (var node in source.Nodes)
        {
            token.ThrowIfCancellationRequested();
            if (node.MeshIndex is not { } mesh)
            {
                continue;
            }

            foreach (var primitive in source.Meshes[mesh].Primitives)
            {
                vertices += primitive.PointIndices is { } points
                    ? points.Values.Distinct().Count()
                    : primitive.Vertices.Count;
                if (normals && primitive.NormalMode == SceneNormalMode.Vertex && primitive.PointIndices is null)
                {
                    corners += primitive.Faces?.CornerIndices.Count ?? primitive.Indices.Count;
                }
            }
        }

        return (vertices, corners);
    }
}
