// SPDX-License-Identifier: 0BSD

using System.Xml.Linq;
using Slfx77.Multitool.WinUI.Documents.Hex;
using Xunit;

namespace Slfx77.Multitool.WinUI.Tests;

/// <summary>
///     Pins how the hex view scrolls its columns sideways in a narrow pane (BMT review update 141, "Scroll sideways":
///     both columns keep their full width and a scroll bar appears under them; the search row keeps Search and the
///     count in view), read as text from the Documents/Hex sources and the style dictionary embedded into this
///     assembly. The parts need a XAML host to run; their arithmetic is pinned by HexSideScrollTests and
///     HexSearchRowFlowTests.
/// </summary>
/// <remarks>
///     Comment lines are dropped before a check, so prose that names a ScrollViewer or an old call never trips one.
///     Every check runs over the whole set of sources, and every check has its own near miss: one source changed in
///     one place, which must give exactly that check's failure and no other, proving the check sees what it looks for.
/// </remarks>
public sealed class HexSideScrollSourceContractTests
{
    private const string SourcePrefix = "HexSource.";
    private const string StylesResource = "HexViewStyles.xaml";
    private const string Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private const string Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";
    private const string View = "HexView.cs";
    private const string Rows = "HexRowsPresenter.cs";
    private const string Viewport = "HexColumnsViewport.cs";
    private const string Slider = "HexSideScrollBar.cs";
    private const string Panel = "HexSearchPanel.cs";
    private const string SearchRow = "HexSearchRow.cs";

    /// <summary>The checked sources.</summary>
    private static readonly string[] Files = [View, Rows, Viewport, Slider, Panel, SearchRow];

    /// <summary>The sources of the rows area, where a ScrollViewer must not hold the columns.</summary>
    private static readonly string[] ScrollerFiles = [Rows, Viewport, Slider];

