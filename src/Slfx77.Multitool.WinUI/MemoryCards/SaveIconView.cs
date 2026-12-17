// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.MemoryCards;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Workspaces;

namespace Slfx77.Multitool.WinUI.MemoryCards;

/// <summary>
///     The icon of a memory card save with its facts: a PlayStation 2 model on its own background, to turn and play, or the
///     PlayStation pictures shown in turn. Nothing moves until Play is chosen.
/// </summary>
public sealed partial class SaveIconView : UserControl, IDisposable
{
    // The stage, a gap and the narrowest facts that still read well.
    private const double WideWidth = SaveIconStage.Side + 2 + 16 + 260;

    // The save doesn't hold the pace of its pictures.
    private static readonly TimeSpan PictureTime = TimeSpan.FromSeconds(0.4);
    private readonly ComboBox _file = new() { MinWidth = 160 };
    private readonly CheckBox _background = new() { IsChecked = true, MinWidth = 0 };
    private readonly ResponsiveCommandPanel _commands = new() { Gap = WorkspaceMetrics.Gap };
    private readonly SaveIconFacts _facts;
    private readonly Grid _layout = new();
    private readonly LocalizationController _localization;
    private readonly TextBlock _moment;
    private readonly Button _next;
    private readonly Button _play = new();
    private readonly Button _previous;
    private readonly Button _reset = new();
    private readonly SaveIconStage _stage = new();
    private MemoryCardIcon? _icon;
    private Ps2IconModel? _model;
    private int _picture;
    private IReadOnlyList<DecodedImage> _pictures = [];
    private bool _playing;
    private Ps2IconRenderer? _renderer;
    private TimeSpan? _seen;

    /// <summary>Creates an empty view.</summary>
    /// <param name="localization">The window's display language.</param>
    /// <param name="automationPrefix">The stable automation prefix.</param>
    public SaveIconView(LocalizationController localization, string automationPrefix = "SaveIcon")
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentException.ThrowIfNullOrWhiteSpace(automationPrefix);
        _localization = localization;
        _facts = new SaveIconFacts(localization);
        _previous = Arrow("\uE76B", "SaveIcon.Previous", automationPrefix + ".Previous");
        _next = Arrow("\uE76C", "SaveIcon.Next", automationPrefix + ".Next");
        _moment = PanelRow.Note(string.Empty);
        _moment.Padding = new Thickness(0, 8, 0, 8);
        localization.BindShared(_file, AutomationProperties.NameProperty, "SaveIcon.File");
        localization.BindShared(_background, ContentControl.ContentProperty, "SaveIcon.Background");
        localization.BindShared(_reset, ContentControl.ContentProperty, "SaveIcon.Reset");
        localization.BindShared(_stage, AutomationProperties.HelpTextProperty, "SaveIcon.Turn");
        AutomationProperties.SetAutomationId(_stage, automationPrefix + ".Stage");
        AutomationProperties.SetAutomationId(_file, automationPrefix + ".File");
        AutomationProperties.SetAutomationId(_play, automationPrefix + ".Play");
        AutomationProperties.SetAutomationId(_background, automationPrefix + ".Background");
        AutomationProperties.SetAutomationId(_reset, automationPrefix + ".Reset");
        AutomationProperties.SetAutomationId(_moment, automationPrefix + ".Moment");
        _file.SelectionChanged += (_, _) => ShowFile();
        _play.Click += (_, _) => IsPlaying = !IsPlaying;
        _previous.Click += (_, _) => Step(-1);
        _next.Click += (_, _) => Step(1);
        _reset.Click += (_, _) => Reset();
        _background.Click += (_, _) => _stage.View = _stage.View with { ShowsBackground = _background.IsChecked == true };
        foreach (var command in (UIElement[])[_file, _previous, _play, _next, _background, _reset, _moment])
        {
            _commands.Children.Add(command);
        }

        for (var row = 0; row < 3; row++)
        {
            _layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        }

