// SPDX-License-Identifier: 0BSD

using System.Collections;
using Slfx77.Multitool.Core.Dialogue;
using Slfx77.Multitool.Core.Presentation.Dialogue;
using Xunit;
using static Slfx77.Multitool.Core.Tests.Dialogue.ConversationFixtures;

namespace Slfx77.Multitool.Core.Tests.Dialogue;

/// <summary>Checks the neutral conversation records' defaults and input validation.</summary>
public sealed class ConversationModelTests
{
    /// <summary>Optional collections default to empty collections.</summary>
    [Fact]
    public void DefaultsAreEmptyLists()
    {
        var key = Key("item");
        var line = new ConversationLine(key, key);
        object[] records =
        [
            Document(),
            Source(),
            new ConversationAnchor(key, "Anchor", "Kind"),
            new ConversationTopic(key, "Topic"),
            line,
            new ConversationPart(0, null),
            new ConversationSpeaker(key, "Speaker", "Person"),
            new ConversationSpeakerGroup("Group", []),
            new ConversationSpeakerRef("Speaker"),
            new ConversationSpeakerMatch("Kind", "Text"),
            new ConversationOrigin("input"),
            new ConversationMedia(ConversationMediaKind.Voice, ConversationMediaStatus.Missing),
            new ConversationRow(line),
        ];
        foreach (var record in records)
        {
            var lists = record.GetType().GetProperties().Where(property =>
                property.PropertyType.IsGenericType &&
                property.PropertyType.GetGenericTypeDefinition() == typeof(IReadOnlyList<>));
            Assert.All(lists, property =>
            {
                var value = Assert.IsAssignableFrom<IEnumerable>(property.GetValue(record));
                Assert.Empty(value);
            });
        }
    }

    /// <summary>Undefined enum values and flag bits are rejected.</summary>
    [Fact]
    public void EnumsAreChecked()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ConversationSource((ConversationSourceKind)99, "Input"));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ConversationMedia((ConversationMediaKind)99, ConversationMediaStatus.Missing));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ConversationMedia(ConversationMediaKind.Voice, (ConversationMediaStatus)99));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ConversationMediaLocation("clip", (ConversationMediaUnit)99));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ConversationLine(Key("line"), Key("topic")) { Flags = (ConversationLineFlags)2 });
    }

    /// <summary>Each supported origin identity is sufficient by itself.</summary>
    [Fact]
    public void OriginNeedsPathStringIdOrRecord()
    {
        var record = Target(ConversationTargetKind.Record, "record");
        Assert.Throws<ArgumentException>(() => new ConversationOrigin(null));
        Assert.Equal("input", new ConversationOrigin("input").Path);
        Assert.Equal("42", new ConversationOrigin(null, "42").StringId);
        Assert.Same(record, new ConversationOrigin(null, record: record).Record);
    }

    /// <summary>A file range has a unit, start and length together.</summary>
    [Fact]
    public void LocationUnitMatchesRange()
    {
        Assert.Throws<ArgumentException>("Unit", () => new ConversationMediaLocation("clip", Start: 1));
        Assert.Throws<ArgumentException>("Unit", () => new ConversationMediaLocation("clip", ConversationMediaUnit.Sector, 2));
        var range = new ConversationMediaLocation("clip", ConversationMediaUnit.Byte, 2, 8);
        Assert.Equal(2L, range.Start);
        Assert.Equal(8L, range.Length);
    }

    /// <summary>A successful search keeps the chosen file as part of the media value.</summary>
    [Fact]
    public void ResolvedMediaNeedsLocation()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new ConversationMedia(ConversationMediaKind.Voice, ConversationMediaStatus.Resolved));
        var path = new ConversationMediaLocation("clip");
        var media = new ConversationMedia(ConversationMediaKind.Voice, ConversationMediaStatus.Resolved, path);
        Assert.Same(path, media.Location);
    }

    /// <summary>A line consisting only of voice keeps its media on a single textless part.</summary>
    [Fact]
    public void MediaOnlyLineHasOneTextlessPart()
    {
        var part = Assert.Single(MediaOnlyLine("line", "topic").Parts);
        Assert.Null(part.Text);
        Assert.Equal(ConversationMediaKind.Voice, Assert.Single(part.Media).Kind);
    }

    /// <summary>Conditions preserve fragment order and code markers.</summary>
    [Fact]
    public void ConditionTextJoinsPhrases()
    {
        var condition = new ConversationCondition(ConversationConditionKind.Test,
            [new ConversationPhrase("Has "), new ConversationPhrase("Item", IsCode: true)]);
        Assert.Equal("Has Item", condition.Text);
        Assert.True(condition.Phrases[1].IsCode);
        Assert.Throws<ArgumentException>(() => new ConversationCondition(ConversationConditionKind.Test, []));
        Assert.Throws<ArgumentOutOfRangeException>(() => condition with { Alternatives = 0 });
    }

    /// <summary>Both initializer orders reject a cue interval with a reversed end.</summary>
    [Fact]
    public void PartEndBeforeStartThrows()
    {
        var start = TimeSpan.FromSeconds(2);
        var end = TimeSpan.FromSeconds(1);
        Assert.Throws<ArgumentOutOfRangeException>(() => new ConversationPart(0, "Cue") { Start = start, End = end });
        Assert.Throws<ArgumentOutOfRangeException>(() => new ConversationPart(0, "Cue") { End = end, Start = start });
    }

    /// <summary>A text span belongs only to a word link.</summary>
    [Fact]
    public void WordSpanOnlyOnWordLinks()
    {
        var span = new ConversationTextSpan(0, 1, 2);
        Assert.Throws<ArgumentException>(() => Link(ConversationLinkKind.Choice, "topic") with { Span = span });
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Link(ConversationLinkKind.Word, "topic") with { Span = default(ConversationTextSpan) });
        Assert.Equal(span, (Link(ConversationLinkKind.Word, "topic") with { Span = span }).Span);
    }
}