    /// <summary>
    ///     Each check's near miss: the source, the text changed, what it becomes, and the one failure it must give.
    /// </summary>
    public static TheoryData<string, string, string, string> NearMisses => new()
    {
        {
            View, "Place(bytes, _rows, 0, 0);", "Place(bytes, _rows, 1, 0);",
            "The rows area is not the first cell of the bytes grid"
        },
        {
            View, "Place(bytes, _search, 1, 0, 2);", string.Empty,
            "The search bar is not a row of the bytes grid outside the rows area"
        },
        {
            View, "Place(bytes, _position, 2, 0, 2);", string.Empty,
            "The position line is not a row of the bytes grid outside the rows area"
        },
        {
            Rows, "_viewport = new HexColumnsViewport(_columns);", "_viewport = new HexColumnsViewport(new Grid());",
            "HexRowsPresenter.cs does not show its columns through a HexColumnsViewport"
        },
        {
            Rows, "Grid.SetRow(_sideScroll, 1);", string.Empty,
            "HexRowsPresenter.cs does not put the slider in the row under the columns"
        },
        {
            Rows, "_sideScroll.Initialize(localization, automationPrefix);", string.Empty,
            "HexRowsPresenter.cs does not name the slider"
        },
        {
            Viewport, "internal sealed class HexColumnsViewport : Panel",
            "internal sealed class HexColumnsViewport : ScrollViewer",
            "HexColumnsViewport.cs puts the columns in a ScrollViewer"
        },
        {
            Rows, "_viewport.SizeChanged += OnViewportSizeChanged;", "SizeChanged += OnViewportSizeChanged;",
            "HexRowsPresenter.cs does not count rows when the viewport's height changes"
        },
        {
            Rows, "HexNavigator.VisibleRowsFor(args.NewSize.Height,",
            "HexNavigator.VisibleRowsFor(ActualHeight - (2 * Inset),",
            "HexRowsPresenter.cs counts rows in a height other than the viewport's"
        },
        {
            Viewport, "new Size(double.PositiveInfinity, availableSize.Height)", "availableSize",
            "HexColumnsViewport.cs does not measure the columns at their full width"
        },
        {
            Viewport, "Children[0].Arrange(new Rect(-_offset, 0,", "Children[0].Arrange(new Rect(0, 0,",
            "HexColumnsViewport.cs does not place the columns at their full width moved by the offset"
        },
        {
            Viewport, "Clip = _clip;", string.Empty,
            "HexColumnsViewport.cs does not clip the columns to the pane"
        },
        {
            View, "_rows.AddHandler(PointerWheelChangedEvent, new PointerEventHandler(OnRowsWheel), true);",
            string.Empty, "HexView.cs does not read the wheel over the rows area"
        },
        {
            View, "_rows.ScrollSideways(properties.MouseWheelDelta)", "false",
            "HexView.cs does not move the columns for a horizontal wheel"
        },
        {
            View, "_navigator.Wheel(properties.MouseWheelDelta", "_navigator.ScrollTo(properties.MouseWheelDelta",
            "HexView.cs does not turn rows for the vertical wheel"
        },
        {
            Slider, "Visibility = Visibility.Collapsed;", "Visibility = Visibility.Visible;",
            "HexSideScrollBar.cs does not start collapsed, so a wide pane would show it"
        },
        {
            Slider, "Visibility = _maximum > 0 ? Visibility.Visible : Visibility.Collapsed;",
            "Visibility = Visibility.Visible;",
            "HexSideScrollBar.cs does not show the slider only while the columns overflow"
        },
        {
            Rows, "_viewport.ExtentChanged += (_, _) => ShowSideScroll();", string.Empty,
            "HexRowsPresenter.cs does not update the slider when the columns' or the pane's width changes"
        },
        {
            Rows, "_sideScroll.SetRange(_viewport.MaximumOffset, _viewport.ViewportWidth);",
            "_sideScroll.SetRange(0, _viewport.ViewportWidth);",
            "HexRowsPresenter.cs does not give the slider the columns' overflow"
        },
        {
            View, "_rows.ShowBytes(offset, length);", string.Empty,
            "HexView.cs does not move the columns to a search match"
        },
        {
            View, "_rows.ShowBytes(offset, highlightLength);", string.Empty,
            "HexView.cs does not move the columns to an offset a host goes to"
        },
        {
            Rows, "_viewport.Offset = HexSideScroll.OffsetToShowBytes(", "_ = HexSideScroll.OffsetToShowBytes(",
            "HexRowsPresenter.cs does not move the columns to the bytes it is asked to show"
        },
        {
            Panel, "Child = new HexSearchRow(fieldBorder, _query, _run, _results, _cancel, options, _progress)",
            "Child = fieldBorder",
            "HexSearchPanel.cs does not lay its parts out with a HexSearchRow"
        },
        {
            SearchRow, "_query.Width = queryWidth;", string.Empty,
            "HexSearchRow.cs does not size the box and place the parts by HexSearchRowFlow"
        },
        {
            SearchRow, "if (!_query.Width.Equals(queryWidth))", "if (queryWidth > 0)",
            "HexSearchRow.cs sets the box's width on every measure, so the layout never settles"
        },
        {
            SearchRow, "HexSearchRowFlow.ProgressLeft(slots, options.Width)", "options.Width",
            "HexSearchRow.cs does not put the progress bar under the count, where BMT's bar had it"
        }
    };

    /// <summary>Catches any of the checks below failing on the sources as they are.</summary>
    [Fact]
    public void TheSourcesPassEveryCheck()
    {
        Assert.Empty(Failures(Sources()));
        Assert.Empty(StyleFailures(Styles()));
    }

