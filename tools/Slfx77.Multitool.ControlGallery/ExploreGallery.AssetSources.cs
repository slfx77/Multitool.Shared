// SPDX-License-Identifier: 0BSD
using System.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.WinUI.Images;
using Slfx77.Multitool.Core.IO;
using Slfx77.Multitool.WinUI.Documents.Hex;
using Slfx77.Multitool.WinUI.Layout;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed record ArchiveAssets(BethesdaPack Source, bool Folder, byte[] Data, Asset[] Files)
    {
        public string DirectoryName => FolderName(Source);
        public string Scope => Source.Count == Files.Length ? $"{Files.Length} files" : $"{Files.Length} of {Source.Count:N0} sampled";
    }

    private static string FolderName(BethesdaPack source) => source.Platform == "Xbox 360"
        ? "Fallout New Vegas/Data (Xbox 360)" : source.Game.Replace(":", "", StringComparison.Ordinal) + "/Data";

    private ArchiveAssets? _assetSource;
    private Action? _resetAssets;
    private Task _openingAssets = Task.CompletedTask;
    private Task _savingAssets = Task.CompletedTask;
    private CancellationTokenSource? _assetOutput;
    private int _assetRequest;
    private static string TextureReference(BethesdaPack archive, BethesdaMember member) => $"archive/{archive.Name}/{member.Path}";
    private Asset[] BrowseFiles => _zoneAssets?.Files ?? _assetSource?.Files ?? _files;

    private void AssetSourceHeader()
    {
        if (_explore.SelectedView != "assets") return;
        if (_zoneAssets is { } source)
        {
            _header.Toolbar!.SourcePath = source.Path;
            _header.SourceLabel = "The Elder Scrolls Travels: " + (source.Game.Id == "psp" ? "Oblivion" : "Shadowkey");
            _header.PlatformLabel = source.Game.Id == "psp" ? "PSP" : "N-Gage";
            if (_orderCommand is not null) _orderCommand.Visibility = Visibility.Collapsed;
            return;
        }
        var active = _assetSource;
        _header.Toolbar!.SourcePath = active is null ? "FalloutNV.esm" :
            active.Folder ? active.DirectoryName : active.Source.Name;
        _header.SourceLabel = active?.Source.Game ?? Game;
        _header.PlatformLabel = active?.Source.Platform ?? "PC";
        if (_orderCommand is not null) _orderCommand.Visibility = active is null ? Visibility.Visible : Visibility.Collapsed;
    }

    private bool AssetPicker(FrameworkElement anchor, bool folder, Func<Task> browse, Action<Exception> report)
    {
        if (_explore.SelectedView != "assets" || _resetAssets is null ||
            PrivateModel<ReviewPack<BethesdaPack>>("bethesda-archives/index") is not { } model) return false;
        var menu = new MenuFlyout();
        void Add(string label, Action clicked)
        {
            var item = new MenuFlyoutItem { Text = label };
            item.Click += (_, _) => clicked();
            menu.Items.Add(item);
        }
        Add("Review library · Sample files", () =>
        {
            ++_assetRequest;
            ClearZoneAssets();
            _assetSource = null;
            _resetAssets();
        });
        foreach (var source in model.Sources)
        {
            string path = folder ? $"{FolderName(source)} · {source.Name}" : source.Name;
            string scope = source.Files.Length == source.Count ? $"{source.Count} files" : $"{source.Files.Length} samples";
            Add($"{path} · {source.Platform} · {scope}", () =>
                _openingAssets = OpenAsync(source, ++_assetRequest));
        }
        foreach (var id in new[] { "shadowkey", "psp" })
        {
            if (ZoneCatalog(id) is { } game)
            {
                Add(ZonePath(id, folder), () => OpenZoneAssets(game, folder));
            }
        }
        menu.Items.Add(new MenuFlyoutSeparator());
        Add(folder ? "Browse for a folder…" : "Browse for a file…", () =>
        {
            ++_assetRequest;
            _ = browse();
        });
        menu.ShowAt(anchor);
        return true;

        async Task OpenAsync(BethesdaPack source, int request)
        {
            try
            {
                var data = await LoadReviewPackAsync("bethesda-archives", model);
                if (request != _assetRequest) return;
                var files = source.Files.Select(member =>
                {
                    var type = Path.GetExtension(member.Name).ToLowerInvariant() switch
                    {
                        ".xml" => "XML", ".txt" => "Text", ".pex" => "Papyrus", ".ddx" or ".dds" => "Texture", _ => "Binary"
                    };
                    var size = member.Length < 1024 ? $"{member.Length} B" : $"{member.Length / 1024d:N1} KiB";
                    return new Asset(type, size, member.Folder)
                    {
                        Member = member, DisplayName = member.Name,
                        Reference = member.HasTexture ? TextureReference(source, member) : member.Path
                    };
                }).ToArray();
                ClearZoneAssets();
                _assetSource = new ArchiveAssets(source, folder, data, files);
                _resetAssets();
            }
            catch (Exception ex) { if (request == _assetRequest) report(ex); }
        }
    }

    private void ArchivePreview(AssetInspectorView panel, ArchiveAssets source, BethesdaMember member)
    {
        var data = source.Data.AsMemory(member.Start, member.Length);
        var text = new TextBox
        {
            IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap,
            FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Consolas"), FontSize = 12, Height = 400
        };
        var hex = _hex = new HexView(alignBrowserCommands: true) { Height = 400 };
        hex.Initialize(_localization, "Gallery.AssetHex");
        var views = new List<string>();
        ImagePreviewControl? picture = null;
        if (member.Source is not null) views.AddRange(["Source", "VM listing"]);
        else if (member.HasTexture)
        {
            var dds = member.ReadTexture(source.Data);
            views.Add("Texture");
            picture = CreateAssetPicture();
            using var stream = new MemoryStream(dds, writable: false);
            var mipLevels = DdsImageDecoder.InspectMipChain(stream).Levels;
            picture.SetSource(DdsImageDecoder.DecodeLevel(stream, 0));
            picture.SetMipLevels(mipLevels.Select((m, i) => new ImageMipOption(i, m.Width, m.Height)));
            picture.MipLevelChanged += (_, level) =>
            {
                using var input = new MemoryStream(dds, writable: false);
                picture.SetSource(DdsImageDecoder.DecodeLevel(input, level), true);
            };
        }
        else if (Path.GetExtension(member.Name) is ".xml" or ".txt") views.Add("Text");
        views.Add("Hex");
        if (!views.Contains("Text")) views.Add("Text");
        var modes = Options("Assets.Archive.View", "Preview format", views.ToArray());
        panel.Body.Children.Add(modes);
        if (picture is not null) panel.Body.Children.Add(picture);
        var find = new TextBox { PlaceholderText = "Find in file" };
        var previous = Command("Previous", () => Find(false));
        var next = Command("Next", () => Find(true));
        var search = Column(find, ToolButtons(previous, next));
        panel.Body.Children.Add(search);
        panel.Body.Children.Add(text);
        panel.Body.Children.Add(hex);
        modes.SelectionChanged += (_, _) => Present();
        Present();
        _ = SetBytesAsync();

        void Present()
        {
            string mode = modes.SelectedItem as string ?? views[0];
            text.Visibility = mode is "Hex" or "Texture" ? Visibility.Collapsed : Visibility.Visible;
            if (picture is not null) picture.Visibility = mode == "Texture" ? Visibility.Visible : Visibility.Collapsed;
            search.Visibility = text.Visibility;
            hex.Visibility = mode == "Hex" ? Visibility.Visible : Visibility.Collapsed;
            text.Text = mode switch
            {
                "Source" => member.Source ?? "", "VM listing" => member.Listing ?? "",
                "Text" => Decode(), _ => ""
            };
        }
        void Find(bool forward)
        {
            var term = find.Text;
            if (term.Length == 0 || text.Text.Length == 0) return;
            int cursor = text.SelectionStart;
            const StringComparison match = StringComparison.OrdinalIgnoreCase;
            int pos = forward ? text.Text.IndexOf(term, cursor + text.SelectionLength, match)
                : cursor > 0 ? text.Text.LastIndexOf(term, cursor - 1, match) : -1;
            if (pos < 0) pos = forward ? text.Text.IndexOf(term, match) : text.Text.LastIndexOf(term, match);
            if (pos < 0) { find.Description = "No matches"; return; }
            find.Description = null;
            text.Focus(FocusState.Programmatic);
            text.Select(pos, term.Length);
        }
        string Decode()
        {
            string result;
            try { result = new UTF8Encoding(false, true).GetString(data.Span); }
            catch (DecoderFallbackException) { result = Encoding.Latin1.GetString(data.Span); }
            return result.Replace('\0', '·');
        }
        async Task SetBytesAsync()
        {
            // HexView takes ownership of the byte source on entry.
            try { await hex.SetSourceAsync(new MemoryByteSource(data.ToArray())); }
            catch (Exception ex) when (ex is ObjectDisposedException or OperationCanceledException) { }
            catch (Exception ex) { if (_hex == hex) panel.Body.Children.Add(Label(ex.Message)); }
        }
    }

}
