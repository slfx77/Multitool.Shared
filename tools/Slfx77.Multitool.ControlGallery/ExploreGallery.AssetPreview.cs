// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.IO;
using Slfx77.Multitool.WinUI.Documents.Hex;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.WinUI.Images;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private AssetMeshPreview? _preview;
    private Task _releasePreview = Task.CompletedTask;
    private HexView? _hex;
    private ReviewWavePlayer? _assetAudio;
    private AssetVideoPreview? _assetVideo;
    private ImagePreviewControl? _assetImage;

    private void UpdatePlayback()
    {
        bool active = _explore.IsHostActive && _explore.SelectedView == "assets" &&
            !_assets.IsPreviewCollapsed && ReferenceEquals(_assets.OpenRailPage, _assets.PreviewPage);
        _assetAudio?.SetActive(active);
        _assetVideo?.SetActive(active);
        UpdateExportPlayback();
        _preview?.SetActive(active);
    }

    private void ClearAssetPreview()
    {
        if (_preview is not null)
        {
            _releasePreview = Task.WhenAll(_releasePreview, _preview.DisposeAsync().AsTask());
            _preview = null;
        }
        if (_assetAudio != null)
        {
            _releasePreview = Task.WhenAll(_releasePreview, _assetAudio.DisposeAsync().AsTask());
            _assetAudio = null;
        }
        if (_assetVideo is not null)
        {
            _releasePreview = Task.WhenAll(_releasePreview, _assetVideo.DisposeAsync().AsTask());
            _assetVideo = null;
        }
        _assetImage?.Clear();
        _assetImage = null;
        if (_hex is not null)
        {
            _releasePreview = Task.WhenAll(_releasePreview, _hex.DisposeAsync().AsTask());
            _hex = null;
        }
    }

    private void ShowAsset(Asset? file)
    {
        ClearAssetPreview();
        if (file is null)
        {
            _assets.PreviewContent = Label("No matching files.", "ExploreMetadataStyle");
            return;
        }
        var panel = new AssetInspectorView(file.Kind, file.DisplayName, file.NoArtworkGlyph);
        _assets.PreviewContent = panel;
        if (!HasArtwork)
        {
            panel.Body.Children.Add(Label("Review artwork is unavailable."));
        }
        else if (_zoneAssets is { } source && file.MapFile is { } mapFile)
        {
            ShowZoneCard(panel, source, file, mapFile);
        }
        else if (_assetSource is { } archive && file.Member is { } member)
        {
            ArchivePreview(panel, archive, member);
        }
        else if (file.Kind == "Mesh")
        {
            string path = Path.Combine(_artwork!, Media + Path.GetFileName(file.Reference).Split('-')[0] + ".glb");
            _preview = new AssetMeshPreview(panel, path, Picture(file.Reference, file.DisplayName));
            UpdatePlayback();
        }
        else if (file.Kind == "Binary")
        {
            _hex = new HexView(alignBrowserCommands: true) { Height = 470 };
            _hex.Initialize(_localization, "Gallery.AssetHex");
            panel.Body.Children.Add(_hex);
            _ = LoadBytesAsync(_hex, panel, Path.Combine(_artwork!, file.Reference));
        }
        else if (file.Kind == "Audio")
        {
            var path = Path.Combine(_artwork!, Media + "doc-mitchell.wav");
            var status = Label("", "ExploreMetadataStyle");
            AutomationProperties.SetAutomationId(status, "Assets.Audio.Status");
            _assetAudio = new ReviewWavePlayer(this, "Assets.Audio.Playback", status);
            panel.Body.Children.Add(_assetAudio.View);
            panel.Body.Children.Add(status);
            UpdatePlayback();
            _assetAudio.Load(token => File.ReadAllBytesAsync(path, token));
        }
        else if (file.Kind == "Video")
        {
            _assetVideo = new AssetVideoPreview(this, panel.Body, Path.Combine(_artwork!, Media + "intro.mp4"));
            UpdatePlayback();
        }
        else if (file.Kind is "Image" or "Texture")
        {
            var picture = CreateAssetPicture();
            panel.Body.Children.Add(picture);
            _ = LoadPictureAsync(picture, panel, Path.Combine(_artwork!, file.Reference));
        }
        else panel.Body.Children.Add(Picture(file.Reference, file.DisplayName));
        var details = new StackPanel();
        details.Children.Add(ExplorePropertyRow.Text("Type", file.Kind));
        details.Children.Add(ExplorePropertyRow.Text("Size", file.Size));
        details.Children.Add(ExplorePropertyRow.Text("Location", file.Parent));
        if (file.Member is { } entry && _assetSource is { } pack)
        {
            details.Children.Add(ExplorePropertyRow.Text("Archive", pack.Source.Name));
            details.Children.Add(ExplorePropertyRow.Text("Stored", $"{entry.Stored:N0} B"));
            details.Children.Add(ExplorePropertyRow.Text("Compressed", entry.Compressed ? "Yes" : "No"));
        }
        if (file.Kind == "Mesh")
        {
            details.Children.Add(Command("Open in Mesh viewer", () =>
            {
                _shell.Navigation.SelectedItem = _studio;
                if (_models is not null) _models.SelectedIndex = Array.IndexOf(_files.Where(f => f.Kind == "Mesh").ToArray(), file);
            }));
        }
        panel.AddSection("File details", details);
    }

    private ImagePreviewControl CreateAssetPicture()
    {
        var picture = new ImagePreviewControl
        {
            UseWidthFit = true, ContinuousZoomEnabled = true, FilteringEnabled = false,
            Height = 420, HorizontalAlignment = HorizontalAlignment.Stretch
        };
        picture.SetLocalization(_localization);
        AutomationProperties.SetAutomationId(picture, "Assets.Image.Preview");
        return _assetImage = picture;
    }

    private async Task LoadPictureAsync(ImagePreviewControl picture, AssetInspectorView panel, string path)
    {
        try
        {
            var decoded = await Task.Run(() =>
            {
                using var stream = File.OpenRead(path);
                return ImageThumbnailDecoder.Decode(stream, 4096 * 4096, 4096, CancellationToken.None);
            });
            if (ReferenceEquals(_assetImage, picture)) picture.SetSource(decoded);
        }
        catch (Exception error)
        {
            if (!ReferenceEquals(_assetImage, picture)) return;
            panel.Body.Children.Remove(picture);
            panel.Body.Children.Add(Label(error.Message, "ExploreMetadataStyle"));
        }
    }

    private static async Task LoadBytesAsync(HexView hex, AssetInspectorView panel, string path)
    {
        try { await hex.SetSourceAsync(new MemoryByteSource(await File.ReadAllBytesAsync(path))); }
        catch (Exception ex) when (ex is ObjectDisposedException or OperationCanceledException) { }
        catch (Exception ex) { panel.Body.Children.Add(Label(ex.Message)); }
    }

}