    /// <summary>
    ///     Proves each check: its near miss gives that check's failure and no other. The checks catch the search bar or
    ///     the position line scrolling with the columns, a rows area without its viewport or the slider under it, a
    ///     ScrollViewer (it would take the vertical wheel the view turns into rows, and its overlay bar would cover the
    ///     last row), rows counted in more than the viewport's height, columns that shrink, stay put or draw past the
    ///     pane, a lost horizontal or vertical wheel, a slider that shows in a wide pane or hides in a narrow one, a
    ///     match left outside the pane, and a search bar that cuts Search or the count, never settles, or moves the
    ///     progress bar away from the count.
    /// </summary>
    [Theory]
    [MemberData(nameof(NearMisses))]
    public void EveryCheckCatchesItsNearMiss(string file, string find, string replace, string failure)
    {
        var sources = Sources();
        Assert.Contains(find, sources[file], StringComparison.Ordinal);
        sources[file] = sources[file].Replace(find, replace, StringComparison.Ordinal);

        Assert.Equal(failure, Assert.Single(Failures(sources)));
    }

    /// <summary>
    ///     Catches a style that sets the query box's width over the search row's. Near miss: BMT's Width setter back
    ///     in the style.
    /// </summary>
    [Fact]
    public void TheStyleLeavesTheQueryBoxWidthToTheSearchRow()
    {
        var styles = Styles();
        SearchBoxStyle(styles).Add(new XElement(XName.Get("Setter", Presentation), new XAttribute("Property", "Width"),
            new XAttribute("Value", "220")));

        Assert.Equal(HexViewThemeRules.SearchBoxStyleKey + " sets the query box's width",
            Assert.Single(StyleFailures(styles)));
    }

    /// <summary>Every check over the sources, in the order the near misses list them.</summary>
    private static List<string> Failures(IReadOnlyDictionary<string, string> sources)
    {
        var view = sources[View];
        var rows = sources[Rows];
        var viewport = sources[Viewport];
        var slider = sources[Slider];
        var failures = new List<string>();
        Require(failures, view.Contains("Place(bytes, _rows, 0, 0);", StringComparison.Ordinal),
            "The rows area is not the first cell of the bytes grid");
        Require(failures, view.Contains("Place(bytes, _search, 1, 0, 2);", StringComparison.Ordinal),
            "The search bar is not a row of the bytes grid outside the rows area");
        Require(failures, view.Contains("Place(bytes, _position, 2, 0, 2);", StringComparison.Ordinal),
            "The position line is not a row of the bytes grid outside the rows area");
        Require(failures, rows.Contains("_viewport = new HexColumnsViewport(_columns);", StringComparison.Ordinal),
            "HexRowsPresenter.cs does not show its columns through a HexColumnsViewport");
        Require(failures, rows.Contains("Grid.SetRow(_sideScroll, 1);", StringComparison.Ordinal),
            "HexRowsPresenter.cs does not put the slider in the row under the columns");
        Require(failures, rows.Contains("_sideScroll.Initialize(localization, automationPrefix);",
            StringComparison.Ordinal), "HexRowsPresenter.cs does not name the slider");
        foreach (var file in ScrollerFiles)
        {
            Require(failures, !sources[file].Contains("ScrollViewer", StringComparison.Ordinal),
                file + " puts the columns in a ScrollViewer");
        }

        Require(failures, rows.Contains("_viewport.SizeChanged += OnViewportSizeChanged;", StringComparison.Ordinal),
            "HexRowsPresenter.cs does not count rows when the viewport's height changes");
        Require(failures, rows.Contains("HexNavigator.VisibleRowsFor(args.NewSize.Height,", StringComparison.Ordinal) &&
            !rows.Contains("ActualHeight", StringComparison.Ordinal),
            "HexRowsPresenter.cs counts rows in a height other than the viewport's");
        ViewportFailures(failures, viewport);
        WheelFailures(failures, view);
        SliderFailures(failures, slider, rows);
        MatchFailures(failures, view, rows);
        SearchRowFailures(failures, sources[Panel], sources[SearchRow]);
        return failures;
    }

