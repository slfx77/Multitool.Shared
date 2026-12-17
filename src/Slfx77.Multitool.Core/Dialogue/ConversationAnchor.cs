// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Records;

namespace Slfx77.Multitool.Core.Dialogue;

/// <summary>What runs the lines; Kind is the app's display word.</summary>
/// <remarks>
///     <see cref="Topics" /> is the only link between anchors and topics; the index derives the other direction. An
///     anchor with <see cref="Media" /> and no topics is kept as a selectable place.
/// </remarks>
/// <param name="Key">The anchor's key.</param>
/// <param name="Name">The anchor's shown name.</param>
/// <param name="Kind">The app's display word for the anchor's kind.</param>
/// <exception cref="ArgumentNullException">The key is null.</exception>
/// <exception cref="ArgumentException">The name or the kind is null, empty or white space.</exception>
public sealed record ConversationAnchor(ConversationKey Key, string Name, string Kind)
{
    /// <summary>Gets the anchor's key.</summary>
    public ConversationKey Key { get; } = Key ?? throw new ArgumentNullException(nameof(Key));

    /// <summary>Gets the anchor's shown name.</summary>
    public string Name { get; } = string.IsNullOrWhiteSpace(Name)
        ? throw new ArgumentException("The name is required.", nameof(Name))
        : Name;

    /// <summary>Gets the app's display word for the anchor's kind.</summary>
    public string Kind { get; } = string.IsNullOrWhiteSpace(Kind)
        ? throw new ArgumentException("The kind is required.", nameof(Kind))
        : Kind;

    /// <summary>Gets the anchor's editor id, or null.</summary>
    public string? EditorId { get; init; }

    /// <summary>Gets the anchor's stored record, or null.</summary>
    public ConversationTarget? Record { get; init; }

    /// <summary>Gets the anchors nested under this one, in source order.</summary>
    public IReadOnlyList<ConversationAnchor> Children { get; init; } = [];

    /// <summary>Gets the keys of the topics this anchor runs, in order.</summary>
    public IReadOnlyList<ConversationKey> Topics { get; init; } = [];

    /// <summary>Gets media that belong to the anchor and not to a line, such as a clip or narration.</summary>
    public IReadOnlyList<ConversationMedia> Media { get; init; } = [];

    /// <summary>Gets the app-built sections of the anchor's stored fields.</summary>
    public IReadOnlyList<RecordSection> Sections { get; init; } = [];

    /// <summary>Gets what was not read for the anchor.</summary>
    public IReadOnlyList<ConversationGap> Gaps { get; init; } = [];

    /// <summary>Gets where the anchor came from in the source, or null.</summary>
    public ConversationOrigin? Origin { get; init; }
}
