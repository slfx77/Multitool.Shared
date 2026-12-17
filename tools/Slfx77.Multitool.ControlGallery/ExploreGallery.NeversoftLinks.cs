// SPDX-License-Identifier: 0BSD
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Records;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    // The executable sits beside CD. Only loose files under that directory belong to the
    // folder sample. An archive member with the same name is a different asset.
    private sealed record DiscTarget(string Path);

    private sealed class DecodedDisc
    {
        private readonly ILookup<string, string> _names;
        private readonly string _root;

        public DecodedDisc(CdCatalog catalog, string game)
        {
            _root = game + "/";
            _names = catalog.Files.Where(f => f.Size > 0)
                .Select(f => f.Parent == game ? f.Path : f.Loose)
                .OfType<string>()
                .Where(p => p.StartsWith(_root, StringComparison.Ordinal) &&
                    Path.GetExtension(p).ToLowerInvariant() is ".bmp" or ".psx" or ".str" or ".trg")
                .ToLookup(p => Path.GetFileName(p), StringComparer.OrdinalIgnoreCase);
        }

        public RecordSection[] Link(RecordSection[] sections) =>
            sections.Select(s => s with { Fields = s.Fields.Select(f => LinkField(f, false)).ToArray() }).ToArray();

        private RecordField LinkField(RecordField field, bool model)
        {
            if (field.Children.Count > 0)
                return field with { Children = field.Children.Select(f => LinkField(f, field.Name == "Model files")).ToArray() };
            if (!model && field.Name is not ("Geometry file" or "Trigger file" or "Portrait file" or
                "Menu artwork" or "Alternate artwork" or "Movie file" or "Graphic")) return field;

            string name = field.Value.Replace('\\', '/');
            if (model && !Path.HasExtension(name)) name += ".psx";
            IEnumerable<string> candidates = _names[Path.GetFileName(name)];
            if (name.Contains('/'))
                candidates = candidates.Where(p => string.Equals("CD/" + p[_root.Length..], name, StringComparison.OrdinalIgnoreCase));
            if (candidates.Take(2).ToArray() is not [var path]) return field;
            return field with { LinkTarget = new DiscTarget(path), LinkToolTip = "Open in Assets · CD/" + path[_root.Length..] };
        }
    }

    private DiscTarget? _pendingDiscTarget;

    private void OpenDiscFile(DiscTarget target)
    {
        _pendingDiscTarget = target;
        _shell.Navigation.SelectedItem = _explore.NavigationItems.Single(item => item.Tag is "assets");
    }

    private void RevealPendingFile()
    {
        if (_pendingDiscTarget is not { } target || _neversoftFiles is not { Ready: true } pane) return;
        _pendingDiscTarget = null;
        pane.Reveal(target);
    }

    private sealed partial class NeversoftFilesPane
    {
        public bool Ready => _all.Length > 0;

        public void Reveal(DiscTarget target)
        {
            if (_closed) return;
            var tile = _all.FirstOrDefault(t => t.Reference.Path == target.Path);
            if (tile is null)
            {
                _feedback.Text = "The linked file is unavailable in this sample.";
                return;
            }
            string root = target.Path[..target.Path.IndexOf('/')];
            if (_root != root) Open(root);
            Enter(tile.Reference.Parent, tile);
            if (_tiles.ViewMode == BrowserViewMode.Thumbnails)
                _tiles.ItemsView.ScrollIntoView(tile);
        }
    }
}
