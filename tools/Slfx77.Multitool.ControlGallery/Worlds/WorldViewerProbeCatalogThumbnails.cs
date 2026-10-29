// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Worlds;
using Slfx77.Multitool.WinUI.Browsing;
using Slfx77.Multitool.WinUI.Images;
using Slfx77.Multitool.WinUI.Worlds;

namespace Slfx77.Multitool.ControlGallery.Worlds;

/// <summary>The world viewer probe's optional catalog thumbnail and worker-retirement checks.</summary>
internal static class WorldViewerProbeCatalogThumbnails
{
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(30);

    /// <summary>Exercises optional catalog artwork, retained navigation and real worker retirement through the host.</summary>
    /// <param name="host">The existing probe host, used on its UI thread.</param>
    /// <param name="trace">The existing probe receipt.</param>
    /// <param name="source">The existing synthetic source reopened during the checks.</param>
    /// <param name="readEntryChanges">Reads the window's live entry-change counter without taking ownership.</param>
    /// <returns>The stage, after thumbnail workers and providers retire.</returns>
    internal static async Task CheckAsync(WorldViewerHost host, WorldViewerProbeTrace trace,
        WorldViewerProbeSource source, Func<int> readEntryChanges)
    {
        trace.Check("catalog-without-provider-keeps-original-tree",
            WorldViewerProbeWindow.Find<ThumbnailGallery>(host, "World.Catalog.Thumbnails") is null &&
            Require<TreeView>(host, "World.Catalog.Tree").Visibility == Visibility.Visible);
        var first = new CatalogThumbnailProbeProvider { FailDisposal = true };
        var second = new CatalogThumbnailProbeProvider();
        second.Release.TrySetResult();
        var factoryCalls = 0;
        host.SetCatalogThumbnailProviderFactory(_ => ++factoryCalls == 1 ? first : second);
        try
        {
            trace.Check("catalog-thumbnail-source-opens", await host.SetSourceAsync(source));
            var gallery = Require<ThumbnailGallery>(host, "World.Catalog.Thumbnails");
            var tree = Require<TreeView>(host, "World.Catalog.Tree");
            var search = Require<TextBox>(host, "World.Catalog.Search");
            trace.Check("catalog-provider-starts-in-original-list",
                gallery.Visibility == Visibility.Collapsed && tree.Visibility == Visibility.Visible && first.RenderCalls == 0);
            var changes = readEntryChanges();
            gallery.ViewMode = BrowserViewMode.Thumbnails;
            await first.Entered.Task.WaitAsync(Deadline);
            var original = gallery.ItemsView.Items.OfType<ThumbnailItem<WorldEntry>>()
                .Single(item => item.Reference.Id == "town");
            trace.Check("catalog-mode-does-not-open-entry",
                readEntryChanges() == changes && host.CurrentEntry?.Id == "town" &&
                gallery.Visibility == Visibility.Visible && tree.Visibility == Visibility.Collapsed);
            await host.SelectEntryAsync("keep-l1");
            changes = readEntryChanges();
            search.Text = "level";
            trace.Check("catalog-thumbnails-share-search-and-ancestor-matches",
                await WorldViewerProbeWindow.WaitUntilAsync(() => gallery.ItemsView.Items.Count == 3) && readEntryChanges() == changes &&
                gallery.ItemsView.Items.OfType<ThumbnailItem<WorldEntry>>()
                    .Select(item => item.Reference.Id).Order(StringComparer.Ordinal)
                    .SequenceEqual(new[] { "keep", "keep-l1", "keep-l2" }));
            gallery.ViewMode = BrowserViewMode.List;
            trace.Check("catalog-mode-retains-query-and-selected-occurrence",
                search.Text == "level" && tree.Visibility == Visibility.Visible &&
                Equals(tree.SelectedNode?.Content, "Level 1") && readEntryChanges() == changes &&
                host.CurrentEntry?.Id == "keep-l1");

            var closing = host.ClearSourceAsync();
            trace.Check("catalog-retirement-waits-for-active-decoder",
                !closing.IsCompleted && first.DisposeCalls == 0 && host.Catalog is null);
            first.Release.TrySetResult();
            var failed = false;
            try { await closing.WaitAsync(Deadline); }
            catch (IOException) { failed = true; }
            trace.Check("catalog-disposal-failure-is-observable-and-late-image-is-rejected",
                failed && first.DisposeCalls == 1 && first.CancellationObserved && original.Thumbnail is null);

            failed = false;
            try { await host.SetSourceAsync(source).WaitAsync(Deadline); }
            catch (IOException) { failed = true; }
            trace.Check("catalog-failed-retirement-blocks-replacement-factory",
                failed && factoryCalls == 1 && first.DisposeCalls == 2 && host.Catalog is null);
            first.FailDisposal = false;
            search.Text = "";
            trace.Check("catalog-retirement-retries-same-owner-before-replacement",
                await host.SetSourceAsync(source).WaitAsync(Deadline) && factoryCalls == 2 &&
                first.DisposeCalls == 3 && first.Disposed && host.Catalog?.Entries.Count == 10);
            host.SetCatalogThumbnailProviderFactory(null);
            trace.Check("catalog-null-provider-restores-original-tree",
                await host.SetSourceAsync(source).WaitAsync(Deadline) && second.Disposed &&
                tree.Visibility == Visibility.Visible && gallery.Visibility == Visibility.Collapsed);
        }
        finally
        {
            first.FailDisposal = false;
            first.Release.TrySetResult();
            second.Release.TrySetResult();
            host.SetCatalogThumbnailProviderFactory(null);
            await host.ClearSourceAsync().WaitAsync(Deadline);
        }
    }

