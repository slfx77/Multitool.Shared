using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Playback;

/// <summary>Verifies that an independent analysis session retains every original track occurrence and normalized format.</summary>
internal static class DecodedMediaSourceEquivalence
{
    /// <summary>
    ///     Requires source and format identity while ignoring display labels, coverage-array identity and duration
    ///     guesses.
    /// </summary>
    internal static void RequireSameSource(DecodedMediaDescription expected, DecodedMediaDescription actual)
    {
        if (expected.TimelineOrigin != actual.TimelineOrigin || expected.Tracks.Count != actual.Tracks.Count)
        {
            throw new InvalidDataException(
                "The independent decoded session belongs to a different source description.");
        }

        var occurrences = actual.Tracks.ToDictionary(track => track.Id, StringComparer.Ordinal);
        foreach (var track in expected.Tracks)
        {
            if (!occurrences.TryGetValue(track.Id, out var other) || track.Kind != other.Kind ||
                track.Codec != other.Codec ||
                track.IsSupported != other.IsSupported || track.NativeIndex != other.NativeIndex ||
                track.NativeId != other.NativeId ||
                track.Revision != other.Revision || track.Platform != other.Platform ||
                track.Language != other.Language || track.Video != other.Video ||
                track.Audio?.SampleRate != other.Audio?.SampleRate || track.Audio?.Channels != other.Audio?.Channels ||
                !SameLabels(track.Audio?.ChannelLabels, other.Audio?.ChannelLabels))
            {
                throw new InvalidDataException(
                    "The independent decoded track does not match its original occurrence or format.");
            }
        }
    }

    /// <summary>Compares known channel ordering by value rather than borrowed collection identity.</summary>
    private static bool SameLabels(IReadOnlyList<string>? first, IReadOnlyList<string>? second)
    {
        return first is null
            ? second is null
            : second is not null && first.SequenceEqual(second, StringComparer.Ordinal);
    }
}
