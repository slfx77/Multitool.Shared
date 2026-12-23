// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Styles;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>One pane of a workspace page: a bar with a title or tabs, the content, and an optional footer.</summary>
/// <remarks>A foldable side pane keeps its content while only its fold button stays on screen.</remarks>
public sealed partial class WorkspacePane : UserControl
{
    private readonly Grid _root = new();
    private readonly Grid _bar = new();
    private readonly ContentPresenter _header = new()
    {
        HorizontalContentAlignment = HorizontalAlignment.Stretch,
        VerticalContentAlignment = VerticalAlignment.Stretch
    };
    private readonly ContentPresenter _body = new()
    {
        HorizontalContentAlignment = HorizontalAlignment.Stretch,
        VerticalContentAlignment = VerticalAlignment.Stretch
    };
    private readonly ContentPresenter _footer = new()
    {
        HorizontalContentAlignment = HorizontalAlignment.Stretch,
        Visibility = Visibility.Collapsed
    };
    private readonly Button _fold = new() { Visibility = Visibility.Collapsed };
    private readonly FontIcon _arrow = new() { FontSize = 12 };
    private readonly ToolTip _tip = new();
    private bool _foldsRight;
    private bool _open = true;
    private Action? _nameFold;

    /// <summary>Creates a pane whose bar lines up with every other pane's bar.</summary>
    public WorkspacePane()
    {
        var resources = Application.Current.Resources;
        var root = _root;
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition());
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.Style = (Style)resources["WorkspacePaneStyle"];
        _bar.Style = (Style)resources["WorkspaceBarStyle"];
        _bar.ColumnDefinitions.Add(new ColumnDefinition());
        _bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _fold.Style = (Style)resources["WorkspaceFoldButtonStyle"];
        _fold.Content = _arrow;
        _fold.Click += (_, _) => IsOpen = !IsOpen;
        ToolTipService.SetToolTip(_fold, _tip);
        Grid.SetColumn(_fold, 1);
        _bar.Children.Add(_header);
        _bar.Children.Add(_fold);
        _bar.Visibility = Visibility.Collapsed;
        Grid.SetRow(_body, 1);
        _footer.Style = (Style)resources["WorkspaceFooterStyle"];
        Grid.SetRow(_footer, 2);
        root.Children.Add(_bar);
        root.Children.Add(_body);
        root.Children.Add(_footer);
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        Content = root;
    }

    /// <summary>A title, tabs or commands for the bar. Without one the pane has no bar.</summary>
    public object? Header
    {
        get => _header.Content;
        set
        {
            _header.Content = value;
            _bar.Visibility = value is null && !CanFold ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    /// <summary>The pane's retained content.</summary>
    public object? Body
    {
        get => _body.Content;
        set => _body.Content = value;
    }

    /// <summary>An optional line of counts or commands below the content.</summary>
    public object? Footer
    {
        get => _footer.Content;
        set
        {
            _footer.Content = value;
            _footer.Visibility = value is null || !_open ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    /// <summary>Whether the pane has a fold button.</summary>
    public bool CanFold { get; private set; }

    /// <summary>Whether the content is on screen. A folded pane keeps its content, selection and scroll position.</summary>
    public bool IsOpen
    {
        get => _open;
        set
        {
            if (_open == value || (!value && !CanFold))
            {
                return;
            }
            _open = value;
            Show();
            OpenChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Raised after the pane opened or folded.</summary>
    public event EventHandler? OpenChanged;

    /// <summary>Adds the fold button of a side pane.</summary>
    /// <param name="localization">The window's display language.</param>
    /// <param name="name">Reads the pane's name for the button's accessible name and hover text.</param>
    /// <param name="automationId">The button's stable automation identity.</param>
    /// <param name="foldsRight">True for the pane at the right edge.</param>
    public void EnableFold(LocalizationController localization, Func<IStringCatalog, string> name, string automationId,
        bool foldsRight)
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentNullException.ThrowIfNull(name);
        CanFold = true;
        _foldsRight = foldsRight;
        _fold.Visibility = Visibility.Visible;
        _bar.Visibility = Visibility.Visible;
        AutomationProperties.SetAutomationId(_fold, automationId);
        string Render(IStringCatalog catalog) => SharedStrings
            .Create(catalog.Culture, localization.Language.IsPseudoLocalized)
            .Format(_open ? "Layout.Panel.Collapse" : "Layout.Panel.Expand", name(catalog));
        void Name()
        {
            localization.Bind(_fold, AutomationProperties.NameProperty, Render);
            localization.Bind(_tip, ContentControl.ContentProperty, Render);
        }
        Name();
        _nameFold = Name;
        OpenChanged += (_, _) => Name();
        Show();
    }

    /// <summary>The fold button, for a host that keeps automation identities of its own on it.</summary>
    internal Button FoldButton => _fold;

    /// <summary>Reads the pane's name again for the fold button, after the name it reads has changed.</summary>
    internal void RenameFold() => _nameFold?.Invoke();

    /// <summary>Lets the page hide the whole pane with a command of its own, instead of folding it to its edge.</summary>
    public void EnableHide()
    {
        CanFold = true;
        FoldedWidth = 0;
    }

    /// <summary>What stays on screen of a folded pane.</summary>
    internal double FoldedWidth { get; private set; } = WorkspaceMetrics.FoldedWidth;

    /// <summary>A bar title in the workspace's one title size.</summary>
    public static TextBlock Title(string text) => new()
    {
        Text = text,
        Style = (Style)Application.Current.Resources["WorkspaceTitleStyle"]
    };

    /// <summary>Gives the pane the darker look of the middle column, with its bars as bright as a neighbor's.</summary>
    internal void UseCanvas()
    {
        var resources = Application.Current.Resources;
        _root.Style = (Style)resources["WorkspaceCanvasStyle"];
        _bar.Paint(Panel.BackgroundProperty, "ExplorePaneBrush");
    }

    private void Show()
    {
        _header.Visibility = _body.Visibility = _open ? Visibility.Visible : Visibility.Collapsed;
        _footer.Visibility = _open && _footer.Content is not null ? Visibility.Visible : Visibility.Collapsed;
        _arrow.Glyph = _open == _foldsRight ? "\uE76C" : "\uE76B";
    }
}