    /// <summary>Finds a required catalog element through the same public automation identity as the window probe.</summary>
    /// <typeparam name="T">The expected control type.</typeparam>
    /// <param name="host">The probe's existing host.</param>
    /// <param name="automationId">The existing catalog control identity.</param>
    /// <returns>The matching control.</returns>
    /// <exception cref="InvalidOperationException">The required control is absent.</exception>
    private static T Require<T>(WorldViewerHost host, string automationId) where T : DependencyObject
    {
        return WorldViewerProbeWindow.Find<T>(host, automationId) ??
               throw new InvalidOperationException("Missing automation identity " + automationId + ".");
    }

    /// <summary>A controlled real-worker decoder, deliberately returning late pixels after cancellation.</summary>
    private sealed class CatalogThumbnailProbeProvider : IWorldCatalogThumbnailProvider
    {
        internal TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal int RenderCalls;
        internal int DisposeCalls;
        internal bool FailDisposal;
        internal bool Disposed;
        internal bool CancellationObserved;

        /// <summary>Describes the synthetic source-start thumbnail shown by this controlled provider.</summary>
        public DocumentText Description => DocumentText.Raw("Synthetic source-start view");

        /// <summary>Accepts only the literal town entry used by the catalog ownership probe.</summary>
        public bool CanRender(WorldEntry entry) => entry.Id == "town";

        /// <summary>Signals entry, waits for the bounded release gate despite cancellation, then returns an opaque black square and records cancellation.</summary>
        public async ValueTask<ThumbnailContent?> RenderAsync(WorldEntry entry, int pixels, CancellationToken token)
        {
            Interlocked.Increment(ref RenderCalls);
            Entered.TrySetResult();
            await Release.Task.WaitAsync(Deadline).ConfigureAwait(false);
            CancellationObserved = token.IsCancellationRequested;
            var rgba = new byte[checked(pixels * pixels * 4)];
            for (var index = 3; index < rgba.Length; index += 4) rgba[index] = 255;
            return new ThumbnailContent(new DecodedImage(pixels, pixels, rgba));
        }

        /// <summary>Counts every retirement attempt, throwing the configured failure before marking successful disposal so retries remain observable.</summary>
        public ValueTask DisposeAsync()
        {
            Interlocked.Increment(ref DisposeCalls);
            if (FailDisposal) throw new IOException("Synthetic catalog thumbnail retirement failure.");
            Disposed = true;
            return ValueTask.CompletedTask;
        }
    }
}
