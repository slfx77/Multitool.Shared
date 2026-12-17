// SPDX-License-Identifier: 0BSD

using System.Xml.Linq;
using Slfx77.Multitool.WinUI.Documents.Hex;
using Xunit;

namespace Slfx77.Multitool.WinUI.Tests;

/// <summary>
///     Pins how the hex view fits a 288 DIP pane (BMT review update 141's HEX-3: the view adapts, since BMT's preview
///     column is the user's to size), read as text from the Documents/Hex sources and the style dictionary embedded
///     into this assembly: the bytes column's floor, the minimap's and the offset box's widths come from HexNarrowFit,
///     a minimap width the user drags is kept, and the position line wraps. The parts need a XAML host to run; the
///     widths are pinned by HexNarrowFitTests.
/// </summary>
/// <remarks>
///     Comment lines are dropped before a check. Every check has its own near miss: one source changed in one place,
///     which must give exactly that check's failure and no other.
/// </remarks>
public sealed class HexNarrowFitSourceContractTests
{
    private const string SourcePrefix = "HexSource.";
    private const string StylesResource = "HexViewStyles.xaml";
    private const string Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private const string Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";
    private const string View = "HexView.cs";
    private const string Toolbar = "HexToolbar.cs";

    /// <summary>The checked sources.</summary>
    private static readonly string[] Files = [View, Toolbar];

    /// <summary>
    ///     Each check's near miss: the source, the text changed, what it becomes, and the one failure it must give.
    /// </summary>
    public static TheoryData<string, string, string, string> NearMisses => new()
    {
        {
            View, "MinWidth = HexNarrowFit.MainMinimum", "MinWidth = 240",
            "HexView.cs does not give the bytes column HexNarrowFit's floor"
        },
        {
            View, "body.ColumnDefinitions.Add(_minimapColumn);",
            "body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120), MinWidth = 100 });",
            "HexView.cs does not add its fitted minimap column"
        },
        {
            View, "SizeChanged += (_, e) => FitMinimapColumn(e.NewSize.Width);", string.Empty,
            "HexView.cs does not fit the minimap when its width changes"
        },
        {
            View, "var width = HexNarrowFit.MinimapWidthFor(viewWidth, _document);", "var width = HexNarrowFit.MinimapDefault;",
            "HexView.cs does not take the minimap's width from HexNarrowFit"
        },
        {
            View, "_minimapDragged = true;", string.Empty,
            "HexView.cs does not keep a minimap width the user dragged"
        },
        {
            Toolbar, "\n            SizeChanged += (_, _) => FitOffsetBox();", "\n",
            "HexToolbar.cs does not fit the offset box when its or Go's width changes"
        },
        {
            Toolbar, "_go.SizeChanged += (_, _) => FitOffsetBox();", string.Empty,
            "HexToolbar.cs does not fit the offset box when its or Go's width changes"
        },
        {
            Toolbar, "HexNarrowFit.OffsetBoxWidthFor(ActualWidth, _go.ActualWidth, PairSpacing)",
            "HexNarrowFit.OffsetBoxDefault",
            "HexToolbar.cs does not take the offset box's width from HexNarrowFit"
        }
    };

    /// <summary>Catches any check failing on the sources and the style dictionary as they are.</summary>
    [Fact]
    public void TheSourcesPassEveryCheck()
    {
        Assert.Empty(Failures(Sources()));
        Assert.Equal("Wrap", PositionWrapping(Styles()));
    }

    /// <summary>
    ///     Proves each check: its near miss gives that check's failure and no other. The checks catch the old 240 floor
    ///     (the body would pass a 288 pane), a fixed minimap column, a minimap that never narrows or that undoes the
    ///     user's drag, and an offset box that stays 240 beside Go (290 in a 288 toolbar).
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
    ///     Catches a position line that is cut in a narrow pane instead of wrapping. Near miss: the old NoWrap setter.
    /// </summary>
    [Fact]
    public void ThePositionLineWraps()
    {
        var styles = Styles();
        PositionStyle(styles).Elements(XName.Get("Setter", Presentation))
            .Single(static setter => (string?)setter.Attribute("Property") == "TextWrapping")
            .SetAttributeValue("Value", "NoWrap");

        Assert.Equal("NoWrap", PositionWrapping(styles));
    }

    /// <summary>Every check over the sources, in the order the near misses list them.</summary>
    private static List<string> Failures(Dictionary<string, string> sources)
    {
        var view = sources[View];
        var toolbar = sources[Toolbar];
        var failures = new List<string>();
        Require(failures, view.Contains("MinWidth = HexNarrowFit.MainMinimum", StringComparison.Ordinal) &&
            !view.Contains("MinWidth = 240", StringComparison.Ordinal),
            "HexView.cs does not give the bytes column HexNarrowFit's floor");
        Require(failures, view.Contains("body.ColumnDefinitions.Add(_minimapColumn);", StringComparison.Ordinal),
            "HexView.cs does not add its fitted minimap column");
        Require(failures,
            view.Contains("SizeChanged += (_, e) => FitMinimapColumn(e.NewSize.Width);", StringComparison.Ordinal),
            "HexView.cs does not fit the minimap when its width changes");
        Require(failures,
            view.Contains("var width = HexNarrowFit.MinimapWidthFor(viewWidth, _document);", StringComparison.Ordinal),
            "HexView.cs does not take the minimap's width from HexNarrowFit");
        Require(failures, view.Contains("_minimapDragged = true;", StringComparison.Ordinal),
            "HexView.cs does not keep a minimap width the user dragged");
        Require(failures, HasOwnSizeChanged(toolbar) &&
            toolbar.Contains("_go.SizeChanged += (_, _) => FitOffsetBox();", StringComparison.Ordinal),
            "HexToolbar.cs does not fit the offset box when its or Go's width changes");
        Require(failures, toolbar.Contains("HexNarrowFit.OffsetBoxWidthFor(ActualWidth, _go.ActualWidth, PairSpacing)",
                StringComparison.Ordinal),
            "HexToolbar.cs does not take the offset box's width from HexNarrowFit");
        return failures;
    }

    /// <summary>Whether the toolbar handles its own SizeChanged (Go's line ends in the same text).</summary>
    private static bool HasOwnSizeChanged(string toolbar) =>
        toolbar.Split('\n').Any(static line =>
            string.Equals(line.Trim(), "SizeChanged += (_, _) => FitOffsetBox();", StringComparison.Ordinal));

    private static void Require(List<string> failures, bool holds, string failure)
    {
        if (!holds)
        {
            failures.Add(failure);
        }
    }

    /// <summary>The position line style's TextWrapping value.</summary>
    private static string? PositionWrapping(XDocument styles) =>
        (string?)PositionStyle(styles).Elements(XName.Get("Setter", Presentation))
            .Single(static setter => (string?)setter.Attribute("Property") == "TextWrapping")
            .Attribute("Value");

    private static XElement PositionStyle(XDocument styles) =>
        styles.Root!.Elements(XName.Get("Style", Presentation))
            .Single(static style =>
                (string?)style.Attribute(XName.Get("Key", Xaml)) == HexViewThemeRules.PositionTextStyleKey);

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
        typeof(HexNarrowFitSourceContractTests).Assembly.GetManifestResourceStream(resource) ??
        throw new InvalidOperationException(resource + " is not embedded.");
}
