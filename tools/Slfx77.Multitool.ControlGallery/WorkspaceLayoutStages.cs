// SPDX-License-Identifier: 0BSD
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.WinUI.Layouts;
using Windows.UI;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>One screen of a terminal: its menu (item zero) or a page of what an entry shows.</summary>
internal sealed record WorkspaceTerminalPage(int Item, int Number, int Count, string Text);

/// <summary>Draws New Vegas's documents from the concept's rows.</summary>
internal static class WorkspaceLayoutStages
{
    // A terminal shows 15 lines of 62 characters.
    private const int Columns = 62;
    private const int Lines = 15;
    private static readonly GameTextColors Green = new(Rgb(33, 231, 121), Rgb(15, 28, 21), Rgb(55, 64, 58), Rgb(120, 189, 148), Rgb(29, 57, 43), Rgb(139, 248, 180));
    private static readonly GameTextColors Amber = new(Rgb(255, 182, 66), Rgb(26, 20, 7), Rgb(74, 60, 28), Rgb(200, 154, 78), Rgb(58, 44, 16), Rgb(255, 213, 138));

    /// <summary>A terminal's screens in order: the menu, then every page of every entry.</summary>
    /// <param name="terminal">The terminal's row.</param>
    /// <param name="noteText">Finds a note's text by its form ID.</param>
    internal static List<WorkspaceTerminalPage> Pages(JsonElement terminal, Func<uint, string> noteText)
    {
        List<WorkspaceTerminalPage> pages = [new(0, 1, 1, string.Empty)];
        int item = 0;
        foreach (var entry in terminal[6].EnumerateArray())
        {
            item++;
            var parts = Split(Has(entry[2]) ? noteText(entry[2].GetUInt32()) : string.Empty);
            for (int i = 0; i < parts.Count; i++) pages.Add(new WorkspaceTerminalPage(item, i + 1, parts.Count, parts[i]));
        }
        return pages;
    }

    internal static GameTextScreen Terminal(string header, JsonElement terminal, WorkspaceTerminalPage page, Action<int> open)
    {
        var screen = new GameTextScreen(Green, Columns);
        screen.AddTitle(header);
        var menu = terminal[6].EnumerateArray().ToArray();
        if (page.Item == 0)
        {
            if (terminal[4].GetString()?.TrimEnd() is { Length: > 0 } welcome) screen.AddText(welcome, 15);
            if (menu.Length == 0) screen.AddText("No menu entries");
            for (int i = 0; i < menu.Length; i++)
            {
                int item = i + 1, conditions = menu[i][4].GetInt32();
                screen.AddChoice(Caption(menu[i]), () => open(item), conditions > 0, conditions == 0 ? null : conditions == 1 ? "1 condition" : $"{conditions:N0} conditions");
            }
            return screen;
        }
        var entry = menu[page.Item - 1];
        string result = entry[1].GetString() ?? string.Empty;
        screen.AddText("> " + Caption(entry), 15);
        if (result.Length > 0) screen.AddText(result);
        if (Has(entry[2])) screen.AddText(page.Text.Length > 0 ? page.Text : "No text in this note.");
        else if (result.Length == 0 && !Has(entry[3])) screen.AddText("No result text.");
        return screen;
    }

    internal static GameTextScreen Note(string title, JsonElement note, bool playing, Action play)
    {
        var screen = new GameTextScreen(Amber);
        screen.AddTitle(title);
        string type = note[3].GetString()!, text = note[4].GetString() ?? string.Empty;
        if (type == "Text") screen.AddText(text.Length > 0 ? text : "No text in this note.");
        else if (type == "Image") screen.AddText("Image note");
        else
        {
            screen.AddChoice(playing ? "Stop" : "Play holotape", play);
            screen.AddText(type == "Voice" ? "Voice recording." : "Sound recording.");
            if (text.Length > 0) screen.AddText(text);
        }
        return screen;
    }

    internal static GameFrame Book(string title, JsonElement book)
    {
        var frame = new GameFrame();
        string text = book[7].GetString() ?? string.Empty;
        frame.AddCentered(new GameBookPage(title, text == book[2].GetString() ? null : text, "No pages"), .7, 460, 4d / 3);
        return frame;
    }

    internal static GameFrame Message(JsonElement message, Action<int, int> press)
    {
        var frame = new GameFrame();
        string text = message[3].GetString() is { Length: > 0 } words ? words : "(no text)";
        if (!Has(message[4]))
        {
            frame.AddText(Amber, text, VerticalAlignment.Top, .06, .46);
            return frame;
        }
        var box = new GameMessageBox(Amber, message[2].GetString()?.Trim(), text);
        var buttons = message[8].EnumerateArray().Select(static button => (Text: button[0].GetString(), Conditional: Has(button[1]))).ToArray();
        if (buttons.Length == 0) buttons = [("OK", false)];
        for (int i = 0; i < buttons.Length; i++)
        {
            var (name, conditional) = buttons[i];
            int number = i + 1;
            box.AddButton(string.IsNullOrEmpty(name) ? "(untitled)" : name, () => press(number, buttons.Length), conditional, conditional ? "Has conditions" : null);
        }
        frame.AddCentered(box, .74, 560);
        return frame;
    }

    internal static GameFrame LoadScreen(JsonElement screen, ImageSource? picture)
    {
        var frame = new GameFrame();
        if (picture is not null) frame.AddPicture(picture);
        else
            frame.AddCentered(new TextBlock
            {
                Text = screen[2].GetString() is { Length: > 0 } path ? path : "No picture named", Style = (Style)Application.Current.Resources["ExplorePropertyLabelStyle"],
                TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap
            }, .9, double.PositiveInfinity);
        if (screen[3].GetString() is { Length: > 0 } text) frame.AddText(Amber, text, VerticalAlignment.Bottom, .07, .44, shaded: true);
        return frame;
    }

    internal static string Caption(JsonElement entry) => entry[0].GetString() is { Length: > 0 } text ? text : "Untitled entry";

    internal static bool Has(JsonElement cell) => cell.ValueKind == JsonValueKind.True || (cell.ValueKind == JsonValueKind.Number && cell.GetUInt32() != 0);

    private static Color Rgb(byte red, byte green, byte blue) => Color.FromArgb(255, red, green, blue);

    private static List<string> Split(string text)
    {
        List<string> lines = [];
        foreach (string source in text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n'))
        {
            string line = source;
            while (line.Length > Columns)
            {
                int space = line.LastIndexOf(' ', Columns), end = space > 0 ? space : Columns;
                lines.Add(line[..end]);
                line = line[end..].TrimStart(' ');
            }
            lines.Add(line);
        }
        return [.. lines.Chunk(Lines).Select(static part => string.Join('\n', part))];
    }
}
