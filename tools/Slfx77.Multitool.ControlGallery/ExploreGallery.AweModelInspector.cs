// SPDX-License-Identifier: 0BSD
using System.IO.Compression;
using System.Security.Cryptography;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Layout;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed partial class AweActorPane
    {
        private sealed record ArtworkOutput(string ExportName, string? FilePath, SceneImage? Image = null);
        private readonly List<(Button Button, Func<bool> Available)> _modelButtons = [];
        private ModelDocument? _document;
        private StackPanel? _properties, _results;
        private TextBlock? _checkStatus, _selectionSummary, _exportHeading, _checkHeading;
        private Button? _stopCheck;
        private CancellationTokenSource? _checking;
        private Task _checkTask = Task.CompletedTask;
        private Row? Selected => View.Gallery.ItemsView.SelectedItem as Row;

        private static ArtworkOutput Original(Row row, string root) =>
            new(row.Reference.ExportName, Path.Combine(root, row.Reference.Bytes));

        private void CreateModelInspector()
        {
            Button Add(string id, string label, Action run, Func<bool> available)
            {
                var button = Command(label, run);
                AutomationProperties.SetAutomationId(button, "Awe.Meshes." + id);
                _modelButtons.Add((button, available));
                return button;
            }
            _selectionSummary = Label("", "ExploreMetadataStyle");
            _properties = Column();
            _results = Column();
            _checkStatus = Label("", "ExploreMetadataStyle");
            AutomationProperties.SetAutomationId(_checkStatus, "Awe.Meshes.CheckStatus");
            var run = Add("Inspect", "Check source and GLB", () => _checkTask = CheckModelAsync(),
                () => _checking is null && Selected?.Media?.Model != null);
            _stopCheck = Command("Cancel check", () => _checking?.Cancel());
            _stopCheck.Visibility = Visibility.Collapsed;
            _checkHeading = Label("", "BodyStrongTextBlockStyle");
            _exportHeading = Label("", "BodyStrongTextBlockStyle");
            var checks = Column(_checkHeading,
                Label("Compare the original GRN and preview GLB with their recorded sizes and SHA-256 digests.", "ExploreMetadataStyle"),
                run, _stopCheck, _checkStatus, _results);
            var export = Column(_exportHeading, SourcePlanner(),
                Label("Preview and originals", "BodyStrongTextBlockStyle"),
                Add("Glb", "Export glTF (.glb)", () => SaveModels([Selected!]), () => Selected?.Media?.Model != null),
                Add("Textures", "Export textures (.png)", SaveTextures,
                    () => _document?.Images is { Count: > 0 } images && images.All(i => i.Source is null)),
                Add("Original", "Export original GRN", () => _writing = ExportAsync([Original(Selected!, _originalsRoot)]),
                    () => Selected != null),
                Label("Batch export", "BodyStrongTextBlockStyle"), _selectionSummary,
                Add("Checked", "Export checked GLBs", () => SaveModels(_rows.Where(r => _checked.Contains(r.Reference.Id))),
                    () => _checked.Count != 0), _export,
                Add("All", "Export every model", () => SaveModels(_rows), () => _rows.Length != 0));
            View.Workspace.InspectorContent = new ExploreInspector("Mesh options", "Awe.Meshes",
                ("Details", Column(_inspector, _properties)), ("Export", export), ("Source checks", checks));
            UpdateExport();
        }

        private void UpdateExport()
        {
            bool ready = !_closed && _exporting is null;
            _export.IsEnabled = ready && _checked.Count > 0;
            if (!_models)
            {
                if (!_closed) UpdateActorFooter();
                return;
            }
            _refreshSourcePlan?.Invoke();
            foreach (var (button, available) in _modelButtons)
                button.IsEnabled = ready && available();
            if (_selectionSummary != null)
                _selectionSummary.Text = $"{_rows.Length:N0} models · {_checked.Count:N0} checked";
        }

        private void SetModel(ModelDocument? doc)
        {
            if (!_models || _properties is null) return;
            _checkHeading!.Text = _exportHeading!.Text = Selected?.DisplayName ?? "Select a model";
            _document = doc;
            _properties.Children.Clear();
            if (doc != null && Selected is { } row)
            {
                void Field(string label, long value) =>
                    _properties.Children.Add(ExplorePropertyRow.Text(label, value.ToString("N0")));
                Field("Original bytes", row.Reference.Size);
                Field("Meshes", doc.Meshes.Count);
                Field("Triangles", doc.Meshes.Sum(m => m.Primitives.Sum(p => (long)p.Indices.Count / 3)));
                Field("Skins", doc.Skins.Count);
                Field("Animations", doc.Animations.Count);
                Field("Materials", doc.Materials.Count);
                Field("Textures", doc.Images.Count);
            }
            UpdateExport();
        }

        private void ResetChecks()
        {
            _checking?.Cancel();
            _results?.Children.Clear();
            if (_checkStatus != null) _checkStatus.Text = "";
        }

        private static async Task<(long Size, string Digest)> MeasureSourceAsync(string path, CancellationToken token)
        {
            using var file = File.OpenRead(path);
            using var data = new GZipStream(file, CompressionMode.Decompress);
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var buffer = new byte[65536];
            long size = 0;
            int read;
            while ((read = await data.ReadAsync(buffer, token).ConfigureAwait(false)) != 0)
            {
                hash.AppendData(buffer, 0, read);
                size += read;
            }
            return (size, Convert.ToHexStringLower(hash.GetHashAndReset()));
        }

        private async Task CheckModelAsync()
        {
            if (_checking != null || Selected is not { Media: { Model: { } model } media } row) return;
            using var owner = _checking = new CancellationTokenSource();
            _checkStatus!.Text = "Checking files…";
            _results!.Children.Clear();
            _stopCheck!.Visibility = Visibility.Visible;
            UpdateExport();
            try
            {
                var source = await MeasureSourceAsync(Path.Combine(_originalsRoot, row.Reference.Bytes), owner.Token);
                var glb = await MeasureSourceAsync(Path.Combine(_mediaRoot, model), owner.Token);
                owner.Token.ThrowIfCancellationRequested();
                bool originalOK = source.Size == row.Reference.Size && source.Digest == row.Reference.Sha256 &&
                    source.Digest == media.SourceSha256;
                bool glbOK = glb.Size == media.ModelBytes && glb.Digest == media.ModelSha256;
                void Show(string name, (long Size, string Digest) value, bool valid)
                {
                    _results.Children.Add(ExplorePropertyRow.Text(name, valid ? "Matches" : "Mismatch"));
                    _results.Children.Add(ExplorePropertyRow.Text("Bytes", value.Size.ToString("N0")));
                    var digest = Label(value.Digest, "ExploreMetadataStyle");
                    digest.IsTextSelectionEnabled = true;
                    _results.Children.Add(digest);
                }
                Show("Original GRN", source, originalOK);
                Show("Preview GLB", glb, glbOK);
                _checkStatus.Text = row.DisplayName + (originalOK && glbOK ? " · Both files match" : " · Check failed");
            }
            catch (OperationCanceledException) when (owner.IsCancellationRequested) { }
            catch (Exception e) { if (!owner.IsCancellationRequested) _checkStatus.Text = e.Message; }
            finally
            {
                if (owner.IsCancellationRequested && Selected == row && !_closed)
                    _checkStatus.Text = "Check canceled.";
                _checking = null;
                _stopCheck.Visibility = Visibility.Collapsed;
                UpdateExport();
            }
        }

        private void SaveModels(IEnumerable<Row> rows)
        {
            var files = rows.Where(r => r.Media?.Model is not null).Select(r => new ArtworkOutput(
                Path.ChangeExtension(Path.GetFileName(r.Reference.ArtPath), ".glb"),
                Path.Combine(_mediaRoot, r.Media!.Model!))).ToArray();
            if (files.Length == 0) _feedback.Text = "No GLBs available.";
            else _writing = ExportAsync(files);
        }

        private void SaveTextures()
        {
            if (Selected is not { } row || _document == null) return;
            var invalid = Path.GetInvalidFileNameChars();
            var textures = _document.Images.Select((image, i) =>
            {
                var name = string.Concat(image.Name.Select(c => invalid.Contains(c) ? '_' : c));
                if (name.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) name = name[..^4];
                if (string.IsNullOrWhiteSpace(name)) name = "texture";
                return new ArtworkOutput(Path.Combine(row.DisplayName, $"{i + 1}-{name}.png"), null, image);
            }).ToArray();
            _writing = ExportAsync(textures);
        }
    }
}
