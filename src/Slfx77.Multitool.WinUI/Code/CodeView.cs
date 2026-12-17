// SPDX-License-Identifier: 0BSD
using System.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Code;
using Slfx77.Multitool.WinUI.Styles;
using Windows.ApplicationModel.DataTransfer;

namespace Slfx77.Multitool.WinUI.Code;

/// <summary>Monospaced text that can be selected, with the colors of its language and links on the names of records.</summary>
public sealed partial class CodeView : UserControl
{
    // Beyond this length one plain text is drawn: thousands of colored pieces would hold up the page.
    private const int ColoredLimit = 200_000;
    private const int TabWidth = 4;
    private readonly TextBlock _text = new()
    {
        FontFamily = new FontFamily("Consolas"),
        FontSize = 13,
        LineHeight = 19.5,
        TextWrapping = TextWrapping.NoWrap,
        IsTextSelectionEnabled = true
    };
    private readonly Border _frame;
    private CodeLanguage _language;
    private Func<string, CodeLink?>? _links;

    /// <summary>Creates an empty view; long lines and long texts scroll inside it.</summary>
    public CodeView()
    {
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        Content = _frame = new Border
        {
            Child = new ScrollViewer
            {
                Content = _text,
                HorizontalScrollMode = ScrollMode.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                VerticalScrollMode = ScrollMode.Auto,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto
            }
        };
        ActualThemeChanged += (_, _) => Draw();
    }

    /// <summary>Raised with the link's target when the person opens a name.</summary>
    public event EventHandler<object>? LinkInvoked;

    /// <summary>Whether the code stands in a frame of its own, for a page that is nothing but the code.</summary>
    public bool ShowsFrame
    {
        get => _frame.BorderThickness.Left > 0;
        init
        {
            if (!value)
            {
                return;
            }
            (_frame.BorderThickness, _frame.CornerRadius, _frame.Padding) = (new Thickness(1), new CornerRadius(6), new Thickness(10, 8, 0, 0));
            _frame.Paint(Border.BorderBrushProperty, "ExploreDividerBrush").Paint(Border.BackgroundProperty, "ExploreBarBrush");
            _text.Margin = new Thickness(0, 0, 10, 8);
        }
    }

    /// <summary>The text as it was given, with its own line endings and tabs.</summary>
    public string Code { get; private set; } = string.Empty;

    /// <summary>Shows a text.</summary>
    /// <param name="code">The text.</param>
    /// <param name="language">Its language.</param>
    /// <param name="links">Finds the record a word names, or null when nothing links.</param>
    public void Show(string code, CodeLanguage language = CodeLanguage.Text, Func<string, CodeLink?>? links = null)
    {
        ArgumentNullException.ThrowIfNull(code);
        (Code, _language, _links) = (code, language, links);
        Draw();
    }

    /// <summary>Puts a text on the clipboard.</summary>
    /// <param name="code">The text.</param>
    public static void Copy(string code)
    {
        ArgumentNullException.ThrowIfNull(code);
        var package = new DataPackage();
        package.SetText(code);
        Clipboard.SetContent(package);
    }

    private void Draw()
    {
        _text.Inlines.Clear();
        if (_language == CodeLanguage.Text || Code.Length > ColoredLimit)
        {
            _text.Text = Code.Contains('\t', StringComparison.Ordinal) ? Untab(Code) : Code;
            return;
        }
        var colors = new CodeColors(this);
        int column = 0;
        foreach (var token in CodeTokenizer.Tokenize(Code, _language, word => _links?.Invoke(word) is not null))
        {
            string piece = Code.Substring(token.Start, token.Length);
            if (token.Kind == CodeTokenKind.Reference && _links?.Invoke(piece) is { } link)
            {
                var name = new Hyperlink { Foreground = colors.Of(CodeTokenKind.Reference) };
                name.Inlines.Add(new Run { Text = piece });
                name.Click += (_, _) => LinkInvoked?.Invoke(this, link.Target);
                if (link.ToolTip is { } tip)
                {
                    ToolTipService.SetToolTip(name, tip);
                }
                _text.Inlines.Add(name);
                column += piece.Length;
                continue;
            }
            bool more = false;
            foreach (var line in piece.AsSpan().EnumerateLines())
            {
                if (more)
                {
                    _text.Inlines.Add(new LineBreak());
                    column = 0;
                }
                more = true;
                if (line.IsEmpty)
                {
                    continue;
                }
                var run = new Run { Text = Untab(line, ref column) };
                if (colors.Of(token.Kind) is { } color)
                {
                    run.Foreground = color;
                }
                if (token.Kind == CodeTokenKind.Comment)
                {
                    run.FontStyle = Windows.UI.Text.FontStyle.Italic;
                }
                _text.Inlines.Add(run);
            }
        }
    }

    private static string Untab(string code)
    {
        var text = new StringBuilder(code.Length + code.Length / 8);
        foreach (var line in code.AsSpan().EnumerateLines())
        {
            int column = 0;
            text.Append(Untab(line, ref column)).Append('\n');
        }
        return text.ToString(0, text.Length - 1);
    }

    // The platform's tab stops are wider than the four characters script editors use.
    private static string Untab(ReadOnlySpan<char> line, ref int column)
    {
        if (!line.Contains('\t'))
        {
            column += line.Length;
            return line.ToString();
        }
        var text = new StringBuilder(line.Length + TabWidth * 4);
        foreach (char c in line)
        {
            int width = c == '\t' ? TabWidth - column % TabWidth : 1;
            text.Append(c == '\t' ? ' ' : c, width);
            column += width;
        }
        return text.ToString();
    }
}
