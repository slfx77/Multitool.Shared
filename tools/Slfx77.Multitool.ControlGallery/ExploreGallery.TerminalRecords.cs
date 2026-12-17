// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Layout;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed partial class RecordInspector
    {
        // A note can also be a regular linked form. Give the terminal reader its own history target.
        private const string NotePrefix = "terminal-note:";

        private static HyperlinkButton TerminalLink(string text, string automationId, Action open)
        {
            var link = new HyperlinkButton
            {
                Content = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap }, Padding = new Thickness(0, 3, 0, 3),
                HorizontalContentAlignment = HorizontalAlignment.Left, HorizontalAlignment = HorizontalAlignment.Left
            };
            AutomationProperties.SetAutomationId(link, "Records.Terminal." + automationId);
            AutomationProperties.SetName(link, text);
            ToolTipService.SetToolTip(link, text);
            link.Click += (_, _) => open();
            return link;
        }

        private HyperlinkButton TerminalLayoutLink(TerminalDocument doc, int index = -1, string? caption = null)
        {
            string text = caption ?? (index < 0 ? "Open terminal layout" : "View result in Layouts");
            var link = TerminalLink(text,
                doc.Id + (index < 0 ? ".Layout" : $".Result.{index + 1}"), () =>
                {
                    if (Owner._tabs.TrySelect("Layouts")) Owner._openTerminal?.Invoke(doc.Id, index);
                });
            if (index >= 0) AutomationProperties.SetName(link, $"{text} · {index + 1}. {MenuTitle(doc.Items[index])}");
            return link;
        }

        private static string TerminalFlags(int? flags, params string[] names)
        {
            if (flags is not { } value) return "Not recorded";
            if (value == 0) return "None";
            var labels = names.Where((_, i) => (value & (1 << i)) != 0).ToList();
            if ((value >> names.Length) != 0) labels.Add("Unknown bits");
            return $"{string.Join(", ", labels)} (0x{value:X2})";
        }

        private static Expander TerminalSection(string name, StackPanel content, bool expanded = false)
        {
            var section = new Expander
            {
                Header = Label(name, "BodyStrongTextBlockStyle"), Content = content, IsExpanded = expanded,
                HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Padding = new Thickness(8, 4, 8, 4), CornerRadius = new CornerRadius(0)
            };
            AutomationProperties.SetName(section, name);
            return section;
        }

        private void TerminalDetails(StackPanel body, TerminalDocument doc, bool linksOnly)
        {
            var source = Owner.TerminalSources!["nv"];
            if (linksOnly) body.Children.Add(TerminalLayoutLink(doc));
            else
            {
                var identity = new StackPanel();
                identity.Children.Add(ExplorePropertyRow.Text("Form ID", doc.Id));
                identity.Children.Add(ExplorePropertyRow.Text("Editor ID", doc.Editor.Length > 0 ? doc.Editor : "—"));
                identity.Children.Add(ExplorePropertyRow.Text("Welcome text", doc.Welcome.Length > 0 ? doc.Welcome : "(none)"));
                identity.Children.Add(ExplorePropertyRow.Text("Hacking", doc.Difficulty));
                identity.Children.Add(ExplorePropertyRow.Text("Flags", TerminalFlags(doc.Flags, "Leveled", "Unlocked",
                    "Alternate Colors", "Hide Welcome Text when displaying Image")));
                // Server type is zero based in the record. The terminal screen displays type + 1.
                identity.Children.Add(ExplorePropertyRow.Text("Server type", doc.Server.ToString()));
                identity.Children.Add(ExplorePropertyRow.Text("Record", "TERM at " + doc.Address));
                body.Children.Add(identity);
                if (doc.Items.Length > 0) body.Children.Add(Label($"MENU ITEMS · {doc.Items.Length}", "ExploreMetadataStyle"));
            }
            for (int index = 0; index < doc.Items.Length; index++)
            {
                var item = doc.Items[index];
                if (linksOnly && item.Note is null && item.Terminal is null) continue;
                var fields = new StackPanel();
                if (!linksOnly)
                {
                    fields.Children.Add(ExplorePropertyRow.Text("Result text", item.Result.Length > 0 ? item.Result : "—"));
                    fields.Children.Add(ExplorePropertyRow.Text("Flags", TerminalFlags(item.Action, "Add Note", "Force Redraw")));
                    fields.Children.Add(ExplorePropertyRow.Text("Conditions", item.Conditions > 0
                        ? $"{item.Conditions} · Not evaluated" : "None"));
                }
                if (item.Terminal is { } child)
                {
                    fields.Children.Add(source.Terminals.FirstOrDefault(t => t.Id == child) is { } next
                        ? new ExplorePropertyRow("Submenu", TerminalLink(next.Title, $"{doc.Id}.Submenu.{index + 1}",
                            () => Owner._openTerminalRecord?.Invoke(child)))
                        : ExplorePropertyRow.Text("Submenu", child));
                }
                if (item.Note is { } id)
                {
                    fields.Children.Add(source.Notes.TryGetValue(id, out var note)
                        ? new ExplorePropertyRow("Note", TerminalLink(note.Name.Length > 0 ? note.Name : id,
                            $"{doc.Id}.Note.{index + 1}", () => Follow(NotePrefix + id)))
                        : ExplorePropertyRow.Text("Note", id));
                }
                fields.Children.Add(TerminalLayoutLink(doc, index));
                var section = TerminalSection($"{index + 1}. {MenuTitle(item)}", fields, !linksOnly && doc.Items.Length <= 2);
                AutomationProperties.SetAutomationId(section, $"Records.Terminal.{doc.Id}.Entry.{index + 1}");
                body.Children.Add(section);
            }

            var places = new StackPanel();
            if (doc.Placements.Length == 0) places.Children.Add(Label("No placements in this master.", "ExploreMetadataStyle"));
            foreach (var place in doc.Placements)
            {
                places.Children.Add(Label(place.Name.Length > 0 ? place.Name : place.Cell ?? "Unknown cell"));
                var cell = place.Cell is null ? "" : " · Cell " + place.Cell;
                places.Children.Add(Label("Reference " + place.Id + cell, "ExploreMetadataStyle"));
            }
            var placements = TerminalSection($"Where placed ({doc.Placements.Length})", places);
            AutomationProperties.SetAutomationId(placements, $"Records.Terminal.{doc.Id}.Placements");
            body.Children.Add(placements);
        }

        private void TerminalNoteDetails(StackPanel body, TerminalSource source, TerminalNote note)
        {
            body.Children.Add(TerminalLink("Back to terminal record", "Back", () => { _target = null; Draw(); }));
            body.Children.Add(Label(note.Name.Length > 0 ? note.Name : note.Id, "ExploreSectionHeadingStyle"));
            body.Children.Add(ExplorePropertyRow.Text("Form ID", note.Id));
            body.Children.Add(ExplorePropertyRow.Text("Editor ID", note.Editor));
            body.Children.Add(ExplorePropertyRow.Text("Type", note.Kind switch
            {
                0 => "Sound", 1 => "Text", 2 => "Image", 3 => "Voice", _ => "Unknown"
            }));
            if (note.Sound is { } sound) body.Children.Add(ExplorePropertyRow.Text("Sound", sound));
            if (note.Topic is { } topic) body.Children.Add(ExplorePropertyRow.Text("Topic", topic));
            var text = Label(note.Text.Length > 0 ? note.Text : "This source has no text to display.");
            text.IsTextSelectionEnabled = true;
            AutomationProperties.SetAutomationId(text, "Records.Terminal.Note." + note.Id);
            body.Children.Add(text);
            body.Children.Add(Label("Referenced by", "BodyStrongTextBlockStyle"));
            foreach (var doc in source.Terminals)
                for (int i = 0; i < doc.Items.Length; i++)
                    if (doc.Items[i].Note == note.Id)
                        body.Children.Add(TerminalLayoutLink(doc, i, $"{doc.Title} · {MenuTitle(doc.Items[i])}"));
        }
    }
}
