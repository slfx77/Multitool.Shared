// SPDX-License-Identifier: 0BSD
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Workspaces;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>The voice file of a line in an AWE folder: facts, player, export command and what is known about the match.</summary>
internal sealed class WorkspaceVoiceFile(LocalizationController localization) : IAsyncDisposable
{
    private WorkspaceVoice? _voice;

    public async ValueTask DisposeAsync()
    {
        if (_voice is not null) await _voice.DisposeAsync();
    }

    /// <summary>The match's state for a heading, its color and its hover text.</summary>
    internal static (string Text, TableStatusSeverity Severity, string? Hint) State(JsonElement line) => Value(line, "status") switch
    {
        "Matched" => ("Matched", TableStatusSeverity.Success, null),
        "Missing" => ("Missing", TableStatusSeverity.Warning, "No voice file was found at the expected path."),
        "Ambiguous" => ("Ambiguous", TableStatusSeverity.Warning, "Several lines or voice files share this reference."),
        _ => (string.Empty, TableStatusSeverity.None, null)
    };

    /// <summary>The section's controls for one line. The recording keeps its player between lines.</summary>
    internal UIElement[] Items(JsonElement line)
    {
        if (State(line).Text.Length == 0) return [PanelRow.Note("No voice file.")];
        JsonElement[] files = [.. line.GetProperty("candidates").EnumerateArray()];
        bool matched = Value(line, "status") == "Matched" && files.Length == 1;
        List<UIElement> items =
        [
            PanelRow.Facts([("Speaker", Value(line, "speaker")),
                .. files.Length == 0 ? [("Expected", Value(line, "expectedPath"))]
                    : files.Select(file => ("File", matched ? Path.GetFileName(Value(file, "path")) : Value(file, "path")))])
        ];
        if (!matched) return [.. items];
        _voice ??= WorkspaceVoice.Create(localization, 4.7);
        (_voice.View.Parent as Panel)?.Children.Remove(_voice.View);
        items.Add(_voice.View);
        items.Add(new Button { Content = "Export matched voice…" });
        return [.. items];
    }

    /// <summary>What the search for the file found, folded.</summary>
    internal static PanelSection Details(JsonElement line)
    {
        List<(string, string)> facts = [("Status", Value(line, "status"))];
        Add("Expected path", Value(line, "expectedPath"));
        foreach (var file in line.GetProperty("candidates").EnumerateArray())
        {
            Add("Original path", Value(file, "path"));
            Add("Origin", Value(file, "origin"));
            if (file.TryGetProperty("bytes", out var bytes) && bytes.ValueKind == JsonValueKind.Number) facts.Add(("Bytes", $"{bytes.GetInt64():N0}"));
            Add("SHA-256", Value(file, "sha256"));
        }
        Add("Reason", Value(line, "reason"));
        return new PanelSection("Source details", folds: true, open: false, PanelRow.Facts([.. facts]));

        void Add(string name, string value)
        {
            if (value.Length > 0) facts.Add((name, value));
        }
    }

    private static string Value(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : string.Empty;
}
