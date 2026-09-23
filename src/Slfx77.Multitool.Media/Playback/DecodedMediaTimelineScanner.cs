using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Playback;

/// <summary>Scans independent decoded tracks to actual EOF without retaining payload history or trusting container duration.</summary>
public static class DecodedMediaTimelineScanner
{
    /// <summary>The maximum complete audio frames requested in a single scan read.</summary>
    public const int MaximumAudioFrames = 4096;

    /// <summary>Borrows one exclusively independent session for bounded track scans on its original timeline.</summary>
    /// <param name="session">Already positioned at origin. The caller owns, drains and disposes it, including after failure.</param>
    /// <param name="expected">The original immutable source description; its advertised duration is never changed or trusted.</param>
    /// <param name="cancellationToken">Cancels seeks, reads and publication; cancellation returns no partial duration.</param>
    /// <returns>Owned EOF evidence for every source occurrence, including explicit unavailable extents.</returns>
    /// <remarks>Never pass a player-owned session. Seekable tracks are isolated and scanned once. For a nonseekable
    /// source, only initial selections can be certified, with audio/video reads interleaved sequentially. The session
    /// supplies its decoded-sample byte bounds; this scanner retains at most one sample and no video or task lists.</remarks>
    /// <exception cref="InvalidDataException">Source identity, selection, generation, sample format or timing is inconsistent.</exception>
    public static async ValueTask<DecodedMediaTimeline> ReadAsync(IDecodedMediaSession session,
        DecodedMediaDescription expected, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(expected);
        cancellationToken.ThrowIfCancellationRequested();
        var limits = new DecodedMediaSessionLimits
        {
            MaximumAudioSampleBytes = int.MaxValue, MaximumVideoSampleBytes = int.MaxValue
        };
        var source = DecodedMediaDescriptionValidation.Copy(expected, limits);
        var actual = DecodedMediaDescriptionValidation.Copy(session.Description, limits);
        RequireSameSource(source, actual);
        var selected = session.Selection;
        RequireValidSelection(source, selected);
        var generation = session.Generation;
        var extents = source.Tracks.Select(track => new DecodedMediaTrackExtent(track.Id, null, false,
            track.IsSupported ? "The nonseekable track was not initially selected." : track.UnsupportedReason)).ToArray();
        if (actual.SeekKind == DecodedMediaSeekKind.None)
        {
            var indexes = Enumerable.Range(0, source.Tracks.Count).Where(index => source.Tracks[index].IsSupported &&
                IsSelected(source.Tracks[index], selected)).ToArray();
            await ScanSelectionAsync(session, source, indexes, selected, generation, extents, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            for (var index = 0; index < source.Tracks.Count; index++)
            {
                var track = source.Tracks[index];
                if (!track.IsSupported) continue;
                RequireCurrent(session, selected, generation, cancellationToken);
                var next = track.Kind == DecodedMediaKind.Video
                    ? new DecodedMediaTrackSelection(track.Id, null) : new DecodedMediaTrackSelection(null, track.Id);
                var seek = await session.SeekAsync(new(source.TimelineOrigin, next), cancellationToken).ConfigureAwait(false);
                selected = next;
                generation = seek.Generation;
                RequireCurrent(session, selected, generation, cancellationToken);
                if (seek.Selection != selected) throw new InvalidDataException("The timeline seek selected a different occurrence.");
                if (seek.Position > source.TimelineOrigin)
                {
                    extents[index] = new(track.Id, null, false,
                        "The decoder aligned after source origin, so the complete track cannot be certified.");
                    continue;
                }
                await ScanSelectionAsync(session, source, [index], selected, generation, extents, cancellationToken).ConfigureAwait(false);
            }
        }
        RequireCurrent(session, selected, generation, cancellationToken);
        var result = new DecodedMediaTimeline(source.TimelineOrigin, extents);
        cancellationToken.ThrowIfCancellationRequested();
        return result;
    }

    /// <summary>Drains at most one selected audio and video track without revisiting either after EOF.</summary>
    private static async ValueTask ScanSelectionAsync(IDecodedMediaSession session, DecodedMediaDescription source,
        int[] indexes, DecodedMediaTrackSelection selection, long generation, DecodedMediaTrackExtent[] extents,
        CancellationToken token)
    {
        var remaining = indexes.Length;
        while (remaining > 0)
        {
            foreach (var index in indexes)
            {
                if (extents[index].IsComplete) continue;
                var end = await ReadEndAsync(session, source.Tracks[index], selection, generation, token).ConfigureAwait(false);
                var previous = extents[index].EndExclusive;
                if (end is null)
                {
                    extents[index] = new(source.Tracks[index].Id, previous, true);
                    remaining--;
                }
                else extents[index] = new(source.Tracks[index].Id,
                    previous is null || end > previous ? end : previous, false);
            }
        }
    }

    /// <summary>Validates one bounded sample and disposes its ownership before returning an endpoint or EOF.</summary>
    private static async ValueTask<TimeSpan?> ReadEndAsync(IDecodedMediaSession session, DecodedMediaTrack track,
        DecodedMediaTrackSelection selection, long generation, CancellationToken token)
    {
        RequireCurrent(session, selection, generation, token);
        if (track.Kind == DecodedMediaKind.Video)
        {
            await using var sample = await session.ReadVideoAsync(token).ConfigureAwait(false);
            RequireCurrent(session, selection, generation, token);
            if (sample is null) return null;
            if (sample.Generation != generation || sample.Image.Width != track.Video!.StoredWidth ||
                sample.Image.Height != track.Video.StoredHeight)
                throw new InvalidDataException("A timeline video sample changed generation or geometry.");
            return End(sample.Timestamp, sample.Duration);
        }
        else
        {
            await using var sample = await session.ReadAudioAsync(MaximumAudioFrames, token).ConfigureAwait(false);
            RequireCurrent(session, selection, generation, token);
            if (sample is null) return null;
            if (sample.Generation != generation || sample.FrameCount > MaximumAudioFrames ||
                sample.SampleRate != track.Audio!.SampleRate || sample.Channels != track.Audio.Channels)
                throw new InvalidDataException("A timeline audio sample changed generation or its bounded PCM format.");
            return End(sample.Timestamp, sample.Duration);
        }
    }

    /// <summary>Rejects empty durations and timestamp overflow without silently clipping observed coverage.</summary>
    private static TimeSpan End(TimeSpan timestamp, TimeSpan duration)
    {
        if (duration <= TimeSpan.Zero) throw new InvalidDataException("A timeline sample requires positive duration.");
        var end = (Int128)timestamp.Ticks + duration.Ticks;
        if (end < long.MinValue || end > long.MaxValue)
            throw new InvalidDataException("A timeline sample end exceeds the representable timestamp range.");
        return TimeSpan.FromTicks((long)end);
    }

    /// <summary>Rejects external source mutation before or after every asynchronous operation.</summary>
    private static void RequireCurrent(IDecodedMediaSession session, DecodedMediaTrackSelection selection,
        long generation, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (session.Generation != generation || session.Selection != selection)
            throw new InvalidDataException("An independent timeline session changed selection or generation.");
    }

    /// <summary>Matches selected identities by occurrence and media kind, allowing an empty source to select nothing.</summary>
    private static void RequireValidSelection(DecodedMediaDescription source, DecodedMediaTrackSelection selection)
    {
        foreach (var track in source.Tracks.Where(track => IsSelected(track, selection)))
            if (!track.IsSupported) throw new InvalidDataException("An unsupported timeline track is selected.");
        if (selection.VideoTrackId is { } video && !source.Tracks.Any(track => track.Id == video && track.Kind == DecodedMediaKind.Video) ||
            selection.AudioTrackId is { } audio && !source.Tracks.Any(track => track.Id == audio && track.Kind == DecodedMediaKind.Audio))
            throw new InvalidDataException("A selected timeline occurrence is absent or has the wrong media kind.");
    }

    /// <summary>Identifies an exact selected occurrence without using its label or native display index alone.</summary>
    private static bool IsSelected(DecodedMediaTrack track, DecodedMediaTrackSelection selection) =>
        track.Id == (track.Kind == DecodedMediaKind.Video ? selection.VideoTrackId : selection.AudioTrackId);

    /// <summary>Requires source and format identity while ignoring display labels, coverage-array identity and duration guesses.</summary>
    private static void RequireSameSource(DecodedMediaDescription expected, DecodedMediaDescription actual)
    {
        if (expected.TimelineOrigin != actual.TimelineOrigin || expected.Tracks.Count != actual.Tracks.Count)
            throw new InvalidDataException("The independent timeline session belongs to a different source description.");
        var occurrences = actual.Tracks.ToDictionary(track => track.Id, StringComparer.Ordinal);
        foreach (var track in expected.Tracks)
        {
            if (!occurrences.TryGetValue(track.Id, out var other) || track.Kind != other.Kind || track.Codec != other.Codec ||
                track.IsSupported != other.IsSupported || track.NativeIndex != other.NativeIndex || track.NativeId != other.NativeId ||
                track.Revision != other.Revision || track.Platform != other.Platform || track.Language != other.Language || track.Video != other.Video ||
                track.Audio?.SampleRate != other.Audio?.SampleRate || track.Audio?.Channels != other.Audio?.Channels ||
                !SameLabels(track.Audio?.ChannelLabels, other.Audio?.ChannelLabels))
                throw new InvalidDataException("The independent timeline track does not match its original occurrence or format.");
        }
    }

    /// <summary>Compares known channel ordering by value rather than borrowed collection identity.</summary>
    private static bool SameLabels(IReadOnlyList<string>? first, IReadOnlyList<string>? second) =>
        first is null ? second is null : second is not null && first.SequenceEqual(second, StringComparer.Ordinal);
}
