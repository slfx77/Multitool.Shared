// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Slfx77.Multitool.Core.Dialogue;
using Slfx77.Multitool.Core.Localization;

namespace Slfx77.Multitool.Core.Tests.Dialogue;

/// <summary>
///     Builders for conversation documents with neutral names, shared by the conversation test classes. The sample
///     document has two top-level anchors, a nested pair with a shared topic, a media-only anchor, an unassigned topic,
///     three speakers, a stored speaker filter and a speaker group.
/// </summary>
internal static class ConversationFixtures
{
    /// <summary>The outer anchor that holds the nested pair.</summary>
    internal const string AnchorA = "anchor-a";

    /// <summary>The first nested anchor under <see cref="AnchorA" />.</summary>
    internal const string AnchorA1 = "anchor-a1";

    /// <summary>The second nested anchor under <see cref="AnchorA" />.</summary>
    internal const string AnchorA2 = "anchor-a2";

    /// <summary>The media-only top-level anchor.</summary>
    internal const string AnchorB = "anchor-b";

    /// <summary>A topic of <see cref="AnchorA1" /> with kind "Kind A".</summary>
    internal const string Topic1 = "topic-1";

    /// <summary>A topic of <see cref="AnchorA1" /> with the plain kind "Kind A" (not drawn by the name).</summary>
    internal const string Topic2 = "topic-2";

    /// <summary>The topic both nested anchors list; its lines are scoped by anchor.</summary>
    internal const string Topic3 = "topic-3";

    /// <summary>A topic of <see cref="AnchorA2" /> with kind "Kind B" and its own detail.</summary>
    internal const string Topic4 = "topic-4";

    /// <summary>A topic of <see cref="AnchorA2" /> with no kind.</summary>
    internal const string Topic5 = "topic-5";

    /// <summary>The topic no anchor lists.</summary>
    internal const string Topic6 = "topic-6";

    /// <summary>The speaker with lines in <see cref="Topic1" /> and <see cref="Topic3" /> only.</summary>
    internal const string Speaker1 = "speaker-1";

    /// <summary>The speaker of every other sample line.</summary>
    internal const string Speaker2 = "speaker-2";

    /// <summary>The speaker with no lines of its own, named by a stored filter.</summary>
    internal const string Speaker3 = "speaker-3";

    /// <summary>The reason word of the sample's stored speaker filter.</summary>
    internal const string MatchReason = "Reason A";

    /// <summary>The label of the sample speaker group under <see cref="Speaker1" />.</summary>
    internal const string GroupLabel = "Group A";

    /// <summary>An en-US catalog over the embedded shared strings.</summary>
    /// <returns>A catalog that formats with the en-US culture.</returns>
    internal static IStringCatalog Strings() => SharedStrings.Create(CultureInfo.GetCultureInfo("en-US"));

    /// <summary>A key with the given value.</summary>
    /// <param name="value">The key text.</param>
    /// <returns>The key.</returns>
    internal static ConversationKey Key(string value) => new(value);

    /// <summary>A navigation target.</summary>
    /// <param name="kind">What the target names.</param>
    /// <param name="key">The target's key text.</param>
    /// <param name="text">The shown words, or null.</param>
    /// <returns>The target.</returns>
    internal static ConversationTarget Target(ConversationTargetKind kind, string key, string? text = null) =>
        new(kind, Key(key), text);

    /// <summary>A file source labelled "Source A".</summary>
    /// <returns>The source.</returns>
    internal static ConversationSource Source() => new(ConversationSourceKind.File, "Source A");

    /// <summary>A document of the given parts with key "document-1" and title "Document A".</summary>
    /// <param name="anchors">The top-level anchors.</param>
    /// <param name="topics">Every topic once, in source order.</param>
    /// <param name="speakers">The speakers in document order.</param>
    /// <returns>The document.</returns>
    internal static ConversationDocument Document(IReadOnlyList<ConversationAnchor> anchors,
        IReadOnlyList<ConversationTopic> topics, IReadOnlyList<ConversationSpeaker> speakers)
    {
        return new ConversationDocument(Key("document-1"), "Document A", Source())
        {
            Anchors = anchors,
            Topics = topics,
            Speakers = speakers
        };
    }

    /// <summary>A document of topics only: no anchors and no speakers.</summary>
    /// <param name="topics">Every topic once, in source order.</param>
    /// <returns>The document.</returns>
    internal static ConversationDocument Document(params ConversationTopic[] topics) => Document([], topics, []);

