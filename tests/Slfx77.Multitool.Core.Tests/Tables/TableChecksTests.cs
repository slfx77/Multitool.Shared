// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Tables;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Tables;

/// <summary>Checks the table's check boxes over the Shared three-state check selection.</summary>
public sealed class TableChecksTests
{
    /// <summary>
    ///     In a tree, a child's check makes its parent mixed, a parent's check covers its children, the third step of a
    ///     three-state box clears, and the shown rows publish each state.
    /// </summary>
    [Fact]
    public async Task ThreeStateChecksPropagateThroughTheTree()
    {
        await using var owner = await OpenAsync();
        var rock = new TableTestRow("rock.dds", identity: "textures/rock.dds");
        var grass = new TableTestRow("grass.dds", identity: "textures/grass.dds");
        var folder = new TableTestRow("textures").With(rock, grass);
        var wind = new TableTestRow("wind.wav", identity: "wind.wav");
        var rows = new TableTestRows(folder, wind);
        using var projection = new TableProjection<TableTestRow>(TableTestRows.Columns(), rows,
            new TableOptions { Expansion = TableExpansion.Rows, Checks = TableCheckMode.Tree });
        Assert.True(await projection.ExpandAsync(folder));
        var checks = projection.AttachChecks(owner.Current!, Identity);
        var changes = 0;
        checks.Changed += (_, _) => changes++;

        checks.SetChecked(rock, true);
        Assert.Null(checks.GetState(folder));
        Assert.Null(projection.RowAt(0).CheckState);
        Assert.True(projection.RowAt(1).CheckState);
        Assert.False(projection.RowAt(2).CheckState);
        Assert.True(projection.RowAt(0).CanCheck);

        checks.SetChecked(folder, true);
        Assert.True(checks.GetState(grass));
        Assert.True(projection.RowAt(0).CheckState);
        Assert.Equal(2, checks.SelectedCount);

        checks.SetChecked(folder, null);
        Assert.False(checks.GetState(folder));
        Assert.False(checks.GetState(rock));
        Assert.Equal(0, checks.SelectedCount);

        checks.SelectAll();
        Assert.Equal(3, checks.SelectedCount);
        Assert.Equal(new[] { "textures/rock.dds", "textures/grass.dds", "wind.wav" },
            checks.CaptureSelected().Select(reference => reference.Path));
        checks.SelectNone();
        Assert.Empty(checks.CaptureCheckedRows());
        Assert.Equal(5, changes);
    }

    /// <summary>
    ///     A checked row whose children have not loaded is captured as standing for its subtree; children that load
    ///     after their parent was checked join the checks checked, and hidden rows keep their checks.
    /// </summary>
    [Fact]
    public async Task LazyChildrenTakeTheirParentsCheck()
    {
        await using var owner = await OpenAsync();
        var one = new TableTestRow("one", identity: "bank/one");
        var two = new TableTestRow("two", identity: "bank/two");
        var bank = new TableTestRow("bank", identity: "bank") { Expandable = true }.With(one, two);
        var rows = new TableTestRows(bank);
        using var projection = new TableProjection<TableTestRow>(TableTestRows.Columns(), rows,
            new TableOptions { Expansion = TableExpansion.Rows, Checks = TableCheckMode.Tree });
        var checks = projection.AttachChecks(owner.Current!, Identity);
        checks.SetChecked(bank, true);
        Assert.Equal(1, checks.SelectedCount);
        Assert.False(checks.Contains(one));
        Assert.Equal(new[] { bank }, checks.CaptureCheckedUnloadedRows());

        Assert.True(await projection.ExpandAsync(bank));
        Assert.True(checks.GetState(one));
        Assert.True(projection.RowAt(2).CheckState);
        Assert.Equal(3, checks.SelectedCount);
        Assert.Empty(checks.CaptureCheckedUnloadedRows());

        checks.SetChecked(two, false);
        projection.Collapse(bank);
        Assert.Null(checks.GetState(bank));
        Assert.Equal(new[] { one }, checks.CaptureCheckedRows());
    }

    /// <summary>
    ///     A checked row that a refresh made unknown is checked again when it returns, unless a command on its former
    ///     parent decided its check meanwhile.
    /// </summary>
    [Fact]
    public async Task RefreshKeepsChecksOfRowsThatReturn()
    {
        await using var owner = await OpenAsync();
        var rock = new TableTestRow("rock.dds", identity: "textures/rock.dds");
        var grass = new TableTestRow("grass.dds", identity: "textures/grass.dds");
        var folder = new TableTestRow("textures").With(rock, grass);
        var rows = new TableTestRows(folder);
        using var projection = new TableProjection<TableTestRow>(TableTestRows.Columns(), rows,
            new TableOptions { Expansion = TableExpansion.Rows, Checks = TableCheckMode.Tree });
        Assert.True(await projection.ExpandAsync(folder));
        var checks = projection.AttachChecks(owner.Current!, Identity);

        checks.SetChecked(rock, true);
        projection.Collapse(folder);
        rows.RaiseRowsChanged();
        Assert.False(checks.Contains(rock));
        Assert.True(await projection.ExpandAsync(folder));
        Assert.True(checks.GetState(rock));
        Assert.Null(checks.GetState(folder));

        projection.Collapse(folder);
        rows.RaiseRowsChanged();
        checks.SetChecked(folder, false);
        Assert.True(await projection.ExpandAsync(folder));
        Assert.False(checks.GetState(rock));
        Assert.Equal(3, rows.LoadCount(folder));
    }

    /// <summary>With row checks, a parent's check leaves its children as they are.</summary>
    [Fact]
    public async Task RowChecksAreIndependent()
    {
        await using var owner = await OpenAsync();
        var child = new TableTestRow("child", identity: "folder/child");
        var folder = new TableTestRow("folder").With(child);
        var rows = new TableTestRows(folder);
        using var projection = new TableProjection<TableTestRow>(TableTestRows.Columns(), rows,
            new TableOptions { Expansion = TableExpansion.Rows, Checks = TableCheckMode.Rows });
        Assert.True(await projection.ExpandAsync(folder));
        var checks = projection.AttachChecks(owner.Current!, Identity);

        checks.SetChecked(folder, true);
        Assert.True(checks.GetState(folder));
        Assert.False(checks.GetState(child));
        Assert.Equal(0, checks.SelectedCount);
    }

    /// <summary>Opens an in-memory source whose identity the test rows' export references use.</summary>
    /// <returns>The opened session, which the calling test disposes.</returns>
    private static async Task<BrowserSession> OpenAsync()
    {
        var owner = new BrowserSession();
        await owner.ReplaceAsync(new TestAssetSource("source"), TestContext.Current.CancellationToken);
        return owner;
    }

    /// <summary>A test row's export reference, or null for a folder.</summary>
    /// <param name="row">A test row.</param>
    private static AssetReference? Identity(TableTestRow row) =>
        row.Identity is { } path ? new AssetReference("source", path) : null;
}
