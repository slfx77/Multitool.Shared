// SPDX-License-Identifier: 0BSD

using System.Text.RegularExpressions;
using Xunit;

namespace Slfx77.Multitool.WinUI.Tests;

/// <summary>
///     Pins how the world viewer stands on every application's Maps page, read as text from the sources embedded into
///     this assembly (never compiled here): the host composes Shared's <c>MapWorkspace</c> instead of columns of its own,
///     starts with the column sizes the gallery's AMT Maps page draws, keeps the side panel's pages in the common order
///     with the two new slots appended to its own enumeration, keeps the automation ids the World tab's checks use, sets
///     no second inset around its Settings and Export pages, and adds no partial type.
/// </summary>
/// <remarks>
///     Comments are removed before each check, so prose never trips one. Near misses: a host that builds a SelectorBar
///     or GridSplitter again, gallery sizes changed on one side only, a slot inserted before Export (stored values move),
///     a dropped Collapse or Expand id.
/// </remarks>
public sealed class WorldViewerFrameSourceContractTests
{
    private const string SourcePrefix = "WorldSource.";

    private static readonly TimeSpan MatchTimeout = TimeSpan.FromSeconds(2);

    private static readonly Regex LineComment = new(@"(?<!:)//.*$", RegexOptions.Multiline | RegexOptions.CultureInvariant,
        MatchTimeout);

    private static readonly Regex Partial = new(@"\bpartial\b", RegexOptions.CultureInvariant, MatchTimeout);

    private static readonly string[] PageOrder = ["Settings", "Filters", "Performance", "Inspection", "Export"];

    private static readonly string[] SlotOrder = ["Settings", "Inspection", "Export", "Filters", "Performance"];

    private static readonly string[] SampleMembers = ["A", "B"];

    /// <summary>The arguments of the column sizes a source states, such as <c>List: 234, Main: 573</c>.</summary>
    private static readonly Regex Sizes = new(@"(?:new WorkspaceColumnSizes|DefaultSizes\s*=\s*new)\((?<arguments>[^)]*)\)",
        RegexOptions.CultureInvariant, MatchTimeout);

    /// <summary>The host builds Shared's Maps page and none of the columns, tabs or fold strip it drew itself.</summary>
    [Fact]
    public void TheHostComposesTheSharedMapsPage()
    {
        var host = Code("WorldViewerHost.cs");
        var frame = Code("WorldViewerFrame.cs");

        Assert.Contains("new MapWorkspace(", frame, StringComparison.Ordinal);
        Assert.Contains("new WorldViewerFrame(", host, StringComparison.Ordinal);
        foreach (var own in new[] { "new SelectorBar", "GridSplitter", "PanelWidthClamp", "PanelCollapseController", "ColumnDefinition" })
        {
            Assert.DoesNotContain(own, host, StringComparison.Ordinal);
        }
    }

    /// <summary>The page starts with the widths of the gallery's AMT Maps page.</summary>
    [Fact]
    public void TheColumnsStartAtTheGallerysWidths()
    {
        var gallery = Arguments(Code("WorkspaceAweMaps.cs"));
        var frame = Arguments(Code("WorldViewerFrame.cs"));

        Assert.Equal(gallery, frame);
        Assert.Contains("List: 234", frame, StringComparison.Ordinal);
    }

    /// <summary>The panel's pages keep the common order, and the host's slots keep their stored values.</summary>
    [Fact]
    public void ThePagesKeepTheCommonOrderAndTheSlotsTheirValues()
    {
        string[] pages = Members(Code("MapWorkspace.cs"), "MapPanelPage");
        string[] slots = Members(Code("WorldViewerPanelSlot.cs"), "WorldViewerPanelSlot");

        Assert.Equal(PageOrder, pages);
        Assert.Equal(SlotOrder, slots);
        Assert.Equal(pages.Order(StringComparer.Ordinal).ToArray(), slots.Order(StringComparer.Ordinal).ToArray());
    }

