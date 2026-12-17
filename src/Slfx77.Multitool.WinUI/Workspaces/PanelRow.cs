// SPDX-License-Identifier: 0BSD
using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Styles;
using Windows.UI;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>The rows of a <see cref="PanelSection" />, so fields, sliders and choices line up in every side panel.</summary>
public static class PanelRow
{
    private const double FieldWidth = 144;
    private const double FactLabelWidth = 112;

    /// <summary>A label at the left and its control at the right end.</summary>
    /// <param name="label">The localized label, which also names the control.</param>
    /// <param name="control">A list, time picker, switch or other control.</param>
    public static Grid Field(string label, FrameworkElement control)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentNullException.ThrowIfNull(control);
        var row = new Grid { ColumnSpacing = WorkspaceMetrics.Gap, MinHeight = WorkspaceMetrics.ControlHeight };
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var text = Text(label, "BodyTextBlockStyle");
        text.TextWrapping = TextWrapping.Wrap;
        if (control is ComboBox or TimePicker || control is Slider && double.IsNaN(control.Width))
        {
            if (control is TimePicker)
            {
                control.Loaded += FitTimePicker;
            }
            control.MinWidth = 0;
            control.Width = FieldWidth;
        }
        control.VerticalAlignment = VerticalAlignment.Center;
        // A switch asks for 40 pixels; its row is as high as the others.
        if (control is ToggleSwitch)
        {
            control.Margin = new Thickness(0, -4, 0, -4);
        }
        AutomationProperties.SetName(control, label);
        Grid.SetColumn(control, 1);
        row.Children.Add(text);
        row.Children.Add(control);
        return row;
    }

    /// <summary>A control over the panel's width under its label, for text and long choices.</summary>
    /// <param name="label">The localized label, which also names the control.</param>
    /// <param name="control">A text box, list or other control.</param>
    public static StackPanel Above(string label, FrameworkElement control)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentNullException.ThrowIfNull(control);
        var text = Text(label, "BodyTextBlockStyle");
        text.FontSize = 13;
        text.Paint(TextBlock.ForegroundProperty, "ExploreMutedBrush");
        control.HorizontalAlignment = HorizontalAlignment.Stretch;
        AutomationProperties.SetName(control, label);
        return new StackPanel { Spacing = 4, Children = { text, control } };
    }

    /// <summary>A slider between its limits.</summary>
    /// <param name="slider">The slider, already named for accessibility.</param>
    /// <param name="minimum">The lower limit's text.</param>
    /// <param name="maximum">The upper limit's text.</param>
    public static Grid Range(Slider slider, string minimum, string maximum)
    {
        ArgumentNullException.ThrowIfNull(slider);
        var row = new Grid { ColumnSpacing = WorkspaceMetrics.Gap, Height = WorkspaceMetrics.ControlHeight };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        slider.VerticalAlignment = VerticalAlignment.Center;
        var upper = Note(maximum);
        Grid.SetColumn(slider, 1);
        Grid.SetColumn(upper, 2);
        row.Children.Add(Note(minimum));
        row.Children.Add(slider);
        row.Children.Add(upper);
        return row;
    }

    /// <summary>A label with the current amount at the right end, above a slider.</summary>
    public static Grid Amount(string label, TextBlock amount)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentNullException.ThrowIfNull(amount);
        var row = new Grid { ColumnSpacing = WorkspaceMetrics.Gap };
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(amount, 1);
        row.Children.Add(Text(label, "BodyTextBlockStyle"));
        row.Children.Add(amount);
        return row;
    }

    /// <summary>Labeled facts in one column, a row each with a divider below.</summary>
    /// <param name="facts">The localized labels and their values in order.</param>
    public static StackPanel Facts(params (string Label, string Value)[] facts)
    {
        ArgumentNullException.ThrowIfNull(facts);
        var rows = new StackPanel();
        foreach (var (label, value) in facts)
        {
            rows.Children.Add(new ExplorePropertyRow(label, Text(value, "ExplorePropertyValueStyle")) { LabelWidth = FactLabelWidth });
        }
        return rows;
    }

    /// <summary>One labeled fact, with a divider below. A value that leads somewhere is a link.</summary>
    /// <param name="label">The localized label.</param>
    /// <param name="value">The value.</param>
    /// <param name="labelWidth">The label column, the same for all rows of a page.</param>
    /// <param name="open">Opens what the value names, or null for a plain value.</param>
    public static ExplorePropertyRow Fact(string label, string value, double labelWidth = FactLabelWidth, Action? open = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentNullException.ThrowIfNull(value);
        var text = Text(value, "ExplorePropertyValueStyle");
        if (open is not null)
        {
            LinkText.Show(text, value, ThemeBrush.Create(text, LinkText.BrushKey), open);
        }
        return new ExplorePropertyRow(label, text) { LabelWidth = labelWidth };
    }

    /// <summary>A short warning over what it is about, such as "Damaged save: 47% could be read".</summary>
    /// <param name="text">The localized warning.</param>
    public static Border Warning(string text)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        var line = Text(text, "ExplorePropertyValueStyle");
        line.Paint(TextBlock.ForegroundProperty, "ExploreWarningTextBrush");
        return new Border { Child = line, Padding = new Thickness(12, 6, 12, 6), CornerRadius = new CornerRadius(3) }.Paint(Border.BackgroundProperty, "ExploreWarningBrush");
    }

    /// <summary>A name that opens what it stands for, with a fact at the right end, a row each with a divider below.</summary>
    /// <param name="text">The localized name.</param>
    /// <param name="open">Opens it.</param>
    /// <param name="detail">A fact such as a count, or null.</param>
    /// <param name="openDetail">Opens what the fact stands for, or null for a plain fact.</param>
    public static Border Link(string text, Action open, string? detail = null, Action? openDetail = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        ArgumentNullException.ThrowIfNull(open);
        var row = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(), new ColumnDefinition { Width = GridLength.Auto } },
            ColumnSpacing = 8,
            MinHeight = 32,
            Children = { Target(text, open) }
        };
        if (!string.IsNullOrEmpty(detail))
        {
            FrameworkElement fact;
            if (openDetail is null)
            {
                fact = Text(detail, "ExplorePropertyValueStyle");
                fact.Paint(TextBlock.ForegroundProperty, "ExploreMutedBrush");
            }
            else
            {
                fact = Target(detail, openDetail);
            }
            fact.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(fact, 1);
            row.Children.Add(fact);
        }
        return new Border { Child = row, BorderThickness = new Thickness(0, 0, 0, 1) }.Paint(Border.BorderBrushProperty, "ExploreDividerBrush");

        static HyperlinkButton Target(string name, Action follow)
        {
            var link = new HyperlinkButton
            {
                Content = new TextBlock { Text = name, TextWrapping = TextWrapping.Wrap, FontSize = 13, LineHeight = 20 },
                Style = (Style)Application.Current.Resources["WorkspaceLinkStyle"],
                Padding = new Thickness(0, 6, 0, 6),
                BorderThickness = new Thickness(0),
                HorizontalAlignment = HorizontalAlignment.Left
            };
            AutomationProperties.SetName(link, name);
            link.Click += (_, _) => follow();
            return link;
        }
    }

    /// <summary>One entry of a map's key: its color, its name and a fact such as its count.</summary>
    /// <param name="color">The color on the map.</param>
    /// <param name="label">The localized name.</param>
    /// <param name="value">The fact.</param>
    public static ExplorePropertyRow Key(Color color, string label, string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        return new ExplorePropertyRow(label, Text(value, "ExplorePropertyValueStyle")) { LabelWidth = FactLabelWidth, Swatch = color };
    }

    /// <summary>A color in use, with a link below it to the place where it is chosen, such as a viewer's background.</summary>
    /// <param name="label">The localized label.</param>
    /// <param name="color">The color shown beside the words.</param>
    /// <param name="text">What is in use, such as "Color · #1A1A2E".</param>
    /// <param name="link">The localized link, such as "Change in Settings".</param>
    /// <param name="open">Opens the place where it is chosen.</param>
    public static Grid Backdrop(string label, Color color, string text, string link, Action open)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(link);
        ArgumentNullException.ThrowIfNull(open);
        var swatch = new Border { Width = 16, Height = 16, CornerRadius = new CornerRadius(3), BorderThickness = new Thickness(1), Background = new SolidColorBrush(color) };
        swatch.Paint(Border.BorderBrushProperty, "ControlStrongStrokeColorDefaultBrush");
        var words = Text(text, "BodyTextBlockStyle");
        words.VerticalAlignment = VerticalAlignment.Center;
        var target = Jump(link, open);
        target.MinHeight = 20;
        var row = Entry(label, new StackPanel
        {
            Children = { new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Height = WorkspaceMetrics.ControlHeight, Children = { swatch, words } }, target }
        });
        var name = (TextBlock)row.Children[0];
        (name.VerticalAlignment, name.Margin) = (VerticalAlignment.Top, new Thickness(0, 6, 0, 0));
        return row;
    }

    /// <summary>A link on a line of its own that leads to another page. A long name wraps.</summary>
    /// <param name="text">The localized name, such as "Open in Assets".</param>
    /// <param name="open">Opens the page.</param>
    public static HyperlinkButton Jump(string text, Action open)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        ArgumentNullException.ThrowIfNull(open);
        var link = new HyperlinkButton
        {
            Content = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap },
            Style = (Style)Application.Current.Resources["WorkspaceLinkStyle"],
            HorizontalAlignment = HorizontalAlignment.Left
        };
        AutomationProperties.SetName(link, text);
        link.Click += (_, _) => open();
        return link;
    }

    /// <summary>A label and its control in the columns of <see cref="Facts" />, so fields and facts of one panel line up.</summary>
    /// <param name="label">The localized label, which also names the control.</param>
    /// <param name="control">A list, text box, slider or other control; it takes the rest of the row.</param>
    public static Grid Entry(string label, FrameworkElement control)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentNullException.ThrowIfNull(control);
        var text = Text(label, "BodyTextBlockStyle");
        (text.TextWrapping, text.VerticalAlignment) = (TextWrapping.Wrap, VerticalAlignment.Center);
        text.Paint(TextBlock.ForegroundProperty, "ExploreMutedBrush");
        (control.MinWidth, control.HorizontalAlignment, control.VerticalAlignment) = (0, HorizontalAlignment.Stretch, VerticalAlignment.Center);
        AutomationProperties.SetName(control, label);
        Grid.SetColumn(control, 1);
        return new Grid
        {
            ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(FactLabelWidth) }, new ColumnDefinition() },
            ColumnSpacing = 8,
            MinHeight = WorkspaceMetrics.ControlHeight,
            Children = { text, control }
        };
    }

    /// <summary>A number with a bar that shows its part of the largest one, such as a skater's ability.</summary>
    /// <param name="label">The localized name.</param>
    /// <param name="value">The number.</param>
    /// <param name="maximum">The largest number, over zero.</param>
    public static ExplorePropertyRow Meter(string label, int value, int maximum)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximum);
        var bar = MeterBar.Create(label, value, maximum);
        Grid.SetColumn(bar, 1);
        var number = Text(value.ToString(CultureInfo.CurrentCulture), "ExplorePropertyValueStyle");
        return new ExplorePropertyRow(label, new Grid
        {
            ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(32) }, new ColumnDefinition() },
            Children = { number, bar }
        })
        { LabelWidth = FactLabelWidth };
    }

    /// <summary>One choice of a group with a short line below its name.</summary>
    /// <param name="group">The group's identity.</param>
    /// <param name="name">The localized choice.</param>
    /// <param name="hint">The line below it.</param>
    /// <param name="chosen">Whether the choice starts selected.</param>
    public static RadioButton Choice(string group, string name, string hint, bool chosen = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(group);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        var lines = new StackPanel();
        lines.Children.Add(Text(name, "BodyStrongTextBlockStyle"));
        var note = Note(hint);
        note.TextWrapping = TextWrapping.Wrap;
        lines.Children.Add(note);
        var button = new RadioButton { Content = lines, GroupName = group, IsChecked = chosen, MinWidth = 0 };
        AutomationProperties.SetName(button, name);
        AutomationProperties.SetHelpText(button, hint);
        return button;
    }

    /// <summary>Numbered sentences, such as the reasons for a finding.</summary>
    /// <param name="steps">The sentences in order.</param>
    public static StackPanel Steps(params string[] steps)
    {
        ArgumentNullException.ThrowIfNull(steps);
        var list = new StackPanel { Spacing = WorkspaceMetrics.Gap };
        for (int i = 0; i < steps.Length; i++)
        {
            TextBlock number = Text($"{i + 1}.", "ExplorePropertyValueStyle"), sentence = Text(steps[i], "ExplorePropertyValueStyle");
            (number.VerticalAlignment, sentence.VerticalAlignment) = (VerticalAlignment.Top, VerticalAlignment.Top);
            Grid.SetColumn(sentence, 1);
            list.Children.Add(new Grid
            {
                ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(20) }, new ColumnDefinition() },
                Children = { number, sentence }
            });
        }
        return list;
    }

    /// <summary>A short muted line.</summary>
    public static TextBlock Note(string text)
    {
        var note = Text(text, "ExploreMetadataStyle");
        note.LineHeight = 18;
        return note;
    }

    /// <summary>A check box whose name may take two lines; either way the rows keep the panel's 6 px gap.</summary>
    /// <param name="text">The localized name.</param>
    /// <param name="isOn">Whether it starts checked.</param>
    /// <param name="hint">A longer explanation, shown on hover.</param>
    public static CheckBox Check(string text, bool isOn = false, string? hint = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        var check = new CheckBox
        {
            Content = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, LineHeight = 19 },
            IsChecked = isOn,
            Style = (Style)Application.Current.Resources["WorkspaceCheckStyle"]
        };
        AutomationProperties.SetName(check, text);
        if (!string.IsNullOrEmpty(hint))
        {
            ToolTipService.SetToolTip(check, hint);
        }
        return check;
    }

    /// <summary>A check box with a short muted line below its name, such as a layer and its depth.</summary>
    /// <param name="text">The localized name.</param>
    /// <param name="note">The line below it.</param>
    /// <param name="isOn">Whether it starts checked.</param>
    public static CheckBox CheckWithNote(string text, string note, bool isOn = false)
    {
        var check = Check(text, isOn);
        var name = (TextBlock)check.Content;
        check.Content = null;
        (name.TextWrapping, name.TextTrimming) = (TextWrapping.NoWrap, TextTrimming.CharacterEllipsis);
        ToolTipService.SetToolTip(name, text);
        check.Content = new StackPanel { Spacing = 2, Children = { name, Note(note) } };
        // The box stands at the name's line: the platform keeps it 6 px below the top of the control.
        (check.Padding, check.Margin, check.VerticalContentAlignment) = (new Thickness(8, 6, 0, 0), new Thickness(0, -6, 0, 0), VerticalAlignment.Top);
        AutomationProperties.SetHelpText(check, note);
        return check;
    }

    // The platform fixes its time picker's button at 242 or wider; a side panel has less.
    private static void FitTimePicker(object sender, RoutedEventArgs args)
    {
        var pending = new Queue<DependencyObject>([(DependencyObject)sender]);
        while (pending.TryDequeue(out var element))
        {
            if (element is Button button)
            {
                button.MinWidth = 0;
                return;
            }
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(element); i++)
            {
                pending.Enqueue(VisualTreeHelper.GetChild(element, i));
            }
        }
    }

    private static TextBlock Text(string text, string style) => new()
    {
        Text = text,
        Style = (Style)Application.Current.Resources[style],
        VerticalAlignment = VerticalAlignment.Center
    };
}
