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

internal sealed partial class WorldViewerProbeWindow
{
    /// <summary>Exercises optional catalog artwork, retained navigation and real worker retirement through the host.</summary>
    private async Task CheckCatalogThumbnailsAsync()
    {
        _trace.Check("catalog-without-provider-keeps-original-tree",
            Find<ThumbnailGallery>(_host, "World.Catalog.Thumbnails") is null &&
            Require<TreeView>("World.Catalog.Tree").Visibility == Visibility.Visible);
        var first = new CatalogThumbnailProbeProvider { FailDisposal = true };
        var second = new CatalogThumbnailProbeProvider();
        second.Release.TrySetResult();
        var factoryCalls = 0;
        _host.SetCatalogThumbnailProviderFactory(_ => ++factoryCalls == 1 ? first : second);
        try
        {
            _trace.Check("catalog-thumbnail-source-opens", await _host.SetSourceAsync(_source));
            var gallery = Require<ThumbnailGallery>("World.Catalog.Thumbnails");
            var tree = Require<TreeView>("World.Catalog.Tree");
            var search = Require<TextBox>("World.Catalog.Search");
            _trace.Check("catalog-provider-starts-in-original-list",
                gallery.Visibility == Visibility.Collapsed && tree.Visibility == Visibility.Visible && first.RenderCalls == 0);
            var changes = _entryChanges;
            gallery.ViewMode = BrowserViewMode.Thumbnails;
            await first.Entered.Task.WaitAsync(Deadline);
            var original = gallery.ItemsView.Items.OfType<ThumbnailItem<WorldEntry>>()
                .Single(item => item.Reference.Id == "town");
            _trace.Check("catalog-mode-does-not-open-entry",
                _entryChanges == changes && _host.CurrentEntry?.Id == "town" &&
                gallery.Visibility == Visibility.Visible && tree.Visibility == Visibility.Collapsed);
            await _host.SelectEntryAsync("keep-l1");
            changes = _entryChanges;
            SetText(search, "level");
            _trace.Check("catalog-thumbnails-share-search-and-ancestor-matches",
                await WaitUntilAsync(() => gallery.ItemsView.Items.Count == 3) && _entryChanges == changes &&
                gallery.ItemsView.Items.OfType<ThumbnailItem<WorldEntry>>()
                    .Select(item => item.Reference.Id).Order(StringComparer.Ordinal)
                    .SequenceEqual(new[] { "keep", "keep-l1", "keep-l2" }));
            gallery.ViewMode = BrowserViewMode.List;
            _trace.Check("catalog-mode-retains-query-and-selected-occurrence",
                search.Text == "level" && tree.Visibility == Visibility.Visible &&
                Equals(tree.SelectedNode?.Content, "Level 1") && _entryChanges == changes &&
                _host.CurrentEntry?.Id == "keep-l1");

            var closing = _host.ClearSourceAsync();
            _trace.Check("catalog-retirement-waits-for-active-decoder",
                !closing.IsCompleted && first.DisposeCalls == 0 && _host.Catalog is null);
            first.Release.TrySetResult();
            var failed = false;
            try { await closing.WaitAsync(Deadline); }
            catch (IOException) { failed = true; }
            _trace.Check("catalog-disposal-failure-is-observable-and-late-image-is-rejected",
                failed && first.DisposeCalls == 1 && first.CancellationObserved && original.Thumbnail is null);

            failed = false;
            try { await _host.SetSourceAsync(_source).WaitAsync(Deadline); }
            catch (IOException) { failed = true; }
            _trace.Check("catalog-failed-retirement-blocks-replacement-factory",
                failed && factoryCalls == 1 && first.DisposeCalls == 2 && _host.Catalog is null);
            first.FailDisposal = false;
            SetText(search, "");
            _trace.Check("catalog-retirement-retries-same-owner-before-replacement",
                await _host.SetSourceAsync(_source).WaitAsync(Deadline) && factoryCalls == 2 &&
                first.DisposeCalls == 3 && first.Disposed && _host.Catalog?.Entries.Count == 10);
            _host.SetCatalogThumbnailProviderFactory(null);
            _trace.Check("catalog-null-provider-restores-original-tree",
                await _host.SetSourceAsync(_source).WaitAsync(Deadline) && second.Disposed &&
                tree.Visibility == Visibility.Visible && gallery.Visibility == Visibility.Collapsed);
        }
        finally
        {
            first.FailDisposal = false;
            first.Release.TrySetResult();
            second.Release.TrySetResult();
            _host.SetCatalogThumbnailProviderFactory(null);
            await _host.ClearSourceAsync().WaitAsync(Deadline);
        }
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

        public DocumentText Description => DocumentText.Raw("Synthetic source-start view");

        public bool CanRender(WorldEntry entry) => entry.Id == "town";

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

        public ValueTask DisposeAsync()
        {
            Interlocked.Increment(ref DisposeCalls);
            if (FailDisposal) throw new IOException("Synthetic catalog thumbnail retirement failure.");
            Disposed = true;
            return ValueTask.CompletedTask;
        }
    }
}