    /// <summary>An index over a document of topics only.</summary>
    /// <param name="topics">Every topic once, in source order.</param>
    /// <returns>The index.</returns>
    internal static ConversationIndex Index(params ConversationTopic[] topics) =>
        ConversationIndex.Create(Document(topics));

    /// <summary>An anchor listing topics by key.</summary>
    /// <param name="key">The anchor key text.</param>
    /// <param name="name">The shown name.</param>
    /// <param name="topics">The listed topic keys, in order.</param>
    /// <returns>The anchor, of kind "Outer".</returns>
    internal static ConversationAnchor Anchor(string key, string name, params string[] topics) =>
        Anchor(key, name, "Outer", [], topics);

    /// <summary>An anchor with children and listed topics.</summary>
    /// <param name="key">The anchor key text.</param>
    /// <param name="name">The shown name.</param>
    /// <param name="kind">The app's word for the anchor.</param>
    /// <param name="children">The nested anchors.</param>
    /// <param name="topics">The listed topic keys, in order.</param>
    /// <returns>The anchor.</returns>
    internal static ConversationAnchor Anchor(string key, string name, string kind,
        IReadOnlyList<ConversationAnchor> children, params string[] topics)
    {
        return new ConversationAnchor(Key(key), name, kind)
        {
            Children = children,
            Topics = [.. topics.Select(Key)]
        };
    }

    /// <summary>A topic holding the given lines.</summary>
    /// <param name="key">The topic key text.</param>
    /// <param name="name">The shown name.</param>
    /// <param name="lines">The lines in stored order; each must name this topic.</param>
    /// <returns>The topic.</returns>
    internal static ConversationTopic Topic(string key, string name, params ConversationLine[] lines) =>
        new(Key(key), name) { Lines = lines };

    /// <summary>A speaker of kind "Person".</summary>
    /// <param name="key">The speaker key text.</param>
    /// <param name="name">The shown name.</param>
    /// <returns>The speaker.</returns>
    internal static ConversationSpeaker Speaker(string key, string name) => new(Key(key), name, "Person");

    /// <summary>A speaker reference by key and shown text.</summary>
    /// <param name="key">The speaker key text.</param>
    /// <param name="text">The shown name, or null to leave it to the index.</param>
    /// <returns>The reference.</returns>
    internal static ConversationSpeakerRef SpeakerRef(string key, string? text = null) => new(text, Key: Key(key));

    /// <summary>A line with one text part, optionally spoken and scoped to an anchor.</summary>
    /// <param name="key">The line key text.</param>
    /// <param name="topic">The containing topic's key text.</param>
    /// <param name="text">The part's text.</param>
    /// <param name="speaker">The speaker key text, or null for no speaker.</param>
    /// <param name="anchor">The owning anchor key text, or null for every anchor of the topic.</param>
    /// <returns>The line.</returns>
    internal static ConversationLine Line(string key, string topic, string text = "Line text",
        string? speaker = null, string? anchor = null)
    {
        return new ConversationLine(Key(key), Key(topic))
        {
            Anchor = anchor is null ? null : Key(anchor),
            Speaker = speaker is null ? null : SpeakerRef(speaker),
            Parts = [new ConversationPart(0, text)]
        };
    }

    /// <summary>A line with one text part per voice status, each part carrying a voice of that status.</summary>
    /// <param name="key">The line key text.</param>
    /// <param name="topic">The containing topic's key text.</param>
    /// <param name="statuses">One voice status per part, in part order.</param>
    /// <returns>The line.</returns>
    internal static ConversationLine VoicedLine(string key, string topic, params ConversationMediaStatus[] statuses)
    {
        return new ConversationLine(Key(key), Key(topic))
        {
            Parts = [.. statuses.Select((status, number) => Part(number, "Part " + number, Voice(status)))]
        };
    }

    /// <summary>A media-only line: exactly one part with Text null that keeps its voice.</summary>
    /// <param name="key">The line key text.</param>
    /// <param name="topic">The containing topic's key text.</param>
    /// <param name="status">The voice status.</param>
    /// <returns>The line.</returns>
    internal static ConversationLine MediaOnlyLine(string key, string topic,
        ConversationMediaStatus status = ConversationMediaStatus.Resolved)
    {
        return new ConversationLine(Key(key), Key(topic)) { Parts = [Part(0, null, Voice(status))] };
    }

