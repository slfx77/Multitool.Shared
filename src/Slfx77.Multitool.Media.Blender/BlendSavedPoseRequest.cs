// SPDX-License-Identifier: 0BSD

using System.Buffers;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Holds the route, the clips and the exact clip-local times at which Blender samples a saved file.</summary>
/// <remarks>
///     <para>
///         Direct editable-action route: the times of each clip are a <see cref="SceneDenseSampleSchedule" /> built
///         from the union of the source clip's key times (Granny 2 and Granny 1 knots alike) and the key times of the
///         editable Blender channels written for that clip. Both are already clip-local seconds, because the direct
///         route admits no clip or track clock. The direct request also asks the script for corner normals
///         (<see cref="Normals" />): the direct route transports skinned normals, and each clip's normal row states the
///         measured worst angle.
///     </para>
///     <para>
///         Matrix-controller route: the times are built from the union of the native key times the package writes for
///         every driven channel of the clip (<see cref="BlendAnimationCurves.Lower" /> with the plan's candidate
///         owner, already retimed through any clip or track clock into clip-local playback seconds) and the source key
///         times of every unclocked transform or matrix track, ending at the clip's playback duration
///         (<see cref="BlendAnimationAdmission.Duration" />).
///     </para>
///     <para>
///         Ordinary route: the same key times as the matrix-controller route, with the source key times of every
///         unclocked Euler axis and morph weight curve added; curves of property tracks (material, layer and visibility
///         values) move no vertex and no normal, so their keys do not join the schedule. Each channel's degree is
///         declared (<see cref="BlendOrdinarySchedule" />), so a span that only low-degree channels bracket gets
///         <see cref="SceneDenseSampleSchedule.LowDegreeStepsPerSpan" /> steps instead of
///         <see cref="SceneDenseSampleSchedule.StepsPerSpan" />. The ordinary request also asks the script for corner
///         normals (<see cref="Normals" />).
///     </para>
///     <para>
///         The source knots are where a convention fault between the source and Blender shows; the Blender knots
///         bound the cubic spans of the saved curves when construction moved or added keys.
///     </para>
///     <para>
///         The request carries every time as its Float32 bit pattern, so the script evaluates exactly these instants
///         and never builds a schedule of its own. It also carries the route, whether corner normals are read, the
///         frame rate the importer keyed the actions at (<see cref="BlendAnimationAdmission.FramesPerSecond" />, the
///         same 32 as ANIMATION_FPS in the Python contract) and the receipt bounds, which the script enforces before
///         writing a byte.
///     </para>
///     <para>
///         A request whose receipt would exceed one run's bound is sampled as consecutive runs
///         (<see cref="BlendSavedPoseRuns" />), each a request of its own over a slice of the same clips and times, in
///         the same order.
///     </para>
///     <para>
///         The serialized bytes are built once; <see cref="Hash" /> is their SHA-256, which the receipt must echo so
///         that a stale receipt cannot answer this request.
///     </para>
/// </remarks>
internal sealed class BlendSavedPoseRequest
{
    /// <summary>The request protocol version the script accepts.</summary>
    internal const int Version = 3;

    /// <summary>The largest serialized request, the same allowance as the other native requests.</summary>
    internal const int MaximumRequestBytes = 64 * 1024 * 1024;

    /// <summary>The script's name for the direct editable-action route.</summary>
    internal const string DirectRouteName = "directActions";

    /// <summary>The script's name for the matrix-controller route.</summary>
    internal const string MatrixRouteName = "matrixControllers";

    /// <summary>The script's name for the ordinary route.</summary>
    internal const string OrdinaryRouteName = "ordinary";

    /// <summary>The largest frame Blender's scene accepts, as ANIMATION_MAXIMUM_FRAME in the Python contract.</summary>
    private const double MaximumFrame = 1_048_574;

    private readonly byte[] _bytes;

