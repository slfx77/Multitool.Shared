// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Automation;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    // Shared presentation only. Source-specific eligibility and names belong to each sample.
    private sealed class CheckedOutputReview
    {
        private readonly TextBlock _count = Label("", "ExploreMetadataStyle");
        private readonly TextBlock _note = Label("", "ExploreMetadataStyle");
        private readonly StackPanel _queue = new() { Spacing = 5 };
        private readonly Button _preview = new() { Content = "Review output" };
        private readonly ScrollViewer _scroll;
        private (string Name, string Summary, string Output)[] _rows = [];
        private bool _expanded;
        public StackPanel Panel { get; }

        public CheckedOutputReview(string prefix, string title, UIElement options)
        {
            AutomationProperties.SetAutomationId(_count, prefix + ".Count");
            AutomationProperties.SetAutomationId(_preview, prefix);
            _preview.Click += (_, _) => { _expanded = !_expanded; Render(); };
            _scroll = new ScrollViewer { Content = _queue, MaxHeight = 152 };
            Panel = Column(Label(title, "ExploreSectionHeadingStyle"), _count, _scroll, options, _preview, _note);
        }

        public void Show((string Name, string Summary, string Output)[] rows, int hidden, bool canReview)
        {
            _rows = rows;
            _count.Text = rows.Length == 0 ? "Check items in the browser." :
                $"{rows.Length} checked" + (hidden > 0 ? $" · {hidden} hidden by search" : "");
            _preview.IsEnabled = rows.Length > 0 && canReview;
            if (!_preview.IsEnabled) _expanded = false;
            Render();
        }

        private void Render()
        {
            _scroll.Visibility = _rows.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            _queue.Children.Clear();
            foreach (var row in _rows)
                _queue.Children.Add(Label(row.Name + " · " + (_expanded ? row.Output : row.Summary)));
            _preview.Content = _expanded ? "Back to selection" : "Review output";
            _note.Text = _expanded ? "Concept preview. No files will be written." : "Select at least one format.";
            _note.Visibility = _expanded || (_rows.Length > 0 && !_preview.IsEnabled) ? Visibility.Visible : Visibility.Collapsed;
        }
    }
}
