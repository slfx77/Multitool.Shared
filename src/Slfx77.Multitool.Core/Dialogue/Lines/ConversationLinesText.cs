// SPDX-License-Identifier: 0BSD

using System.Text;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Tables;

namespace Slfx77.Multitool.Core.Dialogue.Lines;

/// <summary>
///     The Lines rows' texts: group detail, line text, speaker, When, Then, the shown id and the voice status.
/// </summary>
internal static class ConversationLinesText
{
    private const int ShortItem = 24;

    internal const string ColumnNumberKey = "Dialogue.Column.Number";
    internal const string ColumnStoryOrderKey = "Dialogue.Column.StoryOrder";
    internal const string ColumnLineKey = "Dialogue.Column.Line";
    internal const string ColumnSpeakerKey = "Dialogue.Column.Speaker";
    internal const string ColumnWhenKey = "Dialogue.Column.When";
    internal const string ColumnThenKey = "Dialogue.Column.Then";
    internal const string ColumnVoiceKey = "Dialogue.Column.Voice";
    internal const string ColumnIdKey = "Dialogue.Column.Id";
    internal const string SeparatorKey = "Dialogue.Separator";
    internal const string OneLineKey = "Dialogue.Lines.One";
    internal const string LineCountKey = "Dialogue.Lines.Count";
    internal const string EndsKey = "Dialogue.Then.Ends";
    internal const string ChoiceKey = "Dialogue.Then.Choice";
    internal const string UnlocksKey = "Dialogue.Then.Unlocks";
    internal const string FollowUpKey = "Dialogue.Then.FollowUp";
    internal const string NextKey = "Dialogue.Then.Next";
    internal const string SharesTextKey = "Dialogue.Then.SharesText";
    internal const string VoiceResolvedKey = "Dialogue.Voice.Resolved";
    internal const string VoiceMissingKey = "Dialogue.Voice.Missing";
    internal const string VoiceAmbiguousKey = "Dialogue.Voice.Ambiguous";
    internal const string VoiceUnsupportedKey = "Dialogue.Voice.Unsupported";
    internal const string VoiceOtherSourceOnlyKey = "Dialogue.Voice.OtherSourceOnly";
    internal const string VoiceVariantNotFoundKey = "Dialogue.Voice.VariantNotFound";

    /// <summary>Every catalog key the Lines types use.</summary>
    internal static IReadOnlyList<string> Keys { get; } =
    [
        ColumnNumberKey, ColumnStoryOrderKey, ColumnLineKey, ColumnSpeakerKey, ColumnWhenKey, ColumnThenKey, ColumnVoiceKey, ColumnIdKey,
        SeparatorKey, OneLineKey, LineCountKey, EndsKey, ChoiceKey, UnlocksKey, FollowUpKey, NextKey, SharesTextKey,
        VoiceResolvedKey, VoiceMissingKey, VoiceAmbiguousKey, VoiceUnsupportedKey, VoiceOtherSourceOnlyKey,
        VoiceVariantNotFoundKey
    ];

    /// <summary>Items listed one per line, side by side for a cell that wraps. A short item isn't split over two lines.</summary>
    /// <param name="lines">The items, or null for none.</param>
    /// <returns>The items with space between them, or an empty text.</returns>
    internal static string Flow(string? lines) => lines is null ? string.Empty : string.Join("   ",
        lines.ReplaceLineEndings("\n").Split('\n').Select(item => item.Length > ShortItem ? item : item.Replace(' ', '\u00A0')));

    /// <summary>A group's shown id: the record's text, else the editor id, else the key.</summary>
    /// <param name="topic">The group's topic.</param>
    /// <returns>The id text.</returns>
    internal static string GroupId(ConversationTopic topic)
    {
        return topic.Record?.Text ?? topic.EditorId ?? topic.Key.Value;
    }

    /// <summary>A line's shown id: the editor id, else the origin record's text, else the key.</summary>
    /// <param name="line">The line.</param>
    /// <returns>The id text.</returns>
    internal static string LineId(ConversationLine line)
    {
        return line.EditorId ?? line.Origin?.Record?.Text ?? line.Key.Value;
    }

    /// <summary>
    ///     A group's detail: the kind, the id and the line count joined by the separator, then the shared conditions'
    ///     text, one per line.
    /// </summary>
    /// <param name="topic">The group's topic.</param>
    /// <param name="lineCount">The lines in the group's scope.</param>
    /// <param name="strings">The display catalog.</param>
    /// <returns>The detail text.</returns>
    internal static string GroupDetail(ConversationTopic topic, int lineCount, IStringCatalog strings)
    {
        var count = lineCount == 1 ? strings.GetString(OneLineKey) : strings.Format(LineCountKey, lineCount);
        var id = GroupId(topic);
        var head = topic.Kind is { } kind ? strings.Format(SeparatorKey, kind, id) : id;
        head = strings.Format(SeparatorKey, head, count);
        if (topic.SharedConditions.Count == 0)
        {
            return head;
        }

        var builder = new StringBuilder(head);
        foreach (var condition in topic.SharedConditions)
        {
            builder.Append('\n').Append(condition.Text);
        }

        return builder.ToString();
    }

    /// <summary>A line's text: its parts' text joined by line breaks; a part with no text adds nothing.</summary>
    /// <param name="line">The line.</param>
    /// <returns>The text; empty for a media-only line.</returns>
    internal static string LineText(ConversationLine line)
    {
        return string.Join('\n', line.Parts.Where(part => part.Text is not null).Select(part => part.Text));
    }

