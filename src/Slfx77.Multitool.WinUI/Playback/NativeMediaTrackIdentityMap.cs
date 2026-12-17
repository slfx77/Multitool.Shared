using System.Globalization;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>
///     Identifies native object occurrences independently of labels, source IDs, collection position or other media
///     kinds.
/// </summary>
/// <typeparam name="TTrack">The native audio or video track object type.</typeparam>
internal sealed class NativeMediaTrackIdentityMap<TTrack> where TTrack : class
{
    private readonly string _prefix;
    private Dictionary<(TTrack Track, int Occurrence), string> _identities = [];
    private long _nextIdentity;

    /// <summary>Creates a kind-specific identity scope inside one retained playback item.</summary>
    /// <param name="prefix">The item's unique identity followed by its media-kind discriminator.</param>
    internal NativeMediaTrackIdentityMap(string prefix)
    {
        _prefix = prefix;
    }

    /// <summary>
    ///     Preserves live object identities through reordering and retires removed occurrences without retaining their
    ///     owners.
    /// </summary>
    /// <param name="tracks">The bounded current native collection in its actual index order.</param>
    /// <returns>One distinct stable occurrence identity for each current collection slot.</returns>
    internal string[] Reconcile(IReadOnlyList<TTrack> tracks)
    {
        var next = new Dictionary<(TTrack Track, int Occurrence), string>(tracks.Count);
        var occurrences = new Dictionary<TTrack, int>();
        var result = new string[tracks.Count];
        for (var index = 0; index < tracks.Count; index++)
        {
            var track = tracks[index];
            occurrences.TryGetValue(track, out var occurrence);
            occurrences[track] = occurrence + 1;
            var key = (track, occurrence);
            if (!_identities.TryGetValue(key, out var id))
            {
                id = _prefix + checked(_nextIdentity++).ToString(CultureInfo.InvariantCulture);
            }

            next.Add(key, id);
            result[index] = id;
        }

        _identities = next;
        return result;
    }

    /// <summary>Releases native object keys when the catalog is retired.</summary>
    internal void Clear()
    {
        _identities.Clear();
    }
}
