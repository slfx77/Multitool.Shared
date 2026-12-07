// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see Settings/NOTICE.md in Core for source provenance.

using Slfx77.Multitool.Core.Settings;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>
///     Checks the asset browser's persisted three-column layout lifted from BMT: defaults, minima, clamping, the settings
///     round trip under a layout identifier, and the rule that only a dragged preview width is stored.
/// </summary>
public sealed class AssetPaneLayoutTests : IDisposable
{
    private const string Id = "Assets";

    private readonly string _directory =
        Path.Combine(Path.GetTempPath(), "multitool-asset-panes-" + Guid.NewGuid().ToString("N"));

    /// <summary>The unique workflow path used by one test instance.</summary>
    private string StoragePath => Path.Combine(_directory, "workflows.json");

    /// <summary>Removes only the unique directory owned by this test instance.</summary>
    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, true);
        }
    }

    /// <summary>
    ///     First launch shows a 280 DIP tree and a 420 DIP preview (the XAML width, replaced by the default once laid out),
    ///     both expanded and the preview width not chosen, over the documented minima.
    /// </summary>
    [Fact]
    public void DefaultIsTheDocumentedLayout()
    {
        Assert.Equal(new AssetPaneLayout(280, 420, false, false), AssetPaneLayout.Default);
        Assert.False(AssetPaneLayout.Default.PreviewWidthChosen);
        Assert.Equal(180, AssetPaneLayout.TreeMinWidth);
        Assert.Equal(240, AssetPaneLayout.GalleryMinWidth);
        Assert.Equal(320, AssetPaneLayout.PreviewMinWidth);
        Assert.Equal(36, AssetPaneLayout.StripWidth);
        Assert.Equal(4096, AssetPaneLayout.MaxWidth);
        Assert.Equal(280, AssetPaneLayout.DefaultTreeWidth);
        Assert.Equal(420, AssetPaneLayout.InitialPreviewWidth);
        Assert.Equal(8, AssetPaneLayout.ColumnGap);
        Assert.Equal(AssetPaneLayout.Default, AssetPaneLayout.Parse(new Dictionary<string, string>(), Id));
    }

    /// <summary>BMT's id names the five keys BMT already stores; another id names its own.</summary>
    [Fact]
    public void SettingKeysFollowTheLayoutId()
    {
        Assert.Equal("Browser.Assets.TreeWidth", AssetPaneLayout.SettingKey(Id, AssetPaneLayout.TreeWidthName));
        Assert.Equal("Browser.Assets.PreviewWidth", AssetPaneLayout.SettingKey(Id, AssetPaneLayout.PreviewWidthName));
        Assert.Equal("Browser.Assets.TreeCollapsed",
            AssetPaneLayout.SettingKey(Id, AssetPaneLayout.TreeCollapsedName));
        Assert.Equal("Browser.Assets.PreviewCollapsed",
            AssetPaneLayout.SettingKey(Id, AssetPaneLayout.PreviewCollapsedName));
        Assert.Equal("Browser.Assets.PreviewWidthChosen",
            AssetPaneLayout.SettingKey(Id, AssetPaneLayout.PreviewWidthChosenName));
        Assert.Equal("Browser.Files.Assets.TreeWidth",
            AssetPaneLayout.SettingKey("Files.Assets", AssetPaneLayout.TreeWidthName));
    }

    /// <summary>Localized or ambiguous names cannot become persisted keys, on any route in or out.</summary>
    /// <param name="layoutId">The rejected identifier.</param>
    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("Assets/Images")]
    [InlineData("Assets:Images")]
    [InlineData("Asset browser")]
    [InlineData("Bilderä")]
    public void InvalidLayoutIdsAreRejected(string layoutId)
    {
        Assert.False(AssetPaneLayout.IsValidLayoutId(layoutId));
        Assert.Throws<ArgumentException>(() => AssetPaneLayout.SettingKey(layoutId, AssetPaneLayout.TreeWidthName));
        Assert.Throws<ArgumentException>(() => AssetPaneLayout.Parse(new Dictionary<string, string>(), layoutId));
        Assert.Throws<ArgumentException>(() => AssetPaneLayout.Default.ToSettings(layoutId));
        Assert.True(AssetPaneLayout.IsValidLayoutId("Assets.Images-2_b"));
        Assert.False(AssetPaneLayout.IsValidLayoutId(null));
        Assert.False(AssetPaneLayout.IsValidLayoutId(new string('a', 129)));
    }

    /// <summary>
    ///     The default preview width is half of the three columns, rounded down, at least the preview minimum and at most
    ///     what leaves the gallery its minimum beside the tree and the two gaps; the preview minimum wins on a window too
    ///     narrow for both.
    /// </summary>
    /// <param name="columns">The three-column grid's width.</param>
    /// <param name="tree">The tree column's width.</param>
    /// <param name="expected">The default preview width.</param>
    [Theory]
    [InlineData(1200, 280, 600)]
    [InlineData(1201, 280, 600)]
    [InlineData(1672, 280, 836)]
    [InlineData(900, 280, 364)]
    [InlineData(900, 36, 450)]
    [InlineData(700, 280, 320)]
    public void DefaultPreviewWidthIsHalfOfTheColumnsWithinBothMinima(double columns, double tree, double expected)
    {
        Assert.Equal(expected, AssetPaneLayout.DefaultPreviewWidth(columns, tree));
    }

    /// <summary>A non-finite width is a programming error.</summary>
    [Fact]
    public void DefaultPreviewWidthRejectsNonFiniteWidths()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => AssetPaneLayout.DefaultPreviewWidth(double.NaN, 280));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            AssetPaneLayout.DefaultPreviewWidth(1200, double.PositiveInfinity));
    }

    /// <summary>
    ///     A width more than half a DIP from the one the layout applied is the user's drag; layout rounding is not, on
    ///     either side of the applied width.
    /// </summary>
    /// <param name="newWidth">The column's new width.</param>
    /// <param name="appliedWidth">The width the layout applied.</param>
    /// <param name="expected">Whether the new width is the user's.</param>
    [Theory]
    [InlineData(600.3, 600, false)]
    [InlineData(600, 600, false)]
    [InlineData(599.6, 600, false)]
    [InlineData(600.6, 600, true)]
    [InlineData(599.4, 600, true)]
    [InlineData(620, 600, true)]
    public void OnlyAMoveOfMoreThanHalfADipIsADraggedWidth(double newWidth, double appliedWidth, bool expected)
    {
        Assert.Equal(expected, AssetPaneLayout.IsUserWidth(newWidth, appliedWidth));
    }

    /// <summary>
    ///     A dragged preview width is clamped, marked chosen and stored as chosen; a width set without the drag rule is not
    ///     chosen, so it is never restored.
    /// </summary>
    [Fact]
    public void OnlyADraggedPreviewWidthIsStoredAsChosen()
    {
        var dragged = AssetPaneLayout.Default.WithChosenPreviewWidth(512.5);
        var applied = AssetPaneLayout.Default.WithPreviewWidth(512.5);

        Assert.True(dragged.PreviewWidthChosen);
        Assert.Equal(512.5, dragged.PreviewWidth);
        Assert.False(applied.PreviewWidthChosen);
        Assert.NotEqual(applied, dragged);
        Assert.Equal(320, AssetPaneLayout.Default.WithChosenPreviewWidth(10).PreviewWidth);
        Assert.Equal("true", dragged.ToSettings(Id)["Browser.Assets.PreviewWidthChosen"]);
        Assert.Equal("false", applied.ToSettings(Id)["Browser.Assets.PreviewWidthChosen"]);
        Assert.Equal(dragged, AssetPaneLayout.Parse(dragged.ToSettings(Id), Id));
        Assert.False(AssetPaneLayout.Parse(applied.ToSettings(Id), Id).PreviewWidthChosen);
    }

    /// <summary>
    ///     A tree pane's new width is kept only when the user dragged it: not a collapsed pane's strip, an unusable width,
    ///     or a width the narrow-window clamp forced while the gallery sat at its minimum (within half a DIP).
    /// </summary>
    /// <param name="width">The tree pane's new width.</param>
    /// <param name="collapsed">Whether the tree pane is collapsed.</param>
    /// <param name="gallery">The gallery column's width.</param>
    /// <param name="expected">The tree width kept.</param>
    [Theory]
    [InlineData(312.5, false, 600, 312.5)]
    [InlineData(100, false, 600, 180)]
    [InlineData(312.5, false, 240.6, 312.5)]
    [InlineData(312.5, false, 240.5, 280)]
    [InlineData(312.5, false, 240, 280)]
    [InlineData(36, true, 600, 280)]
    [InlineData(0, false, 600, 280)]
    [InlineData(-5, false, 600, 280)]
    [InlineData(double.NaN, false, 600, 280)]
    [InlineData(double.PositiveInfinity, false, 600, 280)]
    public void OnlyADraggedTreeWidthIsKept(double width, bool collapsed, double gallery, double expected)
    {
        var next = AssetPaneLayout.Default.AfterTreeResize(width, collapsed, gallery);

        Assert.Equal(expected, next.TreeWidth);
        Assert.Equal(AssetPaneLayout.Default with { TreeWidth = expected }, next);
    }

    /// <summary>
    ///     A preview pane's new width is kept, and chosen from then on, only when the user dragged it more than half a DIP
    ///     from the width the layout applied; a strip, a clamp-forced width or an unusable width never is, chosen or not.
    /// </summary>
    [Fact]
    public void OnlyADraggedPreviewWidthIsKeptAndChosen()
    {
        var layout = AssetPaneLayout.Default;

        Assert.Same(layout, layout.AfterPreviewResize(600.4, false, 600, 600));
        Assert.Same(layout, layout.AfterPreviewResize(36, true, 600, 600));
        Assert.Same(layout, layout.AfterPreviewResize(640, false, 240.5, 600));
        Assert.Same(layout, layout.AfterPreviewResize(double.NaN, false, 600, 600));

        var dragged = layout.AfterPreviewResize(640, false, 600, 600);
        Assert.Equal(layout.WithChosenPreviewWidth(640), dragged);
        Assert.True(dragged.PreviewWidthChosen);

        // Once chosen, every later width the user gives the pane is kept, even one near the old default.
        Assert.Equal(600.4, dragged.AfterPreviewResize(600.4, false, 600, 600).PreviewWidth);
        Assert.Equal(320, dragged.AfterPreviewResize(100, false, 600, 600).PreviewWidth);
        Assert.Same(dragged, dragged.AfterPreviewResize(700, false, 240, 600));
        Assert.Same(dragged, dragged.AfterPreviewResize(700, true, 600, 600));
    }

    /// <summary>
    ///     A file from before the choice flag stored the preview width on every save, dragged or not: exactly the old
    ///     first-launch text 420 reads as not chosen, any other parseable width as chosen, and a width that never parsed
    ///     as not chosen.
    /// </summary>
    /// <param name="stored">The stored preview width.</param>
    /// <param name="chosen">Whether it reads as the user's choice.</param>
    [Theory]
    [InlineData("420", false)]
    [InlineData("420.5", true)]
    [InlineData("419", true)]
    [InlineData("640", true)]
    [InlineData("abc", false)]
    public void WithoutTheChoiceFlagOnlyTheOldDefaultReadsAsNotChosen(string stored, bool chosen)
    {
        var layout = AssetPaneLayout.Parse(new Dictionary<string, string> { ["Browser.Assets.PreviewWidth"] = stored },
            Id);

        Assert.Equal(chosen, layout.PreviewWidthChosen);
    }

    /// <summary>A stored choice flag decides by itself, whatever the stored width; a garbage flag falls back to the width rule.</summary>
    [Fact]
    public void AStoredChoiceFlagDecides()
    {
        Assert.True(AssetPaneLayout.Parse(new Dictionary<string, string>
        {
            ["Browser.Assets.PreviewWidth"] = "420", ["Browser.Assets.PreviewWidthChosen"] = "true"
        }, Id).PreviewWidthChosen);
        Assert.False(AssetPaneLayout.Parse(new Dictionary<string, string>
        {
            ["Browser.Assets.PreviewWidth"] = "640", ["Browser.Assets.PreviewWidthChosen"] = "false"
        }, Id).PreviewWidthChosen);
        Assert.True(AssetPaneLayout.Parse(new Dictionary<string, string>
        {
            ["Browser.Assets.PreviewWidth"] = "640", ["Browser.Assets.PreviewWidthChosen"] = "maybe"
        }, Id).PreviewWidthChosen);
    }

    /// <summary>Stored values override their defaults one by one; absent ones keep theirs.</summary>
    [Fact]
    public void ParseReadsStoredValuesAndKeepsDefaultsForTheRest()
    {
        var layout = AssetPaneLayout.Parse(new Dictionary<string, string>
        {
            ["Browser.Assets.TreeWidth"] = "312.5", ["Browser.Assets.PreviewCollapsed"] = "true"
        }, Id);

        Assert.Equal(new AssetPaneLayout(312.5, 420, false, true), layout);
    }

    /// <summary>A stored width below its minimum or above the ceiling is clamped, not ignored.</summary>
    /// <param name="stored">The stored tree width.</param>
    /// <param name="expected">The restored tree width.</param>
    [Theory]
    [InlineData("50", 180)]
    [InlineData("179.9", 180)]
    [InlineData("180", 180)]
    [InlineData("99999", 4096)]
    [InlineData("1e9", 4096)]
    public void ParseClampsNumericWidths(string stored, double expected)
    {
        var layout = AssetPaneLayout.Parse(new Dictionary<string, string> { ["Browser.Assets.TreeWidth"] = stored }, Id);

        Assert.Equal(expected, layout.TreeWidth);
        Assert.Equal(420, layout.PreviewWidth);
    }

    /// <summary>Text that is not an invariant positive number falls back to the default rather than throwing or clamping.</summary>
    /// <param name="stored">The stored width text.</param>
    [Theory]
    [InlineData("abc")]
    [InlineData("NaN")]
    [InlineData("Infinity")]
    [InlineData("-1")]
    [InlineData("0")]
    [InlineData("1,5")]
    [InlineData("")]
    public void ParseIgnoresGarbageWidths(string stored)
    {
        var layout = AssetPaneLayout.Parse(new Dictionary<string, string>
        {
            ["Browser.Assets.TreeWidth"] = stored, ["Browser.Assets.PreviewWidth"] = stored
        }, Id);

        Assert.Equal(AssetPaneLayout.Default, layout);
    }

    /// <summary>Unknown keys, another layout's keys and unparseable flags are ignored; flags are read case-insensitively.</summary>
    [Fact]
    public void ParseIgnoresUnknownKeysOtherLayoutsAndGarbageFlags()
    {
        var layout = AssetPaneLayout.Parse(new Dictionary<string, string>
        {
            ["Browser.Assets.Unknown"] = "500",
            ["Browser.Files.TreeWidth"] = "500",
            ["Browser.Files.TreeCollapsed"] = "true",
            ["Browser.Assets.TreeCollapsed"] = "yes",
            ["Browser.Assets.PreviewCollapsed"] = "TRUE"
        }, Id);

        Assert.Equal(new AssetPaneLayout(280, 420, false, true), layout);
    }

    /// <summary>What is written is read back identically, in invariant text, under the layout's own five keys.</summary>
    [Fact]
    public void ToSettingsRoundTripsThroughParse()
    {
        var layout = new AssetPaneLayout(312.5, 640, true, false);

        var settings = layout.ToSettings(Id);

        Assert.Equal(5, settings.Count);
        Assert.Equal("312.5", settings["Browser.Assets.TreeWidth"]);
        Assert.Equal("640", settings["Browser.Assets.PreviewWidth"]);
        Assert.Equal("true", settings["Browser.Assets.TreeCollapsed"]);
        Assert.Equal("false", settings["Browser.Assets.PreviewCollapsed"]);
        Assert.Equal("false", settings["Browser.Assets.PreviewWidthChosen"]);
        Assert.Equal(layout, AssetPaneLayout.Parse(settings, Id));
        Assert.Equal(AssetPaneLayout.Default, AssetPaneLayout.Parse(settings, "Files"));
    }

    /// <summary>
    ///     A width is clamped into range on every route in, a <c>with</c> expression included; a non-finite one is a
    ///     programming error.
    /// </summary>
    [Fact]
    public void WidthsAreClampedAndNonFiniteWidthsRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => AssetPaneLayout.Default.WithTreeWidth(double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            AssetPaneLayout.Default.WithPreviewWidth(double.NegativeInfinity));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            AssetPaneLayout.Default.WithChosenPreviewWidth(double.PositiveInfinity));
        Assert.Throws<ArgumentOutOfRangeException>(() => new AssetPaneLayout(double.NaN, 420, false, false));
        Assert.Throws<ArgumentOutOfRangeException>(() => AssetPaneLayout.Default with { TreeWidth = double.NaN });
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            AssetPaneLayout.Default with { PreviewWidth = double.PositiveInfinity });

        Assert.Equal(180, (AssetPaneLayout.Default with { TreeWidth = 10 }).TreeWidth);
        Assert.Equal(4096, (AssetPaneLayout.Default with { PreviewWidth = 1e6 }).PreviewWidth);
        Assert.Equal(180, AssetPaneLayout.Default.WithTreeWidth(100).TreeWidth);
        Assert.Equal(4096, AssetPaneLayout.Default.WithTreeWidth(10_000).TreeWidth);
        Assert.Equal(300.25, AssetPaneLayout.Default.WithTreeWidth(300.25).TreeWidth);
        Assert.Equal(320, AssetPaneLayout.Default.WithPreviewWidth(-5).PreviewWidth);
        Assert.Equal(180, new AssetPaneLayout(1, 1, false, false).TreeWidth);
        Assert.Equal(320, new AssetPaneLayout(1, 1, false, false).PreviewWidth);
        Assert.Equal(AssetPaneLayout.Default, AssetPaneLayout.Default.WithTreeWidth(280));
    }

    /// <summary>Collapsing one pane leaves the other pane and both widths alone.</summary>
    [Fact]
    public void CollapsingTogglesOnePaneAtATime()
    {
        var treeCollapsed = AssetPaneLayout.Default.WithTreeCollapsed(true);
        var both = treeCollapsed.WithPreviewCollapsed(true);

        Assert.Equal(new AssetPaneLayout(280, 420, true, false), treeCollapsed);
        Assert.Equal(new AssetPaneLayout(280, 420, true, true), both);
        Assert.Equal(AssetPaneLayout.Default, both.WithTreeCollapsed(false).WithPreviewCollapsed(false));
        Assert.Equal(312.5, new AssetPaneLayout(312.5, 420, false, false).WithTreeCollapsed(true).TreeWidth);
    }

    /// <summary>
    ///     Through the workflow store, the id <c>Assets</c> reads what BMT stored, and a write keeps other workflow values
    ///     and another layout's keys.
    /// </summary>
    [Fact]
    public void WorkflowStoreRoundTripKeepsBmtKeysAndOtherValues()
    {
        var store = new WorkflowSettingsStore(StoragePath);
        store.Set("Browser.Assets.TreeWidth", "300");
        store.Set("Browser.Assets.PreviewWidth", "640");
        store.Set("Browser.Assets.PreviewCollapsed", "true");
        store.Set("Browser.Files.TreeWidth", "220");
        store.Set("Export.Overwrite", "false");

        var restored = AssetPaneLayout.Parse(new WorkflowSettingsStore(StoragePath).Load(), Id);
        Assert.Equal(new AssetPaneLayout(300, 640, false, true) { PreviewWidthChosen = true }, restored);

        foreach (var (name, value) in restored.WithTreeCollapsed(true).ToSettings(Id))
        {
            store.Set(name, value);
        }

        var values = new WorkflowSettingsStore(StoragePath).Load();
        Assert.Equal("true", values["Browser.Assets.TreeCollapsed"]);
        Assert.Equal("true", values["Browser.Assets.PreviewWidthChosen"]);
        Assert.Equal("220", values["Browser.Files.TreeWidth"]);
        Assert.Equal("false", values["Export.Overwrite"]);
        Assert.Equal(new AssetPaneLayout(220, 420, false, false), AssetPaneLayout.Parse(values, "Files"));
    }
}