    /// <summary>A viewport that does not measure at full width, move by the offset and clip to the pane.</summary>
    private static void ViewportFailures(List<string> failures, string viewport)
    {
        Require(failures, viewport.Contains(
                "columns.Measure(new Size(double.PositiveInfinity, availableSize.Height));", StringComparison.Ordinal),
            "HexColumnsViewport.cs does not measure the columns at their full width");
        Require(failures, viewport.Contains(
                "Children[0].Arrange(new Rect(-_offset, 0, Math.Max(ExtentWidth, finalSize.Width), finalSize.Height));",
                StringComparison.Ordinal),
            "HexColumnsViewport.cs does not place the columns at their full width moved by the offset");
        Require(failures, viewport.Contains("Clip = _clip;", StringComparison.Ordinal) &&
            viewport.Contains("_clip.Rect = new Rect(0, 0, finalSize.Width, finalSize.Height);",
                StringComparison.Ordinal),
            "HexColumnsViewport.cs does not clip the columns to the pane");
    }

    /// <summary>A wheel handler that drops the horizontal wheel or stops turning rows.</summary>
    private static void WheelFailures(List<string> failures, string view)
    {
        Require(failures, view.Contains(
                "_rows.AddHandler(PointerWheelChangedEvent, new PointerEventHandler(OnRowsWheel), true);",
                StringComparison.Ordinal),
            "HexView.cs does not read the wheel over the rows area");
        var horizontal = view.IndexOf("if (properties.IsHorizontalMouseWheel)", StringComparison.Ordinal);
        var sideways = view.IndexOf("_rows.ScrollSideways(properties.MouseWheelDelta)", StringComparison.Ordinal);
        var rows = view.IndexOf("_navigator.Wheel(properties.MouseWheelDelta", StringComparison.Ordinal);
        Require(failures, horizontal >= 0 && sideways > horizontal && (rows < 0 || sideways < rows),
            "HexView.cs does not move the columns for a horizontal wheel");
        Require(failures, rows >= 0, "HexView.cs does not turn rows for the vertical wheel");
    }

    /// <summary>
    ///     A slider that does not start collapsed, does not show only while the columns overflow, or does not follow
    ///     the columns' and the pane's widths: a wide pane must look as before, and a narrow one must show it.
    /// </summary>
    private static void SliderFailures(List<string> failures, string slider, string rows)
    {
        Require(failures, Member(slider, "public HexSideScrollBar()")
                .Contains("Visibility = Visibility.Collapsed;", StringComparison.Ordinal),
            "HexSideScrollBar.cs does not start collapsed, so a wide pane would show it");
        Require(failures, Member(slider, "public void SetRange(")
                .Contains("Visibility = _maximum > 0 ? Visibility.Visible : Visibility.Collapsed;",
                    StringComparison.Ordinal),
            "HexSideScrollBar.cs does not show the slider only while the columns overflow");
        Require(failures, rows.Contains("_viewport.ExtentChanged += (_, _) => ShowSideScroll();",
                StringComparison.Ordinal),
            "HexRowsPresenter.cs does not update the slider when the columns' or the pane's width changes");
        Require(failures, Member(rows, "private void ShowSideScroll()")
                .Contains("_sideScroll.SetRange(_viewport.MaximumOffset, _viewport.ViewportWidth);",
                    StringComparison.Ordinal),
            "HexRowsPresenter.cs does not give the slider the columns' overflow");
    }

    /// <summary>A search match or a host's offset that does not move the columns to its bytes.</summary>
    private static void MatchFailures(List<string> failures, string view, string rows)
    {
        Require(failures, Member(view, "private void ShowMatch(")
                .Contains("_rows.ShowBytes(offset, length);", StringComparison.Ordinal),
            "HexView.cs does not move the columns to a search match");
        Require(failures, Member(view, "public void NavigateToOffset(")
                .Contains("_rows.ShowBytes(offset, highlightLength);", StringComparison.Ordinal),
            "HexView.cs does not move the columns to an offset a host goes to");
        var show = Member(rows, "public override void ShowBytes(");
        Require(failures, show.Contains("_viewport.Offset = HexSideScroll.OffsetToShowBytes(",
                StringComparison.Ordinal) &&
            show.Contains("_sideScroll.SetValue(_viewport.Offset);", StringComparison.Ordinal),
            "HexRowsPresenter.cs does not move the columns to the bytes it is asked to show");
    }

