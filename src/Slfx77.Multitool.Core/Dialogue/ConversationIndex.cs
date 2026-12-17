// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Dialogue;

/// <summary>A line that a speaker may say through a stored filter.</summary>
/// <param name="Line">The line.</param>
/// <param name="Match">The stored filter that names the speaker.</param>
public sealed record ConversationSpeakerShare(ConversationLine Line, ConversationSpeakerMatch Match)
{
    /// <summary>Gets the line.</summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    public ConversationLine Line
    {
        get;
        init => field = value ?? throw new ArgumentNullException(nameof(Line));
    } = Line ?? throw new ArgumentNullException(nameof(Line));

    /// <summary>Gets the stored filter that names the speaker.</summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    public ConversationSpeakerMatch Match
    {
        get;
        init => field = value ?? throw new ArgumentNullException(nameof(Match));
    } = Match ?? throw new ArgumentNullException(nameof(Match));
}

/// <summary>Key lookups over one document, built once; immutable.</summary>
/// <remarks>
///     Keys are compared ordinally. Lookups of an unknown key return null or an empty list. Lists keep document order:
///     anchors depth-first, topics as <see cref="ConversationDocument.Topics" />, lines as stored in their topic.
/// </remarks>
public sealed class ConversationIndex
{
    private readonly Dictionary<ConversationKey, ConversationAnchor> _anchors = [];
    private readonly Dictionary<ConversationKey, ConversationAnchor> _parents = [];
    private readonly Dictionary<ConversationKey, ConversationTopic> _topics = [];
    private readonly Dictionary<ConversationKey, ConversationLine> _lines = [];
    private readonly Dictionary<ConversationKey, ConversationSpeaker> _speakers = [];
    private readonly Dictionary<ConversationKey, List<ConversationAnchor>> _anchorsOfTopic = [];
    private readonly Dictionary<ConversationKey, List<ConversationLine>> _linesBy = [];
    private readonly Dictionary<ConversationKey, List<ConversationSpeakerShare>> _shares = [];
    private readonly List<ConversationAnchor> _anchorOrder = [];

    private ConversationIndex(ConversationDocument document)
    {
        Document = document;
        foreach (var anchor in document.Anchors)
        {
            AddAnchor(anchor, null, nameof(document));
        }

        foreach (var topic in document.Topics)
        {
            ArgumentNullException.ThrowIfNull(topic, nameof(document));
            AddUnique(_topics, topic.Key, topic, "topic", nameof(document));
        }

        foreach (var speaker in document.Speakers)
        {
            ArgumentNullException.ThrowIfNull(speaker, nameof(document));
            AddUnique(_speakers, speaker.Key, speaker, "speaker", nameof(document));
        }

        LinkAnchorsToTopics(nameof(document));
        foreach (var topic in document.Topics)
        {
            AddLines(topic, nameof(document));
        }

        Unassigned = document.Topics.Where(topic => !_anchorsOfTopic.ContainsKey(topic.Key)).ToArray();
    }

    /// <summary>Gets the indexed document.</summary>
    public ConversationDocument Document { get; }

    /// <summary>Gets the topics no anchor lists, in document order.</summary>
    public IReadOnlyList<ConversationTopic> Unassigned { get; }

    /// <summary>Builds the index of a document and checks that its keys and links agree.</summary>
    /// <param name="document">The document to index.</param>
    /// <returns>The index.</returns>
    /// <exception cref="ArgumentNullException">
    ///     The document, or an anchor, topic, line or speaker in it, is null.
    /// </exception>
    /// <exception cref="ArgumentException">
    ///     Duplicate key of one kind; an anchor names an unknown topic; a line's Topic is not its containing topic; a
    ///     line's Anchor is unknown or does not list the topic.
    /// </exception>
    public static ConversationIndex Create(ConversationDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        return new ConversationIndex(document);
    }

    /// <summary>Finds an anchor by key.</summary>
    /// <param name="key">The anchor's key.</param>
    /// <returns>The anchor, or null when unknown.</returns>
    public ConversationAnchor? Anchor(ConversationKey key)
    {
        ArgumentNullException.ThrowIfNull(key);
        return _anchors.GetValueOrDefault(key);
    }

    /// <summary>Finds a topic by key.</summary>
    /// <param name="key">The topic's key.</param>
    /// <returns>The topic, or null when unknown.</returns>
    public ConversationTopic? Topic(ConversationKey key)
    {
        ArgumentNullException.ThrowIfNull(key);
        return _topics.GetValueOrDefault(key);
    }

