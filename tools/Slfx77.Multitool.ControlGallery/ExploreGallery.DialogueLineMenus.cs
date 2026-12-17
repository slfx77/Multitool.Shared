// SPDX-License-Identifier: 0BSD
using System.Text.RegularExpressions;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Dialogue.Lines;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Tables;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    // Keep topic boundaries and authored numbers when changing the index on the left.
    private static ResponseTopic[] GroupResponses(ResponseTopic[] topics, string mode)
    {
        if (mode == "Topics") return topics;
        var groups = new List<ResponseTopic>();
        foreach (var topic in topics)
        {
            var index = topic.Rows.SelectMany(line => Keys(line).Select(key => (key, line)));
            foreach (var group in index.GroupBy(pair => pair.key, StringComparer.OrdinalIgnoreCase))
                groups.Add(topic with { Scope = group.Key, Rows = group.Select(pair => pair.line).ToArray() });

            IEnumerable<string> Keys(ResponseLine line)
            {
                if (mode == "Speakers") return [line.Speaker];
                if (mode == "Quests") return [string.IsNullOrWhiteSpace(topic.Quest) ? "No quest shown" : topic.Quest];
                // Classic lines can test a journal in conditions and update it in a result script.
                var text = string.Join("\n", line.Notes.Append(line.Script ?? ""));
                return Regex.Matches(text, @"\bJournal:?\s+""?(?<name>[A-Za-z_][A-Za-z0-9_]*)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)
                    .Select(m => m.Groups["name"].Value)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .DefaultIfEmpty("No journal shown");
            }
        }
        return groups.OrderBy(t => t.Scope, StringComparer.OrdinalIgnoreCase)
            .ThenBy(t => t.Name, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    private void ConfigureLineMenus(DropDownButton order, DropDownButton columns,
        ItemTableBinding<ConversationLinesRow> binding, IEnumerable<TableColumn<ConversationLinesRow>> available,
        bool story)
    {
        var sorts = new MenuFlyout();
        var checks = new Dictionary<string, ToggleMenuFlyoutItem>();
        if (story) AddOrder(ConversationLinesColumns.StoryOrderId, "Story order");
        AddOrder(ConversationLinesColumns.NumberId, story ? "Game check order" : "Source order");
        void AddOrder(string key, string label)
        {
            var option = new ToggleMenuFlyoutItem { Text = label };
            AutomationProperties.SetAutomationId(option, "Dialogue.Lines.Order." + key);
            option.Click += (_, _) =>
            {
                binding.SetColumnHidden(key, false);
                binding.SetSort(new TableSort(key, true));
                ShowSort();
            };
            checks.Add(key, option);
            sorts.Items.Add(option);
        }

        void ShowSort()
        {
            order.Content = "Order";
            foreach (var pair in checks)
            {
                bool selected = binding.Sort.Ascending && binding.Sort.ColumnId == pair.Key;
                pair.Value.IsChecked = selected;
                if (selected) order.Content = pair.Value.Text;
            }
        }
        order.Flyout = sorts;
        binding.SortChanged += (_, _) => ShowSort();
        ShowSort();

        var options = new MenuFlyout();
        foreach (var column in available.Where(c => c.Visible))
        {
            var item = new ToggleMenuFlyoutItem
            {
                Text = _localization.Language.Catalog.GetString(column.CaptionKey),
                IsEnabled = column.Id != ConversationLinesColumns.LineId
            };
            AutomationProperties.SetAutomationId(item, "Dialogue.Lines.Column." + column.Id);
            item.Click += (_, _) => binding.SetColumnHidden(column.Id, !item.IsChecked);
            options.Opening += (_, _) => item.IsChecked = !binding.HiddenColumns.Contains(column.Id);
            options.Items.Add(item);
        }
        columns.Flyout = options;
    }
}