    /// <summary>
    ///     A search bar that does not size the query box and place its parts by the rule, sets the width on every
    ///     measure, or moves the progress bar away from the count.
    /// </summary>
    private static void SearchRowFailures(List<string> failures, string panel, string row)
    {
        Require(failures, panel.Contains(
                "Child = new HexSearchRow(fieldBorder, _query, _run, _results, _cancel, options, _progress)",
                StringComparison.Ordinal),
            "HexSearchPanel.cs does not lay its parts out with a HexSearchRow");
        Require(failures, row.Contains("HexSearchRowFlow.QueryWidthFor(", StringComparison.Ordinal) &&
            row.Contains("_query.Width = queryWidth;", StringComparison.Ordinal) &&
            row.Contains("HexSearchRowFlow.Arrange(_parts, finalSize.Width)", StringComparison.Ordinal),
            "HexSearchRow.cs does not size the box and place the parts by HexSearchRowFlow");
        Require(failures, row.Contains("if (!_query.Width.Equals(queryWidth))", StringComparison.Ordinal),
            "HexSearchRow.cs sets the box's width on every measure, so the layout never settles");
        Require(failures, Member(row, "protected override Size ArrangeOverride(")
                .Contains("HexSearchRowFlow.ProgressLeft(slots, options.Width)", StringComparison.Ordinal),
            "HexSearchRow.cs does not put the progress bar under the count, where BMT's bar had it");
    }

    /// <summary>A query box style that sets the box's width over the search row's.</summary>
    private static List<string> StyleFailures(XDocument styles) =>
        SearchBoxStyle(styles).Elements(XName.Get("Setter", Presentation))
            .Any(static setter => (string?)setter.Attribute("Property") == "Width")
            ? [HexViewThemeRules.SearchBoxStyleKey + " sets the query box's width"]
            : [];

    /// <summary>Adds a failure when a condition does not hold.</summary>
    private static void Require(List<string> failures, bool holds, string failure)
    {
        if (!holds)
        {
            failures.Add(failure);
        }
    }

    /// <summary>
    ///     A member's text from its signature to its closing brace at member indentation, or empty when it is missing.
    /// </summary>
    private static string Member(string code, string signature)
    {
        var start = code.IndexOf(signature, StringComparison.Ordinal);
        if (start < 0)
        {
            return string.Empty;
        }

        var end = code.IndexOf("\n    }", start, StringComparison.Ordinal);
        return end < 0 ? code[start..] : code[start..end];
    }

    /// <summary>The query box's style in the dictionary.</summary>
    private static XElement SearchBoxStyle(XDocument styles) =>
        styles.Root!.Elements(XName.Get("Style", Presentation))
            .Single(static style =>
                (string?)style.Attribute(XName.Get("Key", Xaml)) == HexViewThemeRules.SearchBoxStyleKey);

    /// <summary>The checked sources without their comment lines, by file name.</summary>
    private static Dictionary<string, string> Sources() => Files.ToDictionary(static file => file, Code);

    /// <summary>An embedded Documents/Hex source without its comment lines.</summary>
    /// <param name="file">The file name, such as "HexView.cs".</param>
    private static string Code(string file) =>
        string.Join('\n', Read(SourcePrefix + file).Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n')
            .Where(static line => !line.TrimStart().StartsWith("//", StringComparison.Ordinal)));

    /// <summary>The embedded style dictionary.</summary>
    private static XDocument Styles()
    {
        using var stream = Open(StylesResource);
        return XDocument.Load(stream);
    }

    /// <summary>An embedded resource's text.</summary>
    private static string Read(string resource)
    {
        using var stream = Open(resource);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    /// <summary>An embedded resource's stream.</summary>
    private static Stream Open(string resource) =>
        typeof(HexSideScrollSourceContractTests).Assembly.GetManifestResourceStream(resource) ??
        throw new InvalidOperationException(resource + " is not embedded.");
}