    /// <summary>Finds a line by key.</summary>
    /// <param name="key">The line's key.</param>
    /// <returns>The line, or null when unknown.</returns>
    public ConversationLine? Line(ConversationKey key)
    {
        ArgumentNullException.ThrowIfNull(key);
        return _lines.GetValueOrDefault(key);
    }

    /// <summary>Finds a speaker by key.</summary>
    /// <param name="key">The speaker's key.</param>
    /// <returns>The speaker, or null when unknown.</returns>
    public ConversationSpeaker? Speaker(ConversationKey key)
    {
        ArgumentNullException.ThrowIfNull(key);
        return _speakers.GetValueOrDefault(key);
    }

    /// <summary>Finds the anchor that lists an anchor among its children.</summary>
    /// <param name="anchor">An anchor of the document.</param>
    /// <returns>The parent, or null for a top anchor or an anchor that is not this document's.</returns>
    public ConversationAnchor? ParentOf(ConversationAnchor anchor)
    {
        ArgumentNullException.ThrowIfNull(anchor);
        return _anchors.TryGetValue(anchor.Key, out var known) && ReferenceEquals(known, anchor)
            ? _parents.GetValueOrDefault(anchor.Key)
            : null;
    }

    /// <summary>Lists an anchor's topics in the order of <see cref="ConversationAnchor.Topics" />.</summary>
    /// <param name="anchor">The anchor's key.</param>
    /// <returns>The topics, or an empty list when the anchor is unknown.</returns>
    public IReadOnlyList<ConversationTopic> TopicsOf(ConversationKey anchor)
    {
        ArgumentNullException.ThrowIfNull(anchor);
        return _anchors.TryGetValue(anchor, out var known) ? known.Topics.Select(key => _topics[key]).ToArray() : [];
    }

    /// <summary>Lists the anchors that list a topic, in depth-first anchor order.</summary>
    /// <param name="topic">The topic's key.</param>
    /// <returns>The anchors, or an empty list when none lists the topic.</returns>
    public IReadOnlyList<ConversationAnchor> AnchorsOf(ConversationKey topic)
    {
        ArgumentNullException.ThrowIfNull(topic);
        return _anchorsOfTopic.TryGetValue(topic, out var anchors) ? anchors.AsReadOnly() : [];
    }

    /// <summary>Lists a topic's lines in stored order, scoped to one anchor when one is given.</summary>
    /// <param name="topic">The topic's key.</param>
    /// <param name="anchor">The anchor scope: lines whose Anchor is this key or null. Null gives every line.</param>
    /// <returns>The lines, or an empty list when the topic is unknown.</returns>
    public IReadOnlyList<ConversationLine> LinesOf(ConversationKey topic, ConversationKey? anchor = null)
    {
        ArgumentNullException.ThrowIfNull(topic);
        if (!_topics.TryGetValue(topic, out var known))
        {
            return [];
        }

        return anchor is null
            ? known.Lines
            : known.Lines.Where(line => line.Anchor is null || line.Anchor == anchor).ToArray();
    }

    /// <summary>Lists the lines whose speaker has a key, in topic order and then stored order.</summary>
    /// <param name="speaker">The speaker's key.</param>
    /// <returns>The lines, or an empty list when none names the key.</returns>
    public IReadOnlyList<ConversationLine> LinesBy(ConversationKey speaker)
    {
        ArgumentNullException.ThrowIfNull(speaker);
        return _linesBy.TryGetValue(speaker, out var lines) ? lines.AsReadOnly() : [];
    }

    /// <summary>Lists the lines a speaker may say through a stored filter, one entry per filter naming it.</summary>
    /// <param name="speaker">The speaker's key.</param>
    /// <returns>The shares in topic order, then stored line order, then filter order.</returns>
    public IReadOnlyList<ConversationSpeakerShare> SharesOf(ConversationKey speaker)
    {
        ArgumentNullException.ThrowIfNull(speaker);
        return _shares.TryGetValue(speaker, out var shares) ? shares.AsReadOnly() : [];
    }

    /// <summary>Lists the speakers with a line under an anchor, in document speaker order.</summary>
    /// <param name="anchor">The anchor's key.</param>
    /// <returns>
    ///     The speakers of the lines in the anchor's topics and its child anchors' topics, each scoped to the anchor
    ///     that lists it; an empty list when the anchor is unknown.
    /// </returns>
    public IReadOnlyList<ConversationSpeaker> SpeakersOf(ConversationKey anchor)
    {
        ArgumentNullException.ThrowIfNull(anchor);
        if (!_anchors.TryGetValue(anchor, out var known))
        {
            return [];
        }

        var said = new HashSet<ConversationKey>();
        CollectSpeakers(known, said);
        return Document.Speakers.Where(speaker => said.Contains(speaker.Key)).ToArray();
    }

