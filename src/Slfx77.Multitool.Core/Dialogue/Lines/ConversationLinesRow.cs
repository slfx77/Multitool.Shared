// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Tables;

namespace Slfx77.Multitool.Core.Dialogue.Lines;

/// <summary>What a Lines row stands for.</summary>
public enum ConversationLinesRowKind
{
    /// <summary>A topic's group header.</summary>
    Group,

    /// <summary>One line inside a group.</summary>
    Line
}

/// <summary>
///     One row of the Lines table: a topic's group or one of its lines, with every text built once. Rows are compared
///     by reference.
/// </summary>
public sealed class ConversationLinesRow
{
    private ConversationLinesRow(ConversationLinesRowKind kind, ConversationTopic topic, string text, string id)
    {
        Kind = kind;
        Topic = topic;
        Text = text;
        Id = id;
    }

    /// <summary>Gets what the row stands for.</summary>
    public ConversationLinesRowKind Kind { get; }

    /// <summary>Gets the topic of the row's group.</summary>
    public ConversationTopic Topic { get; }

    /// <summary>Gets the row's line, or null for a group.</summary>
    public ConversationLine? Line { get; private init; }

    /// <summary>Gets the line's 1-based position in its group, or null for a group.</summary>
    public int? Number { get; private init; }

    /// <summary>Gets the shown number: the line's own label, else its position; empty for a group.</summary>
    public string NumberText { get; private init; } = "";

    /// <summary>Gets the topic name for a group, or the line's part texts joined by line breaks.</summary>
    public string Text { get; }

    /// <summary>Gets a group's kind, id and line count, then its shared conditions; null for a line.</summary>
    public string? Detail { get; private init; }

    /// <summary>Gets the line's speaker text, or null for a group or a line with no speaker.</summary>
    public string? Speaker { get; private init; }

    /// <summary>Gets the line's conditions, one per line, or null when there are none.</summary>
    public string? When { get; private init; }

    /// <summary>Gets what follows the line, one item per line, or null when nothing does.</summary>
    public string? Then { get; private init; }

    /// <summary>Gets the line's voice status, or null for a group or a line with no voice.</summary>
    public TableStatus? Voice { get; private init; }

    /// <summary>Gets the row's shown id.</summary>
    public string Id { get; }

    /// <summary>Builds a topic's group row.</summary>
    /// <param name="topic">The topic.</param>
    /// <param name="lineCount">The lines in the group's scope.</param>
    /// <param name="strings">The display catalog.</param>
    /// <returns>The group row.</returns>
    internal static ConversationLinesRow ForGroup(ConversationTopic topic, int lineCount, IStringCatalog strings)
    {
        return new ConversationLinesRow(ConversationLinesRowKind.Group, topic, topic.Name,
            ConversationLinesText.GroupId(topic))
        {
            Detail = ConversationLinesText.GroupDetail(topic, lineCount, strings)
        };
    }

    /// <summary>Builds one line's row.</summary>
    /// <param name="topic">The line's group topic.</param>
    /// <param name="line">The line.</param>
    /// <param name="number">The line's 1-based position in the group.</param>
    /// <param name="index">The document's index.</param>
    /// <param name="strings">The display catalog.</param>
    /// <returns>The line row.</returns>
    internal static ConversationLinesRow ForLine(ConversationTopic topic, ConversationLine line, int number,
        ConversationIndex index, IStringCatalog strings)
    {
        return new ConversationLinesRow(ConversationLinesRowKind.Line, topic, ConversationLinesText.LineText(line),
            ConversationLinesText.LineId(line))
        {
            Line = line,
            Number = number,
            NumberText = line.NumberText ?? number.ToString(strings.Culture),
            Speaker = ConversationLinesText.Speaker(line, index),
            When = ConversationLinesText.When(line),
            Then = ConversationLinesText.Then(line, strings),
            Voice = ConversationLinesText.Voice(line, strings)
        };
    }
}
