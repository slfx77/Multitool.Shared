// SPDX-License-Identifier: 0BSD
using System.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Presentation.DataTabs;
using Slfx77.Multitool.WinUI.Data;
using Slfx77.Multitool.WinUI.Localization;
using Windows.ApplicationModel.DataTransfer;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    // The source facts and totals describe the entire input even while the count cards are filtered.
    private sealed class OverviewSample
    {
        private readonly OverviewView _overview = new();
        private readonly TextBox _search = new() { PlaceholderText = "Find in counts", MinWidth = 0, MaxWidth = 340 };
        private readonly TextBlock _status = Label("", "ExploreMetadataStyle");
        private readonly StackPanel _actions = new() { Orientation = Orientation.Horizontal, Spacing = 8 };
        private readonly LocalizationController _localization;
        private OverviewFact[] _facts = [];
        private OverviewGroup[] _groups = [];
        private DocumentText? _totals;

        public Grid View { get; }

        public OverviewSample(LocalizationController localization)
        {
            _localization = localization;
            _overview.Initialize(localization);
            var copy = new Button { Content = "Copy summary" };
            AutomationProperties.SetAutomationId(copy, "Data.Overview.Copy");
            AutomationProperties.SetAutomationId(_search, "Data.Overview.Search");
            AutomationProperties.SetName(_search, _search.PlaceholderText);
            AutomationProperties.SetAutomationId(_status, "Data.Overview.Status");
            ToolTipService.SetToolTip(copy, "Copy all facts and counts, including hidden rows");
            copy.Click += (_, _) => Copy();
            _actions.Children.Add(copy);
            _search.TextChanged += (_, _) => Filter();
            _status.VerticalAlignment = VerticalAlignment.Center;
            var bar = new Grid { Margin = new Thickness(16, 12, 16, 0), ColumnSpacing = 12 };
            bar.ColumnDefinitions.Add(new ColumnDefinition { MaxWidth = 340 });
            bar.ColumnDefinitions.Add(new ColumnDefinition());
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(_status, 1);
            Grid.SetColumn(_actions, 2);
            bar.Children.Add(_search);
            bar.Children.Add(_status);
            bar.Children.Add(_actions);
            View = WithToolbar(bar, _overview);
            View.RowSpacing = 0;
        }

        public void SetSource(OverviewFact[] facts, OverviewGroup[] groups, DocumentText? totals = null)
        {
            _facts = facts;
            _groups = groups;
            _totals = totals;
            _overview.SetFacts(facts);
            _search.Visibility = groups.Any(g => OverviewLayout.ShownCounts(g).Count > 0)
                ? Visibility.Visible : Visibility.Collapsed;
            Reset();
        }

        public void AddRecordMenu(MenuFlyout menu)
        {
            var button = new DropDownButton { Content = "Open records", Flyout = menu };
            AutomationProperties.SetAutomationId(button, "Data.Overview.OpenRecords");
            _actions.Children.Insert(0, button);
        }

        public void Reset()
        {
            if (_search.Text.Length == 0)
            {
                Filter();
            }
            else
            {
                _search.Text = "";
            }
        }

        private void Filter()
        {
            var query = _search.Text.Trim();
            var catalog = _localization.Language.Catalog;
            bool Matches(string value) => value.Contains(query, StringComparison.OrdinalIgnoreCase);
            var groups = _groups;
            if (query.Length > 0)
            {
                groups = _groups.Select(group => Matches(group.Title.Resolve(catalog)) ? group : group with
                {
                    Counts = group.Counts.Where(row => Matches(row.Label.Resolve(catalog))
                        || Matches(row.Count.ToString(catalog.Culture))
                        || Matches(row.Count.ToString("N0", catalog.Culture))).ToArray()
                }).ToArray();
            }
            _overview.SetGroups(groups, _totals, formatProvider: null);
            var found = groups.Sum(g => OverviewLayout.ShownCounts(g).Count);
            _status.Text = query.Length == 0 ? "" : found switch
            {
                0 => "No matching counts",
                1 => "1 matching count",
                _ => $"{found} matching counts"
            };
        }

        private void Copy()
        {
            var catalog = _localization.Language.Catalog;
            var text = new StringBuilder();
            foreach (var fact in _facts)
            {
                text.Append(fact.Label.Resolve(catalog)).Append('\t').AppendLine(fact.Value);
            }
            if (_totals is not null)
            {
                text.AppendLine().AppendLine(_totals.Resolve(catalog));
            }
            foreach (var group in _groups)
            {
                var rows = OverviewLayout.ShownCounts(group);
                if (rows.Count == 0)
                {
                    continue;
                }
                text.AppendLine().AppendLine(group.Title.Resolve(catalog));
                foreach (var row in rows)
                {
                    text.Append(row.Label.Resolve(catalog)).Append('\t').AppendLine(row.Count.ToString("N0", catalog.Culture));
                }
            }
            try
            {
                var package = new DataPackage();
                package.SetText(text.ToString().TrimEnd());
                Clipboard.SetContent(package);
                _status.Text = "Copied full summary";
            }
            catch (Exception error) { _status.Text = error.Message; }
        }
    }
}