    /// <summary>Validates and copies the clips of a direct-route request, then serializes and hashes it.</summary>
    /// <param name="clips">The clips to sample, in ascending distinct clip order, each with ascending times.</param>
    /// <param name="token">Cancels validation and serialization.</param>
    /// <exception cref="ArgumentException">A clip is out of order or a time is not a valid ascending time.</exception>
    /// <exception cref="NotSupportedException">The serialized request exceeds its byte allowance.</exception>
    internal BlendSavedPoseRequest(IReadOnlyList<Clip> clips, CancellationToken token)
        : this(BlendExportRoute.DirectActions, clips, token)
    {
    }

    /// <summary>Validates and copies the clips of a request that reads positions only.</summary>
    /// <param name="route">The route that built the saved file.</param>
    /// <param name="clips">The clips to sample, in ascending distinct clip order, each with ascending times.</param>
    /// <param name="token">Cancels validation and serialization.</param>
    /// <exception cref="ArgumentException">A clip is out of order or a time is not a valid ascending time.</exception>
    /// <exception cref="NotSupportedException">The serialized request exceeds its byte allowance.</exception>
    internal BlendSavedPoseRequest(BlendExportRoute route, IReadOnlyList<Clip> clips, CancellationToken token)
        : this(route, clips, false, token)
    {
    }

    /// <summary>Validates and copies the clips, then serializes and hashes the request.</summary>
    /// <param name="route">The route that built the saved file.</param>
    /// <param name="clips">The clips to sample, in ascending distinct clip order, each with ascending times.</param>
    /// <param name="normals">Whether the script also reads the evaluated corner normals.</param>
    /// <param name="token">Cancels validation and serialization.</param>
    /// <exception cref="ArgumentOutOfRangeException">The route is not a known route.</exception>
    /// <exception cref="ArgumentException">A clip is out of order or a time is not a valid ascending time.</exception>
    /// <exception cref="NotSupportedException">The serialized request exceeds its byte allowance.</exception>
    internal BlendSavedPoseRequest(BlendExportRoute route, IReadOnlyList<Clip> clips, bool normals,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(clips);
        RouteName = route switch
        {
            BlendExportRoute.DirectActions => DirectRouteName,
            BlendExportRoute.MatrixControllers => MatrixRouteName,
            BlendExportRoute.Ordinary => OrdinaryRouteName,
            _ => throw new ArgumentOutOfRangeException(nameof(route), route, "The route is not known.")
        };
        Route = route;
        Normals = normals;
        var copy = new Clip[clips.Count];
        long times = 0;
        var previous = -1;
        for (var index = 0; index < copy.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            var clip = clips[index] ?? throw new ArgumentException("A sampled clip is null.", nameof(clips));
            if (clip.ClipIndex <= previous || clip.Times is not { Length: > 0 } source)
            {
                throw new ArgumentException("Sampled clips must be ascending and each needs a time.", nameof(clips));
            }

            var copied = (float[])source.Clone();
            for (var sample = 0; sample < copied.Length; sample++)
            {
                var seconds = copied[sample];
                // Positive bit patterns only: +0 and finite positive times, so the script's bit order is time order.
                if (BitConverter.SingleToUInt32Bits(seconds) > 0x7f7fffffu ||
                    (double)seconds * BlendAnimationAdmission.FramesPerSecond > MaximumFrame ||
                    (sample > 0 && !(seconds > copied[sample - 1])))
                {
                    throw new ArgumentException(string.Format(CultureInfo.InvariantCulture,
                        "Clip {0} has an invalid or unordered sample time.", clip.ClipIndex), nameof(clips));
                }
            }

            previous = clip.ClipIndex;
            times += copied.Length;
            copy[index] = new Clip(clip.ClipIndex, copied);
        }

        Clips = Array.AsReadOnly(copy);
        TimeCount = times;
        _bytes = Serialize(RouteName, normals, copy, token);
        Hash = Convert.ToHexStringLower(SHA256.HashData(_bytes));
    }