    /// <summary>A line's speaker: its own text, else the indexed speaker's name, else the raw value.</summary>
    /// <param name="line">The line.</param>
    /// <param name="index">The document's index.</param>
    /// <returns>The speaker text, or null for a blank cell.</returns>
    internal static string? Speaker(ConversationLine line, ConversationIndex index)
    {
        if (line.Speaker is not { } speaker)
        {
            return null;
        }

        var named = speaker.Key is { } key ? index.Speaker(key)?.Name : null;
        return speaker.Text ?? named ?? speaker.Raw;
    }

    /// <summary>A line's conditions, one text per line.</summary>
    /// <param name="line">The line.</param>
    /// <returns>The text, or null when the line has no conditions.</returns>
    internal static string? When(ConversationLine line)
    {
        return line.Conditions.Count == 0
            ? null
            : string.Join('\n', line.Conditions.Select(condition => condition.Text));
    }

    /// <summary>
    ///     What follows a line, one item per line: the end of the conversation, the effects, then the Choice, Unlocks,
    ///     FollowUp, Next and SharesText links in stored order.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <param name="strings">The display catalog.</param>
    /// <returns>The text, or null when nothing follows.</returns>
    internal static string? Then(ConversationLine line, IStringCatalog strings)
    {
        var items = new List<string>();
        if ((line.Flags & ConversationLineFlags.EndsConversation) != 0)
        {
            items.Add(strings.GetString(EndsKey));
        }

        foreach (var effect in line.Effects)
        {
            items.Add(effect.Text);
        }

        var choice = 0;
        foreach (var link in line.Links)
        {
            var label = link.Text ?? link.Target.Text ?? link.Target.Key.Value;
            switch (link.Kind)
            {
                case ConversationLinkKind.Choice:
                    choice++;
                    items.Add(strings.Format(ChoiceKey, choice, label));
                    break;
                case ConversationLinkKind.Unlocks:
                    items.Add(strings.Format(UnlocksKey, label));
                    break;
                case ConversationLinkKind.FollowUp:
                    items.Add(strings.Format(FollowUpKey, label));
                    break;
                case ConversationLinkKind.Next:
                    items.Add(strings.Format(NextKey, label));
                    break;
                case ConversationLinkKind.SharesText:
                    items.Add(strings.Format(SharesTextKey, label));
                    break;
                default:
                    break;
            }
        }

        return items.Count == 0 ? null : string.Join('\n', items);
    }

    /// <summary>
    ///     A line's voice status: the worst status over the voice media of all parts, the highest severity first
    ///     (Warning, then None, then Success) and the first in part order among equals.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <param name="strings">The display catalog.</param>
    /// <returns>The status with no detail, or null when no part has a voice.</returns>
    internal static TableStatus? Voice(ConversationLine line, IStringCatalog strings)
    {
        ConversationMedia? worst = null;
        var worstRank = -1;
        foreach (var part in line.Parts)
        {
            foreach (var media in part.Media)
            {
                if (media.Kind != ConversationMediaKind.Voice)
                {
                    continue;
                }

                var rank = Rank(Severity(media.Status));
                if (rank > worstRank)
                {
                    worst = media;
                    worstRank = rank;
                }
            }
        }

        return worst is null
            ? null
            : new TableStatus(strings.GetString(VoiceKey(worst.Status)), Severity(worst.Status));
    }

    /// <summary>The severity a media status is shown with.</summary>
    /// <param name="status">The media status.</param>
    /// <returns>Success for a resolved file, Warning for a missing, ambiguous or unsupported one, else None.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The status is not defined.</exception>
    internal static TableStatusSeverity Severity(ConversationMediaStatus status)
    {
        return status switch
        {
            ConversationMediaStatus.Resolved => TableStatusSeverity.Success,
            ConversationMediaStatus.Missing => TableStatusSeverity.Warning,
            ConversationMediaStatus.Ambiguous => TableStatusSeverity.Warning,
            ConversationMediaStatus.Unsupported => TableStatusSeverity.Warning,
            ConversationMediaStatus.OtherSourceOnly => TableStatusSeverity.None,
            ConversationMediaStatus.VariantNotFound => TableStatusSeverity.None,
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Not a media status.")
        };
    }

    /// <summary>The catalog key of a media status's caption.</summary>
    /// <param name="status">The media status.</param>
    /// <returns>The key.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The status is not defined.</exception>
    internal static string VoiceKey(ConversationMediaStatus status)
    {
        return status switch
        {
            ConversationMediaStatus.Resolved => VoiceResolvedKey,
            ConversationMediaStatus.Missing => VoiceMissingKey,
            ConversationMediaStatus.Ambiguous => VoiceAmbiguousKey,
            ConversationMediaStatus.Unsupported => VoiceUnsupportedKey,
            ConversationMediaStatus.OtherSourceOnly => VoiceOtherSourceOnlyKey,
            ConversationMediaStatus.VariantNotFound => VoiceVariantNotFoundKey,
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Not a media status.")
        };
    }

    /// <summary>The order in which severities win: Warning over None over Success.</summary>
    /// <param name="severity">A severity a media status maps to.</param>
    /// <returns>The rank; higher is worse.</returns>
    private static int Rank(TableStatusSeverity severity)
    {
        return severity switch
        {
            TableStatusSeverity.Warning => 2,
            TableStatusSeverity.None => 1,
            _ => 0
        };
    }
}
