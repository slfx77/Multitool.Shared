// SPDX-License-Identifier: 0BSD
using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Styles;

namespace Slfx77.Multitool.WinUI.Dialogue;

/// <summary>One reply the player can give, or one topic a line leads to.</summary>
/// <param name="Text">The words.</param>
/// <param name="IsOpen">Whether it can be chosen now.</param>
/// <param name="Reason">Why it can't be chosen, shown below the words, or null.</param>
public sealed record DialogueReply(string Text, bool IsOpen = true, string? Reason = null);

/// <summary>Replies under each other, one row each with a divider below; a reply that can be given has a number.</summary>
public sealed partial class ReplyList : UserControl
{
    private readonly StackPanel _rows = new();

    /// <summary>Creates an empty list.</summary>
    public ReplyList()
    {
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        Content = _rows;
    }

    /// <summary>Whether the replies that can be given are counted from one.</summary>
    public bool IsNumbered { get; init; }

    /// <summary>Raised with the reply's place in the list when the person gives it.</summary>
    public event EventHandler<int>? Chosen;

    /// <summary>Replaces the replies.</summary>
    /// <param name="replies">The replies in order.</param>
    public void Show(IReadOnlyList<DialogueReply> replies)
    {
        ArgumentNullException.ThrowIfNull(replies);
        _rows.Children.Clear();
        int number = 0;
        for (int i = 0; i < replies.Count; i++)
        {
            int index = i;
            var row = Row(replies[i], IsNumbered && replies[i].IsOpen ? ++number : 0);
            row.Click += (_, _) => Chosen?.Invoke(this, index);
            _rows.Children.Add(row);
        }
    }

    private static Button Row(DialogueReply reply, int number)
    {
        var resources = Application.Current.Resources;
        var words = new StackPanel { Children = { new TextBlock { Text = reply.Text, TextWrapping = TextWrapping.Wrap, LineHeight = 20 } } };
        if (!string.IsNullOrEmpty(reply.Reason))
        {
            words.Children.Add(new TextBlock { Text = reply.Reason, Style = (Style)resources["ExploreMetadataStyle"], TextWrapping = TextWrapping.Wrap });
        }
        var line = new Grid { ColumnDefinitions = { new ColumnDefinition { Width = GridLength.Auto }, new ColumnDefinition() }, Children = { words } };
        Grid.SetColumn(words, 1);
        if (number > 0)
        {
            var mark = new TextBlock { Text = number.ToString(CultureInfo.CurrentCulture) + ".", Margin = new Thickness(0, 0, 8, 0) };
            mark.Paint(TextBlock.ForegroundProperty, "AccentTextFillColorPrimaryBrush");
            line.Children.Add(mark);
        }
        var row = new Button { Content = line, IsEnabled = reply.IsOpen, Style = (Style)resources["WorkspaceReplyStyle"] };
        AutomationProperties.SetName(row, reply.Text);
        if (!string.IsNullOrEmpty(reply.Reason))
        {
            AutomationProperties.SetHelpText(row, reply.Reason);
        }
        return row;
    }
}
