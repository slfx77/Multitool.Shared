// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Presentation.Dialogue;
using Xunit;
using static Slfx77.Multitool.Core.Tests.Dialogue.ConversationFixtures;

namespace Slfx77.Multitool.Core.Tests.Dialogue;

/// <summary>Checks the conversation row shape filled by applications.</summary>
public sealed class ConversationRowTests
{
    /// <summary>A row uses exactly its line's identity.</summary>
    [Fact]
    public void KeyIsLineKey()
    {
        var line = Line("line", "topic");
        Assert.Same(line.Key, new ConversationRow(line).Key);
    }

    /// <summary>The app's accessible text is returned as entered.</summary>
    [Fact]
    public void ToStringIsAccessibleName()
    {
        var row = new ConversationRow(Line("line", "topic"));
        Assert.Equal("", row.ToString());
        Assert.Equal("Speaker, words", (row with { AccessibleName = "Speaker, words" }).ToString());
    }

    /// <summary>A band's ordinal cannot be negative.</summary>
    [Fact]
    public void BandRejectsNegative()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ConversationRow(Line("line", "topic")) { Band = -1 });
    }
}
