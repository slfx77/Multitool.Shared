// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Dialogue;
using Slfx77.Multitool.Core.Records;
using Xunit;
using static Slfx77.Multitool.Core.Tests.Dialogue.ConversationFixtures;

namespace Slfx77.Multitool.Core.Tests.Dialogue;

/// <summary>Checks that representative source shapes fit the neutral conversation model.</summary>
public sealed class ConversationAdapterShapeTests
{
    /// <summary>Table and scene anchors preserve links, raw conditions and the gaps a reader identifies.</summary>
    [Fact]
    public void TableRowsFitWithKeyedLinks()
    {
        const string opening = "table-a/scene-b/conversation-3";
        const string followUp = "table-a/scene-b/conversation-4";
        var voice = new ConversationMedia(ConversationMediaKind.Voice, ConversationMediaStatus.Ambiguous)
        {
            Candidates = [new(new("first.wav")), new(new("second.wav"))]
        };
        var line = Line("table-a/scene-b/row-8", opening) with
        {
            Conditions = [new(ConversationConditionKind.Unread, [new("Clause 42", IsCode: true)]) { Label = "Clause" }],
            Parts = [Part(0, "Opening", voice)],
            Links = [Link(ConversationLinkKind.Next, followUp)],
            Sections = [new RecordSection("Fields", [new RecordField("Ordinal", "8")])]
        };
        var first = Topic(opening, "Opening", line);
        var next = Topic(followUp, "Continuation") with
        {
            Gaps = [new ConversationGap(ConversationGapKind.NotRead, "Conversation column")]
        };
        var scene = Anchor("scene-b", "Scene", opening, followUp);
        var table = Anchor("table-a", "Table", "Table", [scene]);
        var index = ConversationIndex.Create(Document([table], [first, next], []));
        Assert.Same(next, index.Resolve(Assert.Single(line.Links).Target));
        Assert.Equal("Clause", Assert.Single(line.Conditions).Label);
        Assert.Equal("8", Assert.Single(Assert.Single(line.Sections).Fields).Value);
        Assert.Equal(2, voice.Candidates.Count);
        Assert.Same(scene, Assert.Single(index.AnchorsOf(next.Key)));
        Assert.Single(next.Gaps);
    }

    /// <summary>Timed subtitle markup and container media retain provenance and variants.</summary>
    [Fact]
    public void TimedSubtitlesFitWithContainerMedia()
    {
        var clip = new ConversationMedia(ConversationMediaKind.Voice, ConversationMediaStatus.Resolved,
            new ConversationMediaLocation("disc", ConversationMediaUnit.Sector, 32, 8) { Channel = 2 })
        {
            Variant = "take-1",
            Candidates = [new(new("other-disc")) { Label = "take-2" }]
        };
        var timed = Line("timed", Topic1) with
        {
            Speaker = new ConversationSpeakerRef("Speaker"),
            Parts = [Part(0, "Text", clip) with { RawText = "[Speaker] Text", Start = TimeSpan.FromSeconds(1) }]
        };
        var untimed = Line("untimed", Topic1);
        var lines = Index(Topic(Topic1, "Subtitles", timed, untimed)).LinesOf(Key(Topic1));
        Assert.Equal("Speaker", lines[0].Speaker?.Text);
        Assert.Equal("[Speaker] Text", Assert.Single(lines[0].Parts).RawText);
        Assert.Equal(TimeSpan.FromSeconds(1), Assert.Single(lines[0].Parts).Start);
        Assert.Null(lines[1].Speaker);
        Assert.Null(Assert.Single(lines[1].Parts).Start);
        Assert.Equal(ConversationMediaUnit.Sector, clip.Location?.Unit);
        Assert.Equal("take-2", Assert.Single(clip.Candidates).Label);
    }

    /// <summary>Textless narration preserves its portrait, playback conditions and string origin.</summary>
    [Fact]
    public void MonologueFitsWithPortraitAndModeMedia()
    {
        var portrait = new ConversationMedia(ConversationMediaKind.Portrait, ConversationMediaStatus.Resolved,
            new ConversationMediaLocation("portrait.png"));
        var voice = Voice(ConversationMediaStatus.Resolved) with { Availability = [Condition("Disc mode")] };
        var line = Line("narration", Topic1) with
        {
            Speaker = new ConversationSpeakerRef("Narrator"),
            Parts = [Part(0, null, portrait, voice)],
            Origin = new ConversationOrigin(null, "text-12")
        };
        var indexed = Assert.Single(Index(Topic(Topic1, "Narration", line)).LinesOf(Key(Topic1)));
        Assert.Equal("Narrator", indexed.Speaker?.Text);
        var part = Assert.Single(indexed.Parts);
        Assert.Null(part.Text);
        Assert.Contains(part.Media, media => media.Kind == ConversationMediaKind.Portrait);
        Assert.Equal("Disc mode", Assert.Single(voice.Availability).Text);
        Assert.Equal("text-12", indexed.Origin?.StringId);
    }
}