    /// <summary>The route that built the saved file.</summary>
    internal BlendExportRoute Route { get; }

    /// <summary>Whether the script also reads the evaluated corner normals of unwelded Vertex-normal objects.</summary>
    internal bool Normals { get; }

    /// <summary>The script's name for <see cref="Route" />.</summary>
    internal string RouteName { get; }

    /// <summary>The clips in request order.</summary>
    internal IReadOnlyList<Clip> Clips { get; }

    /// <summary>The number of sampled times over all clips.</summary>
    internal long TimeCount { get; }

    /// <summary>The frame rate both importer routes key every action at.</summary>
    internal int FramesPerSecond => BlendAnimationAdmission.FramesPerSecond;

    /// <summary>The lowercase hexadecimal SHA-256 of <see cref="Bytes" />.</summary>
    internal string Hash { get; }

    /// <summary>The exact UTF-8 JSON request the sampler writes for the script.</summary>
    internal ReadOnlyMemory<byte> Bytes => _bytes;

    /// <summary>Builds the direct-route request, with corner normals, for every clip of a source.</summary>
    /// <param name="source">The exact document the writer exports.</param>
    /// <param name="rigs">The editable actions per rig, whose key times join the schedule; null adds none.</param>
    /// <param name="token">Cancels the traversal.</param>
    /// <returns>A request sampling every clip of the source and reading corner normals.</returns>
    /// <exception cref="NotSupportedException">
    ///     A clip has a clock or a channel kind the direct route never writes, or a schedule exceeds its bound.
    /// </exception>
    internal static BlendSavedPoseRequest FromSource(ModelDocument source, IReadOnlyList<BlendDirectRigActions>? rigs,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(source);
        var clips = new Clip[source.Animations.Count];
        for (var clip = 0; clip < clips.Length; clip++)
        {
            token.ThrowIfCancellationRequested();
            var animation = source.Animations[clip];
            var keys = KeyTimes(animation, clip);
            if (rigs is not null)
            {
                AddChannels(keys, rigs, clip);
            }

            var schedule = new SceneDenseSampleSchedule(keys, animation.DurationSeconds);
            clips[clip] = new Clip(clip, schedule.Times.ToArray());
        }

        return new BlendSavedPoseRequest(BlendExportRoute.DirectActions, clips, true, token);
    }

    /// <summary>Builds the matrix-controller request for every clip of a source.</summary>
    /// <param name="source">The exact document the writer exports.</param>
    /// <param name="preparation">The plan's candidate owner, whose native keys the package writes.</param>
    /// <param name="token">Cancels the traversal and key lowering.</param>
    /// <returns>A request sampling every clip of the source.</returns>
    /// <exception cref="NotSupportedException">A channel cannot be lowered or a schedule exceeds its bound.</exception>
    internal static BlendSavedPoseRequest FromMatrixControllers(ModelDocument source,
        BlendGrannySrtPreparation preparation, CancellationToken token)
    {
        return FromLoweredCurves(BlendExportRoute.MatrixControllers, source, preparation, null, token);
    }

    /// <summary>Builds the ordinary-route request, with corner normals, for the clips the package writes.</summary>
    /// <param name="source">The exact document the writer exports.</param>
    /// <param name="preparation">The plan's candidate owner, whose keys the package writes.</param>
    /// <param name="written">The ascending indices of the clips the package writes (a dropped clip has none).</param>
    /// <param name="token">Cancels the traversal and key lowering.</param>
    /// <returns>A request sampling every written clip and reading corner normals.</returns>
    /// <exception cref="NotSupportedException">A channel cannot be lowered or a schedule exceeds its bound.</exception>
    internal static BlendSavedPoseRequest FromOrdinary(ModelDocument source, BlendGrannySrtPreparation preparation,
        IReadOnlyList<int> written, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(written);
        return FromLoweredCurves(BlendExportRoute.Ordinary, source, preparation, written, token);
    }