        _layout.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _layout.ColumnDefinitions.Add(new ColumnDefinition());
        _layout.Children.Add(_stage);
        _layout.Children.Add(_facts);
        _layout.Children.Add(_commands);
        _stage.HorizontalAlignment = HorizontalAlignment.Left;
        _stage.VerticalAlignment = VerticalAlignment.Top;
        _commands.Margin = new Thickness(0, WorkspaceMetrics.Inset, 0, 0);
        Grid.SetColumnSpan(_commands, 2);
        Arrange(wide: true);
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        Content = _layout;
        Visibility = Visibility.Collapsed;
        SizeChanged += (_, args) => Arrange(args.NewSize.Width >= WideWidth);
        Unloaded += (_, _) => IsPlaying = false;
        NamePlay();
    }

    /// <summary>Whether the icon is moving.</summary>
    public bool IsPlaying
    {
        get => _playing;
        private set
        {
            if (_playing == value)
            {
                return;
            }

            _playing = value;
            _seen = null;
            if (value)
            {
                CompositionTarget.Rendering += OnRendering;
            }
            else
            {
                CompositionTarget.Rendering -= OnRendering;
            }

            NamePlay();
        }
    }

    /// <summary>Appends an application's own command, such as saving the picture or opening the icon in Assets.</summary>
    /// <param name="command">A button or list, already named.</param>
    public void AddCommand(FrameworkElement command)
    {
        ArgumentNullException.ThrowIfNull(command);
        _commands.Children.Insert(_commands.Children.Count - 1, command);
    }

    /// <summary>Shows a save's icon as it opens: the model for the list of saves, or the first picture.</summary>
    /// <param name="name">The save's title, for the accessible name.</param>
    /// <param name="icon">The icon, or null for a save without one.</param>
    public void Show(string name, MemoryCardIcon? icon)
    {
        Clear();
        if (icon is null)
        {
            return;
        }

        _icon = icon;
        _localization.Bind(_stage, AutomationProperties.NameProperty, _localization.SharedFormat("SaveIcon.Name", name));
        var hasModels = icon.Models.Count > 0;
        _file.Visibility = icon.Models.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
        _background.Visibility = hasModels && icon.Scene is not null ? Visibility.Visible : Visibility.Collapsed;
        _reset.Visibility = hasModels ? Visibility.Visible : Visibility.Collapsed;
        Visibility = Visibility.Visible;
        if (hasModels)
        {
            foreach (var file in icon.Models)
            {
                var item = new ComboBoxItem();
                _localization.BindChoice(item, SaveIconFacts.Describe(_localization, file));
                _file.Items.Add(item);
            }

            _file.SelectedIndex = 0;
            return;
        }

        _pictures = icon.Pictures;
        _facts.Show(_pictures);
        _stage.Show(_pictures);
        Offer(_pictures.Count > 1);
        ShowPicture(0);
    }

    /// <summary>Shows nothing, for a save without an icon that can be read.</summary>
    public void Clear()
    {
        IsPlaying = false;
        _icon = null;
        _model = null;
        _renderer = null;
        _file.Items.Clear();
        _pictures = [];
        _stage.Clear();
        Visibility = Visibility.Collapsed;
    }

    /// <summary>Draws what is shown as a picture to save: a model at any size, PlayStation pictures at their own.</summary>
    /// <param name="side">The side of a model's picture in pixels.</param>
    /// <returns>The picture, or null when nothing is shown.</returns>
    public DecodedImage? Capture(int side) =>
        _renderer is not null ? _renderer.Render(side, side, _stage.View) : _pictures.Count > 0 ? _pictures[_picture] : null;

    /// <inheritdoc />
    public void Dispose() => Clear();

    private void ShowFile()
    {
        if (_icon is not { } icon || _file.SelectedIndex < 0)
        {
            return;
        }

        IsPlaying = false;
        var file = icon.Models[_file.SelectedIndex];
        _model = file.Model;
        _renderer = new Ps2IconRenderer(file.Model, icon.Scene);
        _facts.Show(file, icon.Scene);
        Offer(Ps2IconMotion.Moves(file.Model));
        Reset();
    }

    private void Offer(bool moves) =>
        _play.Visibility = _previous.Visibility = _next.Visibility = _moment.Visibility = moves ? Visibility.Visible : Visibility.Collapsed;

    private void Reset()
    {
        if (_renderer is null || _model is null)
        {
            return;
        }

        _background.IsChecked = true;
        _stage.Show(_renderer, Ps2IconView.Start(_model));
        NameMoment();
    }

    private void Step(int by)
    {
        IsPlaying = false;
        if (_model is { } model)
        {
            _stage.View = _stage.View with { Time = Ps2IconMotion.Wrap(model.Animation, MathF.Round(_stage.View.Time) + by) };
            NameMoment();
        }
        else if (_pictures.Count > 0)
        {
            ShowPicture((_picture + by + _pictures.Count) % _pictures.Count);
        }
    }

    private void ShowPicture(int index)
    {
        _picture = index;
        _stage.ShowPicture(index);
        NameMoment();
    }

    private void OnRendering(object? sender, object args)
    {
        var now = ((RenderingEventArgs)args).RenderingTime;
        var elapsed = now - (_seen ?? now);
        if (_model is { } model)
        {
            _seen = now;
            _stage.View = _stage.View with { Time = Ps2IconMotion.Advance(model.Animation, _stage.View.Time, elapsed) };
            NameMoment();
        }
        else if (_seen is null || elapsed >= PictureTime)
        {
            if (_seen is not null)
            {
                ShowPicture((_picture + 1) % _pictures.Count);
            }

            _seen = now;
        }
    }

    private void NamePlay() => _localization.BindShared(_play, ContentControl.ContentProperty, _playing ? "SaveIcon.Pause" : "SaveIcon.Play");

    private void NameMoment()
    {
        var text = _model is { } model
            ? _localization.SharedFormat("SaveIcon.Frame", (int)_stage.View.Time + 1, model.Animation.Length)
            : _localization.SharedFormat("SaveIcon.Picture", _picture + 1, _pictures.Count);
        _localization.Bind(_moment, TextBlock.TextProperty, text);
    }

    // The facts stand beside the icon, or below it where there is no room.
    private void Arrange(bool wide)
    {
        _layout.ColumnSpacing = wide ? 16 : 0;
        _facts.Margin = new Thickness(0, wide ? 0 : WorkspaceMetrics.Inset, 0, 0);
        Grid.SetRow(_facts, wide ? 0 : 1);
        Grid.SetColumn(_facts, wide ? 1 : 0);
        Grid.SetColumnSpan(_facts, wide ? 1 : 2);
        Grid.SetColumnSpan(_stage, wide ? 1 : 2);
        Grid.SetRow(_commands, 2);
    }

    private Button Arrow(string glyph, string key, string id)
    {
        var button = new Button
        {
            Content = new FontIcon { Glyph = glyph, FontSize = 12 },
            Style = (Style)Application.Current.Resources["WorkspaceIconButtonStyle"]
        };
        _localization.BindShared(button, AutomationProperties.NameProperty, key);
        _localization.BindShared(button, ToolTipService.ToolTipProperty, key);
        AutomationProperties.SetAutomationId(button, id);
        return button;
    }
}
