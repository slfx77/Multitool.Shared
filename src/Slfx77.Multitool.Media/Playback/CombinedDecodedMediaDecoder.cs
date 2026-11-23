using System.Runtime.ExceptionServices;
using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Playback;

/// <summary>Combines independently decoded video and audio on their established common source timeline.</summary>
/// <remarks>
///     The enclosing decoded session serializes calls, owns copied samples and supplies the only playback clock.
///     Each child must describe only its designated media kind and start aligned to its own timeline origin.
///     Origins may differ, but their timestamps must already use the same source clock; this adapter never infers
///     synchronization between unrelated inputs. A failed repositioning requires a successful complete seek before
///     reads resume. Successful construction transfers both child owners and the supplied prerequisites.
/// </remarks>
public sealed class CombinedDecodedMediaDecoder : IDecodedMediaDecoder, IAudioAnalysisIdentityProvider,
    IVideoAnalysisIdentityProvider
{
    private readonly IDecodedMediaDecoder _audio;
    private readonly DecodedMediaDescription _audioDescription;
    private readonly IAsyncDisposable[] _retainedOwners;
    private readonly IDecodedMediaDecoder _video;
    private readonly DecodedMediaDescription _videoDescription;
    private bool _audioRetired;
    private bool _closing;
    private bool _positionReady = true;
    private int _retainedOwnerIndex;
    private Task? _retirement;
    private bool _videoRetired;

    /// <summary>Validates same-clock video and audio metadata before taking ownership of either child.</summary>
    /// <param name="videoDecoder">An exclusively owned decoder describing only actual video occurrences.</param>
    /// <param name="audioDecoder">An exclusively owned decoder describing only actual audio occurrences.</param>
    /// <param name="retainedOwners">Prerequisites retired in order after both child decoders retire successfully.</param>
    /// <exception cref="ArgumentException">Metadata, selected occurrences or owner identities are invalid.</exception>
    /// <exception cref="OverflowException">A declared endpoint or combined duration exceeds the source clock range.</exception>
    public CombinedDecodedMediaDecoder(IDecodedMediaDecoder videoDecoder, IDecodedMediaDecoder audioDecoder,
        params IAsyncDisposable[] retainedOwners)
    {
        ArgumentNullException.ThrowIfNull(videoDecoder);
        ArgumentNullException.ThrowIfNull(audioDecoder);
        ArgumentNullException.ThrowIfNull(retainedOwners);
        var owners = new HashSet<IAsyncDisposable>(ReferenceEqualityComparer.Instance);
        if (!owners.Add(videoDecoder) || !owners.Add(audioDecoder))
        {
            throw new ArgumentException("Video and audio require separate exclusively owned decoders.");
        }

        foreach (var owner in retainedOwners)
        {
            ArgumentNullException.ThrowIfNull(owner);
            if (!owners.Add(owner))
            {
                throw new ArgumentException("Decoder and prerequisite owners must not be repeated.",
                    nameof(retainedOwners));
            }
        }

        var limits = new DecodedMediaSessionLimits();
        var video = ValidateChild(videoDecoder, DecodedMediaKind.Video, limits);
        var audio = ValidateChild(audioDecoder, DecodedMediaKind.Audio, limits);
        var origin = video.TimelineOrigin <= audio.TimelineOrigin ? video.TimelineOrigin : audio.TimelineOrigin;
        var videoEnd = End(video);
        var audioEnd = End(audio);
        var duration = videoEnd is { } lastVideo && audioEnd is { } lastAudio
            ? TimeSpan.FromTicks(checked(Math.Max(lastVideo.Ticks, lastAudio.Ticks) - origin.Ticks))
            : (TimeSpan?)null;
        var seekKind = CombinedSeekKind(video.SeekKind, audio.SeekKind);
        Description = DecodedMediaDescriptionValidation.Copy(new DecodedMediaDescription(
            video.Tracks.Concat(audio.Tracks).ToArray(), origin, duration, seekKind), limits);
        Selection = new DecodedMediaTrackSelection(videoDecoder.Selection.VideoTrackId,
            audioDecoder.Selection.AudioTrackId);
        DecodedMediaDescriptionValidation.Selection(Description, Selection);
        _retainedOwners = [.. retainedOwners];
        _videoDescription = video;
        _audioDescription = audio;
        _video = videoDecoder;
        _audio = audioDecoder;
    }

    /// <summary>The unchanged source occurrences, common origin and conservative complete presentation extent.</summary>
    public DecodedMediaDescription Description { get; }

    /// <summary>The last successfully aligned pair, including either kind disabled by an explicit seek.</summary>
    public DecodedMediaTrackSelection Selection { get; private set; }

    /// <summary>Forwards the selected audio renderer's identity without consuming either child.</summary>
    /// <param name="cancellationToken">Cancels optional renderer identity inspection.</param>
    /// <returns>The audio child's complete identity, or null when unavailable or audio is disabled.</returns>
    public ValueTask<AudioWaveformCacheKey?> GetAnalysisIdentityAsync(CancellationToken cancellationToken = default)
    {
        VerifyReady(cancellationToken);
        return Selection.AudioTrackId is not null && _audio is IAudioAnalysisIdentityProvider provider
            ? provider.GetAnalysisIdentityAsync(cancellationToken)
            : ValueTask.FromResult<AudioWaveformCacheKey?>(null);
    }

    /// <summary>Returns the child's borrowed pixels unchanged, or EOF while video is disabled.</summary>
    /// <param name="cancellationToken">Cancels child decoding and requires its work to drain before return.</param>
    /// <returns>A borrowed source-timeline frame, or null at EOF or when video is disabled.</returns>
    public ValueTask<VideoFrame?> ReadVideoAsync(CancellationToken cancellationToken = default)
    {
        VerifyReady(cancellationToken);
        return Selection.VideoTrackId is null
            ? ValueTask.FromResult<VideoFrame?>(null)
            : _video.ReadVideoAsync(cancellationToken);
    }

    /// <summary>Reads bounded PCM without changing its source frame index, channel order or timestamp.</summary>
    /// <param name="samples">Caller-owned complete interleaved frames for the selected audio occurrence.</param>
    /// <param name="cancellationToken">Cancels child decoding and requires its work to drain before return.</param>
    /// <returns>The child's actual range, or an empty range while audio is disabled.</returns>
    public ValueTask<DecodedAudioReadResult> ReadAudioAsync(Memory<float> samples,
        CancellationToken cancellationToken = default)
    {
        VerifyReady(cancellationToken);
        return Selection.AudioTrackId is null
            ? ValueTask.FromResult(new DecodedAudioReadResult(0, 0, Description.TimelineOrigin))
            : _audio.ReadAudioAsync(samples, cancellationToken);
    }

    /// <summary>Aligns selected children without rounding a shared target repeatedly or skipping source gaps.</summary>
    /// <param name="request">The common source timestamp and supported occurrences to select together.</param>
    /// <param name="cancellationToken">Cancels both sequential child seeks without publishing a partial selection.</param>
    /// <returns>The actual shared position after complete alignment.</returns>
    /// <exception cref="InvalidDataException">A child returns an unexpected selection or cannot align to the anchor.</exception>
    public async ValueTask<DecodedMediaPosition> SeekAsync(DecodedMediaSeekRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ObjectDisposedException.ThrowIf(_closing, this);
        DecodedMediaDescriptionValidation.Selection(Description, request.Selection);
        ArgumentOutOfRangeException.ThrowIfLessThan(request.Position, Description.TimelineOrigin);
        if (Description.SeekKind == DecodedMediaSeekKind.None)
        {
            throw new NotSupportedException("The combined selected streams cannot be repositioned.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        // An earlier child can mutate before a later child fails; no read may expose that partial state.
        _positionReady = false;
        var actual = request.Position;
        if (request.Selection.AudioTrackId is { } audioId && IsWithinAudioExtent(request.Position))
        {
            actual = await SeekChildAsync(_audio, _audioDescription, request.Position,
                new DecodedMediaTrackSelection(null, audioId), cancellationToken).ConfigureAwait(false);
            if (request.Selection.VideoTrackId is { } videoId)
            {
                await AlignChildAsync(_video, _videoDescription, actual,
                    new DecodedMediaTrackSelection(videoId, null), cancellationToken).ConfigureAwait(false);
            }
        }
        else if (request.Selection.VideoTrackId is { } videoId)
        {
            actual = await SeekChildAsync(_video, _videoDescription, request.Position,
                new DecodedMediaTrackSelection(videoId, null), cancellationToken).ConfigureAwait(false);
            if (request.Selection.AudioTrackId is { } selectedAudio)
            {
                await AlignChildAsync(_audio, _audioDescription, actual,
                    new DecodedMediaTrackSelection(null, selectedAudio), cancellationToken).ConfigureAwait(false);
            }
        }
        else if (request.Selection.AudioTrackId is { } selectedAudio)
        {
            actual = await SeekChildAsync(_audio, _audioDescription, request.Position,
                new DecodedMediaTrackSelection(null, selectedAudio), cancellationToken).ConfigureAwait(false);
        }

        cancellationToken.ThrowIfCancellationRequested();
        Selection = request.Selection;
        _positionReady = true;
        return new DecodedMediaPosition(actual, Selection);
    }

    /// <summary>Rejects new calls and retires both siblings before their common input prerequisites.</summary>
    /// <returns>Current retirement, with an explicit retry after failure retaining only unfinished owners.</returns>
    public ValueTask DisposeAsync()
    {
        _closing = true;
        if (_retirement is null || _retirement.IsFaulted || _retirement.IsCanceled)
        {
            _retirement = RetireAsync();
        }

        return new ValueTask(_retirement);
    }

    /// <summary>Forwards the selected pixel decoder's identity without consuming either child.</summary>
    /// <param name="cancellationToken">Cancels optional pixel-decoder identity inspection.</param>
    /// <returns>The video child's complete identity, or null when unavailable or video is disabled.</returns>
    public ValueTask<ThumbnailCacheKey?> GetVideoAnalysisIdentityAsync(CancellationToken cancellationToken = default)
    {
        VerifyReady(cancellationToken);
        return Selection.VideoTrackId is not null && _video is IVideoAnalysisIdentityProvider provider
            ? provider.GetVideoAnalysisIdentityAsync(cancellationToken)
            : ValueTask.FromResult<ThumbnailCacheKey?>(null);
    }

    /// <summary>Validates the complete child shape instead of silently dropping occurrences of the other kind.</summary>
    /// <param name="decoder">The still caller-owned child whose description and initial selection are inspected.</param>
    /// <param name="kind">The sole media kind this child must expose.</param>
    /// <param name="limits">The existing normalized-session metadata limits.</param>
    /// <returns>An immutable validated description retaining unsupported occurrences of the designated kind.</returns>
    private static DecodedMediaDescription ValidateChild(IDecodedMediaDecoder decoder, DecodedMediaKind kind,
        DecodedMediaSessionLimits limits)
    {
        var description = DecodedMediaDescriptionValidation.Copy(decoder.Description, limits);
        if (description.Tracks.Any(track => track.Kind != kind))
        {
            throw new ArgumentException("Each combined child must describe only its designated media kind.");
        }

        DecodedMediaDescriptionValidation.Selection(description, decoder.Selection);
        return description;
    }

    /// <summary>Computes a known exclusive endpoint without treating an unknown duration as an empty track.</summary>
    /// <param name="description">A validated child timeline.</param>
    /// <returns>The checked exclusive source timestamp, or null when the endpoint is unknown.</returns>
    private static TimeSpan? End(DecodedMediaDescription description)
    {
        return description.Duration is { } duration
            ? TimeSpan.FromTicks(checked(description.TimelineOrigin.Ticks + duration.Ticks))
            : null;
    }

    /// <summary>Advertises only coordinated repositioning both independently owned children can provide.</summary>
    /// <param name="video">The validated video child's implemented seek method.</param>
    /// <param name="audio">The validated audio child's implemented seek method.</param>
    /// <returns>No seeking for an immovable child, replay for either replay child, otherwise indexed seeking.</returns>
    private static DecodedMediaSeekKind CombinedSeekKind(DecodedMediaSeekKind video, DecodedMediaSeekKind audio)
    {
        if (video == DecodedMediaSeekKind.None || audio == DecodedMediaSeekKind.None)
        {
            return DecodedMediaSeekKind.None;
        }

        if (video == DecodedMediaSeekKind.Replay || audio == DecodedMediaSeekKind.Replay)
        {
            return DecodedMediaSeekKind.Replay;
        }

        return DecodedMediaSeekKind.Indexed;
    }

    /// <summary>Uses audio's actual frame boundary only while the requested position lies inside its active extent.</summary>
    /// <param name="position">The requested common source timestamp.</param>
    /// <returns>Whether audio can supply an anchor without shortening a leading or trailing source gap.</returns>
    private bool IsWithinAudioExtent(TimeSpan position)
    {
        return position >= _audioDescription.TimelineOrigin &&
               (End(_audioDescription) is not { } end || position < end);
    }

    /// <summary>Clamps a child cursor to its known endpoints while preserving the common clock outside that extent.</summary>
    /// <param name="position">The source timestamp requested for the shared presentation.</param>
    /// <param name="description">The child's original origin and optional complete duration.</param>
    /// <returns>A timestamp the child can represent, without fabricating an unknown endpoint.</returns>
    private static TimeSpan Clamp(TimeSpan position, DecodedMediaDescription description)
    {
        if (position < description.TimelineOrigin)
        {
            return description.TimelineOrigin;
        }

        return End(description) is { } end && position > end ? end : position;
    }

    /// <summary>Obtains an actual anchor, preserving a deliberate leading or trailing gap when the child was clamped.</summary>
    /// <param name="child">The exclusively owned child being repositioned.</param>
    /// <param name="description">The original validated child timing.</param>
    /// <param name="position">The common timestamp to reach or preserve outside the child's extent.</param>
    /// <param name="selection">The supported occurrence belonging to this child.</param>
    /// <param name="cancellationToken">Cancels repositioning before an actual result can be accepted.</param>
    /// <returns>The actual source anchor, retaining the requested position across a legitimate source gap.</returns>
    private static async ValueTask<TimeSpan> SeekChildAsync(IDecodedMediaDecoder child,
        DecodedMediaDescription description, TimeSpan position, DecodedMediaTrackSelection selection,
        CancellationToken cancellationToken)
    {
        var target = Clamp(position, description);
        var actual = await child.SeekAsync(new DecodedMediaSeekRequest(target, selection), cancellationToken)
            .ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        if (actual is null || actual.Selection != selection || actual.Position < description.TimelineOrigin ||
            (End(description) is { } end && actual.Position > end) ||
            (target != position && actual.Position != target))
        {
            throw new InvalidDataException("A combined child returned an invalid seek position or selection.");
        }

        return target != position ? position : actual.Position;
    }

    /// <summary>Requires the other child to align exactly to the established anchor or its legitimate extent boundary.</summary>
    /// <param name="child">The other exclusively owned child being aligned.</param>
    /// <param name="description">The original validated child timing.</param>
    /// <param name="position">The actual shared anchor already established by the first child.</param>
    /// <param name="selection">The supported occurrence belonging to this child.</param>
    /// <param name="cancellationToken">Cancels alignment without accepting partial success.</param>
    /// <returns>Completion after exact alignment or a validated leading or trailing extent boundary.</returns>
    private static async ValueTask AlignChildAsync(IDecodedMediaDecoder child, DecodedMediaDescription description,
        TimeSpan position, DecodedMediaTrackSelection selection, CancellationToken cancellationToken)
    {
        var actual = await SeekChildAsync(child, description, position, selection, cancellationToken)
            .ConfigureAwait(false);
        if (actual != position)
        {
            throw new InvalidDataException("The combined child could not align to the shared presentation position.");
        }
    }

    /// <summary>Rejects retirement, cancellation and incomplete coordinated repositioning before child access.</summary>
    /// <param name="cancellationToken">The caller's current operation cancellation.</param>
    private void VerifyReady(CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_closing, this);
        cancellationToken.ThrowIfCancellationRequested();
        if (!_positionReady)
        {
            throw new InvalidOperationException("A successful complete seek is required before reading again.");
        }
    }

    /// <summary>Attempts both independent decoder retirements and retains prerequisites behind any unresolved sibling.</summary>
    /// <returns>Completion after all children and ordered prerequisites retire, or their actual retained failure.</returns>
    private async Task RetireAsync()
    {
        List<Exception>? failures = null;
        if (!_videoRetired)
        {
            try
            {
                await _video.DisposeAsync().ConfigureAwait(false);
                _videoRetired = true;
            }
            catch (Exception failure)
            {
                (failures ??= []).Add(failure);
            }
        }

        if (!_audioRetired)
        {
            try
            {
                await _audio.DisposeAsync().ConfigureAwait(false);
                _audioRetired = true;
            }
            catch (Exception failure)
            {
                (failures ??= []).Add(failure);
            }
        }

        if (failures is { Count: 1 })
        {
            ExceptionDispatchInfo.Capture(failures[0]).Throw();
        }

        if (failures is not null)
        {
            throw new AggregateException(failures);
        }

        while (_retainedOwnerIndex < _retainedOwners.Length)
        {
            await _retainedOwners[_retainedOwnerIndex].DisposeAsync().ConfigureAwait(false);
            _retainedOwnerIndex++;
        }
    }
}