    /// <summary>Builds a request from the written keys of every driven curve and the unclocked source keys.</summary>
    /// <param name="route">The matrix-controller or ordinary route.</param>
    /// <param name="source">The exact document the writer exports.</param>
    /// <param name="preparation">The plan's candidate owner.</param>
    /// <param name="written">The ascending clip indices to sample, or null for every clip.</param>
    /// <param name="token">Cancels the traversal and key lowering.</param>
    /// <returns>A request sampling those clips; the ordinary route also reads corner normals.</returns>
    private static BlendSavedPoseRequest FromLoweredCurves(BlendExportRoute route, ModelDocument source,
        BlendGrannySrtPreparation preparation, IReadOnlyList<int>? written, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(preparation);
        var ordinary = route == BlendExportRoute.Ordinary;
        var selected = written ?? Enumerable.Range(0, source.Animations.Count).ToArray();
        var clips = new Clip[selected.Count];
        for (var position = 0; position < clips.Length; position++)
        {
            token.ThrowIfCancellationRequested();
            var clip = selected[position];
            var animation = source.Animations[clip];
            var schedule = ordinary
                ? BlendOrdinarySchedule.Create(animation, preparation, token)
                : MatrixControllerSchedule(animation, preparation, token);
            clips[position] = new Clip(clip, schedule.Times.ToArray());
        }

        return new BlendSavedPoseRequest(route, clips, ordinary, token);
    }

    /// <summary>
    ///     Builds one clip's matrix-controller schedule: the unclocked source key times and the written keys of every
    ///     driven curve, every span at the full step count.
    /// </summary>
    private static SceneDenseSampleSchedule MatrixControllerSchedule(SceneAnimation animation,
        BlendGrannySrtPreparation preparation, CancellationToken token)
    {
        var keys = UnclockedKeyTimes(animation);
        foreach (var curve in BlendAnimationCurves.Enumerate(animation))
        {
            token.ThrowIfCancellationRequested();
            if (curve.State != SceneAnimationChannelState.NotDriven)
            {
                keys.Add(BlendAnimationCurves.Lower(curve, token, preparation).Times);
            }
        }

        return new SceneDenseSampleSchedule(keys, BlendAnimationAdmission.Duration(animation, token));
    }

    /// <summary>Lists the source key times of one unclocked clip, one list per curve.</summary>
    /// <param name="animation">The source clip.</param>
    /// <param name="clip">Its index, for messages.</param>
    /// <returns>Key-time lists sharing the source's immutable lists.</returns>
    /// <remarks>A B-spline payload exposes only its start and stop; the equal steps reach its interior.</remarks>
    private static List<IReadOnlyList<float>> KeyTimes(SceneAnimation animation, int clip)
    {
        if (animation.Clock is not null || animation.TransformTracks.Any(static track => track.Clock is not null) ||
            animation.MatrixTracks.Any(static track => track.Clock is not null))
        {
            throw new NotSupportedException(string.Format(CultureInfo.InvariantCulture,
                "Clip {0} has a clock, so the saved-pose check cannot map its key times to clip time.", clip));
        }

        if (animation.EulerRotationTracks.Count != 0 || animation.MorphTracks.Count != 0 ||
            animation.MorphTargetTracks.Count != 0 || animation.TransformBases.Count != 0)
        {
            throw new NotSupportedException(string.Format(CultureInfo.InvariantCulture,
                "Clip {0} has channels the direct-rig route does not write, so the saved-pose check cannot " +
                "schedule it.", clip));
        }

        return UnclockedKeyTimes(animation);
    }

