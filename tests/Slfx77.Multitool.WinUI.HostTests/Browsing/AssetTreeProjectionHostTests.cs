// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Browsing;
using Xunit;

namespace Slfx77.Multitool.WinUI.HostTests.Browsing;

/// <summary>The asset tree's rows in WinUI's own tree, whose events decide what a re-listing does.</summary>
public sealed class AssetTreeProjectionHostTests
{
    /// <summary>
    ///     Searching an open tree lists each match once and keeps the tree open, also after a search without a match.
    ///     WinUI reports an open row as opening while its children are cleared; answering that ended in a stack overflow,
    ///     which ends this process instead of failing the test. A re-listing is not reported as an opening, and a tree the
    ///     person closed stays closed.
    /// </summary>
    /// <returns>A task that completes when the tree is checked.</returns>
    [Fact]
    public Task SearchingAnOpenTreeListsEachMatchOnceAndKeepsItOpen() => HostApp.RunAsync(async () =>
    {
        var tree = new TreeView();
        var window = new Window { Content = tree };
        window.AppWindow.IsShownInSwitchers = false;
        window.AppWindow.MoveAndResize(new(-5000, -5000, 400, 700));
        window.AppWindow.Show(false);
        try
        {
            var source = new FilteredTree();
            var rows = new AssetTreeProjection(tree);
            var openings = 0;
            tree.Expanding += (_, args) =>
            {
                if (args.Node.Content is AssetTreeRow row && rows.ListOpening(args.Node, row.Node))
                {
                    openings++;
                }
            };
            rows.Show(new AssetTreeBinding<FilteredTree.Node>(source, (_, _) => { }));
            var root = Assert.Single(tree.RootNodes);
            await SettleAsync();
            // Without its native template the tree raises no event, and this check would pass on anything.
            Assert.NotNull(tree.ContainerFromNode(root));
            Assert.Equal(40, root.Children.Count);
            openings = 0;

            foreach (var search in new[] { "red", "", "blue 1", "no match", "red", "" })
            {
                source.Search = search;
                rows.Reproject();
                await SettleAsync();
                Assert.Equal(source.Children(source.Root).Select(table => table.Name),
                    root.Children.Select(child => ((AssetTreeRow)child.Content).Name));
                Assert.Equal(search != "no match", root.IsExpanded);
            }

            Assert.Equal(0, openings);

            rows.SetAllExpanded(false);
            source.Search = "blue";
            rows.Reproject();
            await SettleAsync();
            Assert.False(root.IsExpanded);
            Assert.Equal(37, root.Children.Count);
        }
        finally
        {
            window.Close();
        }
    });

    /// <summary>Lets the tree lay its rows out.</summary>
    /// <returns>A task that completes afterwards.</returns>
    private static Task SettleAsync() => Task.Delay(250, TestContext.Current.CancellationToken);
}
