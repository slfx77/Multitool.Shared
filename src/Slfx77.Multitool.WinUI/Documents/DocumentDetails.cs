// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Code;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Code;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Styles;
using Slfx77.Multitool.WinUI.Workspaces;

namespace Slfx77.Multitool.WinUI.Documents;

/// <summary>
///     A structured document in a side panel: its title, then its links, facts and sections on the panel's grid, with
///     text in a code block.
/// </summary>
/// <remarks>It draws every row at once. A document of many thousand rows belongs in <see cref="StructuredDetailsView" />.</remarks>
public sealed partial class DocumentDetails : UserControl
{
    private const double LabelWidth = 112;
    private const double Indent = 12;
    private const double CodeHeight = 480;
    private readonly LocalizationController _localization;
    private readonly StackPanel _page = new();
    private readonly ScrollViewer _scroll;

    /// <summary>Creates an empty panel.</summary>
    /// <param name="localization">The window's display language, which also names the document's own keys.</param>
    public DocumentDetails(LocalizationController localization)
    {
        ArgumentNullException.ThrowIfNull(localization);
        _localization = localization;
        _scroll = new ScrollViewer { Content = _page, HorizontalScrollMode = ScrollMode.Disabled, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        Content = _scroll;
    }

    /// <summary>The language of the document's text.</summary>
    public CodeLanguage TextLanguage { get; set; }

    /// <summary>Whether the title and caption head the panel; off where the page already names what is shown.</summary>
    public bool ShowsHeading { get; set; } = true;

    /// <summary>Raised with the place a link leads to.</summary>
    public event EventHandler<InspectionTarget>? LinkInvoked;

    /// <summary>The application's own sections under the document, such as a line's voice file.</summary>
    public IReadOnlyList<UIElement> Below
    {
        get;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            foreach (var section in field)
            {
                _page.Children.Remove(section);
            }
            field = value;
            foreach (var section in value)
            {
                _page.Children.Add(section);
            }
        }
    } = [];

    /// <summary>Shows a document, or nothing. It takes away what was <see cref="Below" /> the last one.</summary>
    /// <param name="document">The document.</param>
    public void Show(StructuredDocument? document)
    {
        Below = [];
        _page.Children.Clear();
        _scroll.ChangeView(null, 0, null, disableAnimation: true);
        if (document is null)
        {
            return;
        }
        var resources = Application.Current.Resources;
        if (ShowsHeading)
        {
            var title = Text(document.Title, "BodyStrongTextBlockStyle");
            (title.FontSize, title.LineHeight) = (16, 24);
            AutomationProperties.SetHeadingLevel(title, AutomationHeadingLevel.Level2);
            var head = new StackPanel { Spacing = 2, Padding = new Thickness(WorkspaceMetrics.Inset), Children = { title } };
            if (document.Caption is { } caption)
            {
                head.Children.Add(Text(caption, "ExploreMetadataStyle"));
            }
            _page.Children.Add(head);
        }
        Add("StructuredDetails.Links", Links(document.Links));
        Add("StructuredDetails.Incoming", Links(document.Incoming));
        Add("StructuredDetails.Properties", Rows([.. document.Facts, .. document.Properties]));
        foreach (var section in document.Sections)
        {
            var rows = Rows(section.Properties);
            if (section.Lines.Count > 0)
            {
                rows ??= new StackPanel();
                rows.Children.Add(Code(string.Join('\n', section.Lines.Select(line => line.Resolve(_localization.Language.Catalog)))));
            }
            if (rows is not null)
            {
                _page.Children.Add(new PanelSection(section.Title.Resolve(_localization.Language.Catalog), folds: true, open: true, rows));
            }
        }
        if (document.Text is { } text)
        {
            Add("StructuredDetails.Text", Code(text.Resolve(_localization.Language.Catalog)));
        }
        if (document.Note is { } note)
        {
            _page.Children.Add(PanelSection.Untitled(Text(note, "ExploreMetadataStyle")));
        }

        void Add(string key, FrameworkElement? content)
        {
            if (content is not null)
            {
                _page.Children.Add(new PanelSection(_localization.Shared(key)(_localization.Language.Catalog), folds: true, open: true, content));
            }
        }
    }

    private TextBlock Text(DocumentText text, string style)
    {
        var block = new TextBlock { Style = (Style)Application.Current.Resources[style], TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true };
        _localization.Bind(block, TextBlock.TextProperty, text.Resolve);
        return block;
    }

    private StackPanel? Rows(IReadOnlyList<DocumentProperty> properties)
    {
        if (properties.Count == 0)
        {
            return null;
        }
        var rows = new StackPanel();
        foreach (var property in properties)
        {
            Add(property, 0);
        }
        return rows;

        void Add(DocumentProperty property, int depth)
        {
            var value = Text(property.Value, "ExplorePropertyValueStyle");
            rows.Children.Add(new ExplorePropertyRow(string.Empty, value) { LabelWidth = LabelWidth - depth * Indent, Margin = new Thickness(depth * Indent, 0, 0, 0) }
                .Follow(_localization, property.Name.Resolve));
            foreach (var child in property.Children)
            {
                Add(child, depth + 1);
            }
        }
    }

    private ResponsiveCommandPanel? Links(IReadOnlyList<DocumentReference> references)
    {
        if (references.Count == 0)
        {
            return null;
        }
        var links = new ResponsiveCommandPanel { Gap = WorkspaceMetrics.Gap };
        foreach (var reference in references)
        {
            if (reference.Target is not { } target)
            {
                links.Children.Add(Text(reference.Label, "BodyTextBlockStyle"));
                continue;
            }
            var link = new HyperlinkButton { Style = (Style)Application.Current.Resources["WorkspaceLinkStyle"], Margin = new Thickness(0, 0, WorkspaceMetrics.Gap, 0) };
            _localization.Bind(link, ContentControl.ContentProperty, reference.Label.Resolve);
            link.Click += (_, _) => LinkInvoked?.Invoke(this, target);
            links.Children.Add(link);
        }
        return links;
    }

    private Border Code(string text)
    {
        var view = new CodeView { MaxHeight = CodeHeight };
        view.Show(text.TrimEnd(), TextLanguage);
        return new Border { Child = view, Padding = new Thickness(WorkspaceMetrics.Inset, 8, 4, 8), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4) }
            .Paint(Border.BorderBrushProperty, "ExploreDividerBrush").Paint(Border.BackgroundProperty, "ExploreHeaderBrush");
    }
}