    /// <summary>Lists the source key times of every unclocked transform and matrix track of a clip.</summary>
    /// <param name="animation">The source clip.</param>
    /// <returns>Key-time lists; a clip with its own clock adds none, because its knots are not clip time.</returns>
    private static List<IReadOnlyList<float>> UnclockedKeyTimes(SceneAnimation animation)
    {
        var keys = new List<IReadOnlyList<float>>();
        if (animation.Clock is not null)
        {
            return keys;
        }

        foreach (var track in animation.TransformTracks)
        {
            if (track.Clock is not null)
            {
                continue;
            }

            if (track.Spline is { } spline)
            {
                keys.Add([spline.StartSeconds, spline.StopSeconds]);
            }
            else
            {
                keys.Add(track.GrannyCurve?.Times ?? track.Times);
            }
        }

        foreach (var track in animation.MatrixTracks)
        {
            if (track.Clock is not null)
            {
                continue;
            }

            if (track.Granny2Srt is { } granny2)
            {
                AddCurves(keys, granny2.Translation, granny2.Rotation, granny2.ScaleRows);
            }
            else if (track.GrannySrt is { } granny1)
            {
                AddCurves(keys, granny1.Translation, granny1.Rotation, granny1.ScaleRows);
                keys.Add([granny1.StartSeconds, granny1.StopSeconds]);
            }
            else
            {
                keys.Add(track.Times);
            }
        }

        return keys;
    }

    /// <summary>Adds the key times of every Blender channel written for one clip, in source seconds.</summary>
    private static void AddChannels(List<IReadOnlyList<float>> keys, IReadOnlyList<BlendDirectRigActions> rigs,
        int clip)
    {
        foreach (var rig in rigs)
        {
            foreach (var action in rig.Actions)
            {
                if (action.SourceClip != clip)
                {
                    continue;
                }

                foreach (var channel in action.Channels)
                {
                    keys.Add(channel.Times);
                }
            }
        }
    }

    /// <summary>Adds the knot times of a Granny transform's present curves.</summary>
    private static void AddCurves(List<IReadOnlyList<float>> keys, SceneGrannyCurve? translation,
        SceneGrannyCurve? rotation, IReadOnlyList<SceneGrannyCurve> scaleRows)
    {
        if (translation is not null)
        {
            keys.Add(translation.Times);
        }

        if (rotation is not null)
        {
            keys.Add(rotation.Times);
        }

        foreach (var row in scaleRows)
        {
            keys.Add(row.Times);
        }
    }

    /// <summary>Writes the request JSON: route, normal selection and every time as its Float32 bits.</summary>
    private static byte[] Serialize(string route, bool normals, Clip[] clips, CancellationToken token)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            writer.WriteNumber("version", Version);
            writer.WriteString("route", route);
            writer.WriteBoolean("normals", normals);
            writer.WriteNumber("framesPerSecond", BlendAnimationAdmission.FramesPerSecond);
            writer.WriteNumber("maximumReceiptBytes", BlendSavedPoseReceipt.MaximumReceiptBytes);
            writer.WriteNumber("maximumVertices", BlendSavedPoseReceipt.MaximumVertices);
            writer.WriteStartArray("clips");
            foreach (var clip in clips)
            {
                token.ThrowIfCancellationRequested();
                writer.WriteStartObject();
                writer.WriteNumber("clipIndex", clip.ClipIndex);
                writer.WriteStartArray("timeBits");
                foreach (var seconds in clip.Times)
                {
                    writer.WriteNumberValue(BitConverter.SingleToUInt32Bits(seconds));
                }

                writer.WriteEndArray();
                writer.WriteEndObject();
                if (writer.BytesCommitted + writer.BytesPending > MaximumRequestBytes)
                {
                    throw new NotSupportedException("The saved-pose request exceeds its byte allowance.");
                }
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        return buffer.WrittenSpan.ToArray();
    }

    /// <summary>One sampled clip: its document animation index and its ascending clip-local times.</summary>
    /// <param name="ClipIndex">The document's animation index.</param>
    /// <param name="Times">The sample times in seconds, exactly as scheduled.</param>
    internal sealed record Clip(int ClipIndex, float[] Times);
}
