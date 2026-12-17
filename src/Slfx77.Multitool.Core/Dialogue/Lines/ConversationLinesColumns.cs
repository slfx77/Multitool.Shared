// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Tables;

namespace Slfx77.Multitool.Core.Dialogue.Lines;

/// <summary>The Lines table's columns, search fields and options.</summary>
public static class ConversationLinesColumns
{
    /// <summary>The number column's identity.</summary>
    public const string NumberId = "number";

    /// <summary>The line text column's identity; it names each row.</summary>
    public const string LineId = "line";

    /// <summary>The speaker column's identity.</summary>
    public const string SpeakerId = "speaker";

    /// <summary>The conditions column's identity.</summary>
    public const string WhenId = "when";

    /// <summary>The column's identity for what follows a line.</summary>
    public const string ThenId = "then";

    /// <summary>The voice status column's identity.</summary>
    public const string VoiceId = "voice";

    /// <summary>The shown id column's identity.</summary>
    public const string IdId = "id";

    /// <summary>The optional story order column's identity.</summary>
    public const string StoryOrderId = "storyOrder";

    /// <summary>The columns in display order: number, line, speaker, when, then, voice and the hidden id.</summary>
    /// <param name="showSpeaker">Whether the speaker column is shown.</param>
    /// <returns>A new list; the app may append its own columns that read row.Line.</returns>
    public static IReadOnlyList<TableColumn<ConversationLinesRow>> Create(bool showSpeaker) =>
        Create(showSpeaker, showStoryOrder: false);

    /// <summary>Creates the Lines columns with an optional numeric story order alongside the authored number.</summary>
    /// <param name="showSpeaker">Whether the speaker column is shown.</param>
    /// <param name="showStoryOrder">Whether the selected source provides chronology.</param>
    /// <returns>The columns the application can bind to its ordinary table.</returns>
    public static IReadOnlyList<TableColumn<ConversationLinesRow>> Create(bool showSpeaker, bool showStoryOrder)
    {
        var columns = new List<TableColumn<ConversationLinesRow>>
        {
            new(NumberId, ConversationLinesText.ColumnNumberKey, TableColumnKind.Number, row => row.Number)
            {
                Text = row => row.NumberText,
                Width = 40,
                AlignStart = true
            },
            new(LineId, ConversationLinesText.ColumnLineKey, TableColumnKind.Text, row => row.Text)
            {
                Width = 3,
                Star = true,
                Wrap = true,
                ToolTip = row => row.Detail
            },
            new(SpeakerId, ConversationLinesText.ColumnSpeakerKey, TableColumnKind.Text, row => row.Speaker)
            {
                Visible = showSpeaker
            },
            new(WhenId, ConversationLinesText.ColumnWhenKey, TableColumnKind.Text, row => row.When)
            {
                Text = row => ConversationLinesText.Flow(row.When),
                Width = 1,
                Star = true,
                MinWidth = 144,
                Wrap = true,
                Minor = true
            },
            new(ThenId, ConversationLinesText.ColumnThenKey, TableColumnKind.Text, row => row.Then)
            {
                Text = row => ConversationLinesText.Flow(row.Then),
                Width = 1,
                Star = true,
                MinWidth = 144,
                Wrap = true,
                Minor = true
            },
            new(VoiceId, ConversationLinesText.ColumnVoiceKey, TableColumnKind.Status, row => row.Voice),
            new(IdId, ConversationLinesText.ColumnIdKey, TableColumnKind.Text, row => row.Id)
            {
                Monospace = true,
                Visible = false
            }
        };

        if (showStoryOrder)
        {
            columns.Insert(1, new TableColumn<ConversationLinesRow>(StoryOrderId,
                ConversationLinesText.ColumnStoryOrderKey, TableColumnKind.Number, row => row.Line?.StoryOrder));
        }

        return columns;
    }

    /// <summary>Pass to TableProjection / ItemTable.Bind as searchFields: Text, Speaker, When, Then, Id.</summary>
    /// <param name="row">A row of the table.</param>
    /// <returns>The row's searchable texts; a missing one is null.</returns>
    /// <exception cref="ArgumentNullException">The row is null.</exception>
    public static IEnumerable<string?> SearchFields(ConversationLinesRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return [row.Text, row.Speaker, row.When, row.Then, row.Id];
    }

    /// <summary>
    ///     The Lines table's options: no checks, topic groups, one selected row, stored order until the user sorts, and
    ///     ties ordered by number.
    /// </summary>
    /// <param name="settingsKey">The name the table's view is kept under, or null to keep nothing.</param>
    /// <returns>New options.</returns>
    /// <exception cref="ArgumentException">The key is not a valid table settings key.</exception>
    public static TableOptions Options(string? settingsKey) => Options(settingsKey, TableSort.None);

    /// <summary>Creates Lines options with a starting sort that the table's usual sort commands can override.</summary>
    /// <param name="settingsKey">The name the table's view is kept under, or null to keep nothing.</param>
    /// <param name="defaultSort">The initial sort for the selected source or anchor.</param>
    /// <returns>The Lines table options.</returns>
    public static TableOptions Options(string? settingsKey, TableSort defaultSort)
    {
        return new TableOptions
        {
            Checks = TableCheckMode.None,
            Expansion = TableExpansion.Groups,
            Selection = TableSelection.One,
            DefaultSort = defaultSort,
            TieBreakColumnId = NumberId,
            SettingsKey = settingsKey
        };
    }
}