    /// <summary>Every automation id the World tab's checks and the gallery's capture use is still set.</summary>
    [Fact]
    public void TheIdsTheChecksUseStay()
    {
        var code = Code("WorldViewerHost.cs") + Code("WorldViewerFrame.cs") + Code("WorldCatalogPane.cs");

        foreach (var id in new[]
                 {
                     "World.Host", "World.Status", "World.Loading", "World.Map", "World.Scene", "World.Empty",
                     "World.Viewer", "World.CatalogSplitter", "World.PanelSplitter", "World.InspectorPanel",
                     "World.InspectorPanel.Collapse", "World.InspectorPanel.Expand", "World.Panel.Content",
                     "World.Catalog.Search", "World.Catalog.Tree", "World.Catalog.Count"
                 })
        {
            Assert.Contains("\"" + id + "\"", code, StringComparison.Ordinal);
        }

        // The page names its tabs under this prefix: World.Panel.Settings, World.Panel.Inspection, World.Panel.Export.
        Assert.Contains("AutomationPrefix = \"World\"", code, StringComparison.Ordinal);
    }

    /// <summary>Settings and Export sit on the panel's own inset; Inspection fills the panel as before.</summary>
    [Fact]
    public void ThePagesHaveNoSecondInset()
    {
        var host = Code("WorldViewerHost.cs");
        var frame = Code("WorldViewerFrame.cs");

        Assert.DoesNotContain("Padding = new Thickness(WorkspaceMetrics.Inset)", host, StringComparison.Ordinal);
        Assert.DoesNotContain("new ScrollViewer", host, StringComparison.Ordinal);
        Assert.Contains("FilledPages = [MapPanelPage.Inspection]", frame, StringComparison.Ordinal);
    }

    /// <summary>The frame's collaborators are whole classes.</summary>
    [Fact]
    public void TheCollaboratorsAreNotPartial()
    {
        Assert.DoesNotMatch(Partial, Code("WorldViewerFrame.cs"));
        Assert.DoesNotMatch(Partial, Code("WorldPanelPage.cs"));
    }

    /// <summary>The scans see what they look for.</summary>
    [Fact]
    public void TheScansSeeWhatTheyLookFor()
    {
        Assert.Equal(SampleMembers, Members(LineComment.Replace("public enum E\n{\n    /// <summary>a</summary>\n    A,\n\n    B\n}", string.Empty), "E"));
        Assert.Equal("List: 1, Panel: 2", Arguments("x = new WorkspaceColumnSizes(List: 1, Panel: 2);"));
        Assert.Equal("code", LineComment.Replace("code// note", string.Empty));
        Assert.Matches(Partial, "sealed partial class");
    }

    /// <summary>A source's members of an enumeration, in order.</summary>
    private static string[] Members(string code, string name)
    {
        var start = code.IndexOf("enum " + name, StringComparison.Ordinal);
        Assert.True(start >= 0, name + " is not declared.");
        var open = code.IndexOf('{', start);
        var close = code.IndexOf('}', open);
        return
        [
            .. code[(open + 1)..close].Split(',')
                .Select(static member => member.Trim())
                .Where(static member => member.Length > 0)
        ];
    }

    /// <summary>The arguments of the one column size a source states, spaces normalized.</summary>
    private static string Arguments(string code)
    {
        var match = Assert.Single(Sizes.Matches(code));
        return Regex.Replace(match.Groups["arguments"].Value.Trim(), @"\s+", " ", RegexOptions.CultureInvariant,
            MatchTimeout);
    }

    /// <summary>An embedded source without its comments.</summary>
    private static string Code(string file)
    {
        using var stream = typeof(WorldViewerFrameSourceContractTests).Assembly.GetManifestResourceStream(SourcePrefix + file) ??
                           throw new InvalidOperationException(file + " is not embedded.");
        using var reader = new StreamReader(stream);
        return LineComment.Replace(reader.ReadToEnd(), string.Empty);
    }
}