    /// <summary>Finds what a target names.</summary>
    /// <param name="target">The target.</param>
    /// <returns>
    ///     The anchor, topic, line or speaker with the target's key, or null. The application resolves record,
    ///     resource and media targets through its existing navigation.
    /// </returns>
    public object? Resolve(ConversationTarget target)
    {
        ArgumentNullException.ThrowIfNull(target);
        return target.Kind switch
        {
            ConversationTargetKind.Anchor => Anchor(target.Key),
            ConversationTargetKind.Topic => Topic(target.Key),
            ConversationTargetKind.Line => Line(target.Key),
            ConversationTargetKind.Speaker => Speaker(target.Key),
            _ => null,
        };
    }

    private static void AddUnique<T>(Dictionary<ConversationKey, T> map, ConversationKey key, T value, string kind,
        string paramName)
    {
        if (!map.TryAdd(key, value))
        {
            throw new ArgumentException($"The document holds the {kind} key '{key.Value}' twice.", paramName);
        }
    }

    private static void Append<T>(Dictionary<ConversationKey, List<T>> map, ConversationKey key, T value)
    {
        if (!map.TryGetValue(key, out var list))
        {
            list = [];
            map.Add(key, list);
        }

        list.Add(value);
    }

    private void AddAnchor(ConversationAnchor anchor, ConversationAnchor? parent, string paramName)
    {
        ArgumentNullException.ThrowIfNull(anchor, paramName);
        AddUnique(_anchors, anchor.Key, anchor, "anchor", paramName);
        _anchorOrder.Add(anchor);
        if (parent is not null)
        {
            _parents.Add(anchor.Key, parent);
        }

        foreach (var child in anchor.Children)
        {
            AddAnchor(child, anchor, paramName);
        }
    }

    private void LinkAnchorsToTopics(string paramName)
    {
        foreach (var anchor in _anchorOrder)
        {
            foreach (var topic in anchor.Topics)
            {
                ArgumentNullException.ThrowIfNull(topic, paramName);
                if (!_topics.ContainsKey(topic))
                {
                    throw new ArgumentException(
                        $"The anchor '{anchor.Key.Value}' names the unknown topic '{topic.Value}'.", paramName);
                }

                if (!_anchorsOfTopic.TryGetValue(topic, out var anchors) || !ReferenceEquals(anchors[^1], anchor))
                {
                    Append(_anchorsOfTopic, topic, anchor);
                }
            }
        }
    }

    private void AddLines(ConversationTopic topic, string paramName)
    {
        foreach (var line in topic.Lines)
        {
            ArgumentNullException.ThrowIfNull(line, paramName);
            AddUnique(_lines, line.Key, line, "line", paramName);
            if (line.Topic != topic.Key)
            {
                throw new ArgumentException(
                    $"The line '{line.Key.Value}' sits in the topic '{topic.Key.Value}' and names another.", paramName);
            }

            if (line.Anchor is { } anchorKey
                && !(_anchors.TryGetValue(anchorKey, out var anchor) && anchor.Topics.Contains(topic.Key)))
            {
                throw new ArgumentException(
                    $"The line '{line.Key.Value}' names an anchor that does not list its topic.", paramName);
            }

            if (line.Speaker is { } speakerRef)
            {
                AddSpeakerRef(line, speakerRef);
            }
        }
    }

    private void AddSpeakerRef(ConversationLine line, ConversationSpeakerRef speakerRef)
    {
        if (speakerRef.Key is { } speakerKey)
        {
            Append(_linesBy, speakerKey, line);
        }

        foreach (var match in speakerRef.Matches)
        {
            foreach (var speaker in match.Speakers.Distinct())
            {
                Append(_shares, speaker, new ConversationSpeakerShare(line, match));
            }
        }
    }

    private void CollectSpeakers(ConversationAnchor anchor, HashSet<ConversationKey> said)
    {
        foreach (var topic in anchor.Topics)
        {
            foreach (var line in LinesOf(topic, anchor.Key))
            {
                if (line.Speaker?.Key is { } speaker)
                {
                    said.Add(speaker);
                }
            }
        }

        foreach (var child in anchor.Children)
        {
            CollectSpeakers(child, said);
        }
    }
}
