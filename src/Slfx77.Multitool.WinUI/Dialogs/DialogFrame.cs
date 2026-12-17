// SPDX-License-Identifier: 0BSD
using System.Runtime.CompilerServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Styles;
using Slfx77.Multitool.WinUI.Workspaces;

namespace Slfx77.Multitool.WinUI.Dialogs;

/// <summary>A window inside the application: a caption over its title, the content, and a state with commands below.</summary>
/// <remarks>The frame can be drawn on its own; <see cref="ShowAsync" /> puts it into the platform's dialog, which keeps the focus and closes on Escape.</remarks>
public sealed partial class DialogFrame : UserControl
{
    private const double Side = 22;

    // The platform allows one dialog at a time and throws on a second, also while the first one is still closing.
    private static readonly ConditionalWeakTable<XamlRoot, Task> Shown = [];
    private readonly TextBlock _caption = new();
    private readonly TextBlock _title = new();
    private readonly StackPanel _commands = new() { Orientation = Orientation.Horizontal, Spacing = WorkspaceMetrics.Gap };
    private readonly double _width;
    private readonly double _height = double.NaN;
    private ContentDialog? _dialog;

    /// <summary>Composes an empty window of the given size, which shrinks with the application.</summary>
    /// <param name="width">The width in effective pixels.</param>
    /// <param name="height">The height in effective pixels.</param>
    public DialogFrame(double width, double height) : this(width)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        Height = _height = height;
    }

    /// <summary>Composes an empty window that is as high as its content, such as a question.</summary>
    /// <param name="width">The width in effective pixels.</param>
    public DialogFrame(double width)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        Width = _width = width;
        var resources = Application.Current.Resources;
        _caption.Style = (Style)resources["CaptionTextBlockStyle"];
        _caption.Paint(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
        _title.Style = (Style)resources["SubtitleTextBlockStyle"];
        AutomationProperties.SetHeadingLevel(_title, AutomationHeadingLevel.Level1);
        Status = new TextBlock
        {
            Style = (Style)resources["CaptionTextBlockStyle"],
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis
        }.Paint(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
        AutomationProperties.SetLiveSetting(Status, AutomationLiveSetting.Polite);

        var head = new Border
        {
            Child = new StackPanel { Spacing = 2, Children = { _caption, _title, Top } },
            Padding = new Thickness(Side, 16, Side, 14),
            BorderThickness = new Thickness(0, 0, 0, 1)
        }.Paint(Border.BorderBrushProperty, "ExploreDividerBrush");
        Grid.SetColumn(_commands, 1);
        var foot = new Border
        {
            Child = new Grid
            {
                ColumnDefinitions = { new ColumnDefinition(), new ColumnDefinition { Width = GridLength.Auto } },
                ColumnSpacing = WorkspaceMetrics.Inset,
                Children = { Status, _commands }
            },
            Padding = new Thickness(Side, 14, Side, 14),
            BorderThickness = new Thickness(0, 1, 0, 0)
        }.Paint(Border.BorderBrushProperty, "ExploreDividerBrush").Paint(Border.BackgroundProperty, "ExploreDialogFootBrush");
        Grid.SetRow(Body, 1);
        Grid.SetRow(foot, 2);
        Content = new Grid
        {
            RowDefinitions = { new RowDefinition { Height = GridLength.Auto }, new RowDefinition(), new RowDefinition { Height = GridLength.Auto } },
            Children = { head, Body, foot }
        };
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
    }

    /// <summary>The short line above the title, such as the game or the application.</summary>
    public string Caption
    {
        get => _caption.Text;
        set => _caption.Text = value;
    }

    /// <summary>The window's localized name.</summary>
    public string Title
    {
        get => _title.Text;
        set
        {
            _title.Text = value;
            AutomationProperties.SetName(this, value);
        }
    }

    /// <summary>Controls below the title that belong to the whole window, such as a search.</summary>
    public StackPanel Top { get; } = new() { Spacing = 10 };

    /// <summary>The content between the two dividers.</summary>
    public Grid Body { get; } = new();

    /// <summary>Puts parts below each other into the window's content, with the window's side space. They scroll when the window is too low.</summary>
    /// <param name="parts">The parts from the top.</param>
    public void Show(params UIElement[] parts)
    {
        ArgumentNullException.ThrowIfNull(parts);
        var stack = new StackPanel { Spacing = WorkspaceMetrics.Inset, Padding = new Thickness(Side, 16, Side, 16) };
        foreach (var part in parts)
        {
            stack.Children.Add(part);
        }
        Body.Children.Clear();
        Body.Children.Add(new ScrollViewer { Content = stack });
    }

    /// <summary>The state at the left of the commands.</summary>
    public TextBlock Status { get; }

    /// <summary>Adds a command at the right end.</summary>
    /// <param name="text">The localized text.</param>
    /// <param name="primary">Whether this is the window's main command.</param>
    /// <returns>The button.</returns>
    public Button AddCommand(string text, bool primary = false)
    {
        var button = new Button { Content = text, MinWidth = 104, Height = WorkspaceMetrics.ControlHeight };
        if (primary)
        {
            button.Style = (Style)Application.Current.Resources["AccentButtonStyle"];
        }
        _commands.Children.Add(button);
        return button;
    }

    /// <summary>Shows the window over the application until it is closed. It waits while another one is open or still closing.</summary>
    /// <param name="root">The application window's root.</param>
    public async Task ShowAsync(XamlRoot root)
    {
        ArgumentNullException.ThrowIfNull(root);
        if (_dialog is not null)
        {
            return;
        }
        while (Shown.TryGetValue(root, out var before) && !before.IsCompleted)
        {
            await before;
        }
        _dialog = new ContentDialog { XamlRoot = root, Content = this, RequestedTheme = (root.Content as FrameworkElement)?.ActualTheme ?? ElementTheme.Default };
        if (Application.Current.Resources.TryGetValue("MultitoolContentDialogStyle", out var style))
        {
            _dialog.Style = (Style)style;
        }
        // The frame has its own edges and buttons, so the platform's dialog adds no room of its own.
        _dialog.Resources["ContentDialogPadding"] = new Thickness(0);
        _dialog.Resources["ContentDialogMinWidth"] = 0.0;
        _dialog.Resources["ContentDialogMaxWidth"] = _width + 2;
        _dialog.Resources["ContentDialogMaxHeight"] = double.IsNaN(_height) ? 4096.0 : _height + 2;
        AutomationProperties.SetName(_dialog, Title);
        root.Changed += Fit;
        Fit(root, null);
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Shown.AddOrUpdate(root, closed.Task);
        try
        {
            await _dialog.ShowAsync();
        }
        finally
        {
            root.Changed -= Fit;
            _dialog.Content = null;
            _dialog = null;
            closed.SetResult();
        }

        void Fit(XamlRoot sender, XamlRootChangedEventArgs? args)
        {
            double room = Math.Max(240, sender.Size.Height - 34);
            (Width, MaxHeight) = (Math.Max(280, Math.Min(_width, sender.Size.Width - 34)), room);
            if (!double.IsNaN(_height))
            {
                Height = Math.Min(_height, room);
            }
        }
    }

    /// <summary>Closes the window.</summary>
    public void Close() => _dialog?.Hide();
}
