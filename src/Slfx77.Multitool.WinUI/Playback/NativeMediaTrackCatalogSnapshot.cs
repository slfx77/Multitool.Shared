using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>An immutable UI catalog for one borrowed native playback item, without decoded-stream or clock ownership.</summary>
/// <param name="ItemIdentity">The catalog's unique item scope; identifiers from other retained items are invalid.</param>
/// <param name="Revision">Monotonically increasing observation revision within this catalog.</param>
/// <param name="Tracks">Current native occurrences with original labels, languages, IDs and per-kind collection indices.</param>
/// <param name="Selection">Actual native selection; both identities may be null while the item is opening.</param>
/// <param name="DecoderStatuses">Original numeric Windows MediaDecoderStatus for each observed occurrence.</param>
/// <param name="Error">
///     An original native observation or selection error, or null. On observation failure the last
///     complete catalog is retained.
/// </param>
/// <remarks>
///     Audio/Video normalized sample formats are intentionally absent: native encoding properties do not
///     describe a shared decoded-sample stream. This catalog is not an admission description for DecodedMediaSession.
/// </remarks>
public sealed record NativeMediaTrackCatalogSnapshot(
    string ItemIdentity,
    long Revision,
    IReadOnlyList<DecodedMediaTrack> Tracks,
    DecodedMediaTrackSelection Selection,
    IReadOnlyDictionary<string, int> DecoderStatuses,
    Exception? Error = null);