    /// <summary>A part with the given media.</summary>
    /// <param name="number">The part number, zero or more.</param>
    /// <param name="text">The said text, or null for a textless part.</param>
    /// <param name="media">The part's media.</param>
    /// <returns>The part.</returns>
    internal static ConversationPart Part(int number, string? text, params ConversationMedia[] media) =>
        new(number, text) { Media = media };

    /// <summary>A voice item; a Resolved one gets a whole-file location.</summary>
    /// <param name="status">How the search for the file ended.</param>
    /// <param name="detail">The reader's stored evidence, or null.</param>
    /// <returns>The voice item.</returns>
    internal static ConversationMedia Voice(ConversationMediaStatus status, string? detail = null)
    {
        var location = status == ConversationMediaStatus.Resolved
            ? new ConversationMediaLocation("voice/line.wav")
            : null;
        return new ConversationMedia(ConversationMediaKind.Voice, status, location) { Detail = detail };
    }

    /// <summary>A Test condition of one plain phrase.</summary>
    /// <param name="text">The condition's words.</param>
    /// <returns>The condition.</returns>
    internal static ConversationCondition Condition(string text) =>
        new(ConversationConditionKind.Test, [new ConversationPhrase(text)]);

    /// <summary>A link to a topic.</summary>
    /// <param name="kind">The link kind.</param>
    /// <param name="topic">The target topic key text.</param>
    /// <param name="text">The shown label, or null.</param>
    /// <returns>The link.</returns>
    internal static ConversationLink Link(ConversationLinkKind kind, string topic, string? text = null) =>
        new(kind, Target(ConversationTargetKind.Topic, topic)) { Text = text };

    /// <summary>The sample document described on the class.</summary>
    /// <returns>A new document; every call builds new instances.</returns>
    internal static ConversationDocument Sample()
    {
        var shared = new ConversationSpeakerMatch(MatchReason, "Filter A") { Speakers = [Key(Speaker3)] };
        var filtered = Line("line-2a", Topic2, "Filtered words", Speaker2) with
        {
            Speaker = SpeakerRef(Speaker2) with { Matches = [shared] }
        };
        ConversationTopic[] topics =
        [
            Topic(Topic1, "Topic 1", Line("line-1a", Topic1, "First words", Speaker1),
                Line("line-1b", Topic1, "Second words", Speaker2)) with { Kind = "Kind A", EditorId = "TopicOne" },
            Topic(Topic2, "Topic 2", filtered) with { Kind = "Kind A", ShowsKind = false },
            Topic(Topic3, "Topic 3", Line("line-3a", Topic3, "Words in A1", Speaker1, AnchorA1),
                Line("line-3b", Topic3, "Words in both", Speaker2),
                Line("line-3c", Topic3, "Words in A2", Speaker2, AnchorA2)),
            Topic(Topic4, "Topic 4", Line("line-4a", Topic4, "Fourth words", Speaker2)) with
            {
                Kind = "Kind B",
                Detail = "Own detail"
            },
            Topic(Topic5, "Topic 5", Line("line-5a", Topic5, "Fifth words", Speaker2)),
            Topic(Topic6, "Topic 6", Line("line-6a", Topic6, "Loose words", Speaker2))
        ];
        ConversationAnchor[] anchors =
        [
            Anchor(AnchorA, "Anchor A", "Outer",
            [
                Anchor(AnchorA1, "Anchor A1", "Inner", [], Topic1, Topic2, Topic3),
                Anchor(AnchorA2, "Anchor A2", "Inner", [], Topic3, Topic4, Topic5)
            ]) with { EditorId = "AnchorOne" },
            Anchor(AnchorB, "Anchor B", "Outer", []) with
            {
                Media = [new ConversationMedia(ConversationMediaKind.Clip, ConversationMediaStatus.Missing)]
            }
        ];
        var group = new ConversationSpeakerGroup(GroupLabel,
            [Target(ConversationTargetKind.Speaker, Speaker2), Target(ConversationTargetKind.Line, "line-1a")]);
        ConversationSpeaker[] speakers =
        [
            Speaker(Speaker1, "Speaker 1") with { Groups = [group] },
            Speaker(Speaker2, "Speaker 2"),
            Speaker(Speaker3, "Speaker 3")
        ];
        return Document(anchors, topics, speakers);
    }

    /// <summary>An index over a new <see cref="Sample" /> document.</summary>
    /// <returns>The index.</returns>
    internal static ConversationIndex SampleIndex() => ConversationIndex.Create(Sample());
}
