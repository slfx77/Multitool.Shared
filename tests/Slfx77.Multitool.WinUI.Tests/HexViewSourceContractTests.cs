// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see Documents/Hex/NOTICE.md in WinUI for source provenance.

using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Slfx77.Multitool.WinUI.Documents.Hex;
using Xunit;

namespace Slfx77.Multitool.WinUI.Tests;

/// <summary>
///     Pins the rules every file of the WinUI project's Documents/Hex folder keeps, read as text from the sources
///     embedded into this assembly (never compiled here): no partial type, no application namespace, every on-screen
///     string from a HexView or AssetContent key that the en-US catalog holds, every automation id under the host's
///     prefix, the offset box and the match status on the layout's offset base, no color stated in code, only theme
///     brushes in Styles/HexViewStyles.xaml, and colors that stay right under a Windows contrast theme.
/// </summary>
/// <remarks>
///     Each check is a function over source text with its comments removed and its string literals numbered, so prose
///     in a comment never trips a check and a literal is judged by where it is used. TheScansSeeWhatTheyLookFor gives
///     the first scans a near miss each, and every later test carries its own, which proves each scan sees what it
///     looks for. Once BMT hosts the Shared view (HEX-3), BMT's HexViewThemeSourceContractTests retires and these
///     checks cover the view's theming, its two contrast theme checks of BMT 905ea8818 included.
/// </remarks>
public sealed class HexViewSourceContractTests
{
    private const string SourcePrefix = "HexSource.";
    private const string CatalogResource = "HexStrings.en-US.json";
    private const string StylesResource = "HexViewStyles.xaml";
    private const string PrefixName = "automationPrefix";
    private const string ContrastAdjustment = "HighContrastAdjustment";
    private const string SystemColorsListen = "_systemColors.ColorValuesChanged += OnSystemColorsChanged;";
    private const string SystemColorsRelease = "_systemColors.ColorValuesChanged -= OnSystemColorsChanged;";
    private const string SystemColorsHandler = "private void OnSystemColorsChanged(";

    private static readonly XName XamlKey = XName.Get("Key", "http://schemas.microsoft.com/winfx/2006/xaml");

    private static readonly TimeSpan MatchTimeout = TimeSpan.FromSeconds(2);

    private static readonly Regex Partial = new(@"\bpartial\b", RegexOptions.CultureInvariant, MatchTimeout);

    private static readonly Regex ApplicationName = new(
        @"\b(?:BethesdaMultitool|AweMultitool|NeversoftMultitool|OregonTrailViewer)\b",
        RegexOptions.CultureInvariant, MatchTimeout);

    /// <summary>A display property set to a string literal, in a statement or an object initializer.</summary>
    private static readonly Regex LiteralAssignment = new(
        @"\b(?<property>Text|Content|PlaceholderText|Header)\s*=\s*""(?<number>\d+)""",
        RegexOptions.CultureInvariant, MatchTimeout);

    /// <summary>An argument that is one string literal and nothing else.</summary>
    private static readonly Regex WholeLiteral = new(@"^""(?<number>\d+)""$", RegexOptions.CultureInvariant,
        MatchTimeout);

    /// <summary>
    ///     A string literal used as an indexer key, such as an exception's Data entry: data, not a catalog key.
    /// </summary>
    private static readonly Regex IndexerLiteral = new(@"\[\s*""(?<number>\d+)""\s*\]",
        RegexOptions.CultureInvariant, MatchTimeout);

    /// <summary>The shape of a key of the two catalog groups the view reads.</summary>
    private static readonly Regex CatalogKey = new(@"^(?:HexView|AssetContent)\.[A-Za-z0-9]+(?:\.[A-Za-z0-9]+)*$",
        RegexOptions.CultureInvariant, MatchTimeout);

    /// <summary>An argument that uses the host's automation prefix.</summary>
    private static readonly Regex PrefixUse = new(@"\bautomationPrefix\b", RegexOptions.CultureInvariant,
        MatchTimeout);

    /// <summary>A color stated in code: FromArgb with a number, or a named color other than Transparent.</summary>
    private static readonly Regex LiteralColor = new(
        @"FromArgb\(\s*(?:0x|\d)" +
        @"|(?<![\w.])Colors\.(?!Transparent\b)\w+" +
        @"|\b(?:Microsoft|Windows)\.UI\.Colors\.(?!Transparent\b)\w+",
        RegexOptions.CultureInvariant, MatchTimeout);

    /// <summary>A color written as a hexadecimal string, such as "#FF1E1E1E".</summary>
    private static readonly Regex HexColor = new(@"^#(?:[0-9A-Fa-f]{3,4}|[0-9A-Fa-f]{6}|[0-9A-Fa-f]{8})$",
        RegexOptions.CultureInvariant, MatchTimeout);

    /// <summary>Calls whose second argument is shown or read aloud as it is.</summary>
    private static readonly string[] DisplayCalls =
        ["ToolTipService.SetToolTip", "AutomationProperties.SetName", "AutomationProperties.SetHelpText"];

    /// <summary>The HexViewStrings calls that take a catalog key, and the key's argument position.</summary>
    private static readonly (string Name, int Position)[] KeyArguments =
        [("HexViewStrings.Bind", 3), ("HexViewStrings.BindChoice", 2), ("HexViewStrings.Identify", 4)];

    /// <summary>
    ///     The arguments of the toolbar's text before any source is shown (offset 0, no base): the one Format call that
    ///     may state its base.
    /// </summary>
    private static readonly string[] NoSourceOffset = ["0", "offsetBase: 0"];

    /// <summary>The brush properties a style or element may set only to a theme resource or Transparent.</summary>
    private static readonly string[] BrushProperties = ["Background", "Foreground", "BorderBrush", "Fill", "Stroke"];

    /// <summary>
    ///     Catches a broken wildcard that embeds nothing, which would let every check below pass on no files.
    /// </summary>
    [Fact]
    public void TheViewsSourcesAreEmbedded()
    {
        var sources = Sources();
        var files = sources.Select(static source => source.File).ToArray();

        Assert.Contains("HexView.cs", files);
        Assert.Contains("HexKeyboardRouter.cs", files);
        Assert.Contains("HexViewStrings.cs", files);
        Assert.All(sources, static source =>
            Assert.StartsWith("// SPDX-License-Identifier: 0BSD", source.Text, StringComparison.Ordinal));
    }

    /// <summary>
    ///     Catches a partial part (the owner's rule for every repository) or an application's name in Shared code.
    /// </summary>
    [Fact]
    public void NoPartialTypeAndNoApplicationName()
    {
        Assert.Empty(Sources().SelectMany(static source => StructureFailures(source.File, source.Text)));
    }

    /// <summary>
    ///     Catches English text put on screen directly, a key outside the HexView and AssetContent groups, and a key
    ///     the en-US catalog lacks, which the catalog would show as the raw key.
    /// </summary>
    [Fact]
    public void OnScreenTextComesFromCatalogKeys()
    {
        var catalog = CatalogKeys();

        Assert.Empty(Sources().SelectMany(source => TextFailures(source.File, source.Text, catalog)));
    }

    /// <summary>
    ///     Catches an automation id that ignores the host's prefix, which would break AWE's "Archive.Contents" ids.
    /// </summary>
    [Fact]
    public void AutomationIdsCarryTheHostsPrefix()
    {
        Assert.Empty(Sources().SelectMany(static source => AutomationFailures(source.File, source.Text)));
    }

    /// <summary>
    ///     Catches a color stated in code, which would follow neither the theme nor High Contrast, and a style that
    ///     sets a brush property to anything but a theme resource or Transparent.
    /// </summary>
    [Fact]
    public void ColorsComeFromThePaletteAndThemeBrushes()
    {
        Assert.Empty(Sources().SelectMany(static source => ColorFailures(source.File, source.Text)));
        Assert.Empty(StyleFailures(Styles()));
    }

    /// <summary>
    ///     Catches an offset box that ignores the layout's offset base: a slice shown with its dump offsets would take
    ///     and show source offsets while its offset column shows dump offsets. Every HexOffsetInput.TryParse call
    ///     passes the layout's base as its third argument, every Format call passes a base (in HexToolbar.ShowOffset
    ///     its offsetBase parameter; only the toolbar's no-source text states 0), and the view gives the toolbar the
    ///     layout's base. Near misses: the base-less overloads, and a stated 0 in place of layout.OffsetBase.
    /// </summary>
    [Fact]
    public void TheOffsetBoxUsesTheLayoutsOffsetBase()
    {
        const string baseLess = """
            var accepted = HexOffsetInput.TryParse(_toolbar.OffsetText, length, out var offset);
            _offset.Text = HexOffsetInput.Format(offset);
            """;
        const string statedZero = """
            var accepted = HexOffsetInput.TryParse(_toolbar.OffsetText, layout.Length, 0, out var offset);
            _toolbar.ShowOffset(_navigator.Offset, 0);
            _offset.Text = HexOffsetInput.Format(offset, 0);
            _offset.Text = HexOffsetInput.Format(0, offsetBase: 0);
            """;
        string[] baseLessFailures =
            ["Demo.cs reads an offset without the offset base", "Demo.cs shows an offset without the offset base"];
        string[] statedZeroFailures =
        [
            "Demo.cs reads an offset without the offset base", "Demo.cs shows an offset without the offset base",
            "Demo.cs gives the toolbar an offset without the offset base"
        ];
        var view = Mask(SourceText("HexView.cs")).Code;

        Assert.NotEmpty(Calls(view, "HexOffsetInput.TryParse"));
        Assert.NotEmpty(Calls(view, "_toolbar.ShowOffset"));
        Assert.NotEmpty(Calls(Mask(SourceText("HexToolbar.cs")).Code, "HexOffsetInput.Format"));
        Assert.Empty(Sources().SelectMany(static source => OffsetBaseFailures(source.File, source.Text)));
        Assert.Equal(baseLessFailures, OffsetBaseFailures("Demo.cs", baseLess));
        Assert.Equal(statedZeroFailures, OffsetBaseFailures("Demo.cs", statedZero));
    }

    /// <summary>
    ///     Catches a match status that names the match's source offset while the offset column, the position line and
    ///     the offset box show offsets with the layout's offset base: "Match at byte 16." beside 00001010 in the
    ///     column, and a number the offset box then refuses. Every Found settle passes the layout's ShownOffset.
    ///     Near miss: the search's source offset.
    /// </summary>
    [Fact]
    public void TheMatchStatusShowsTheOffsetColumnsOffset()
    {
        const string sourceOffset = """
            _status.Settle(HexViewStatus.Found, search.MatchOffset);
            """;

        Assert.NotEmpty(FoundSettles(Mask(SourceText("HexSearchRunner.cs")).Code));
        Assert.Empty(Sources().SelectMany(static source => FoundOffsetFailures(source.File, source.Text)));
        Assert.Equal("Demo.cs settles Found without the shown offset",
            Assert.Single(FoundOffsetFailures("Demo.cs", sourceOffset)));
    }

    /// <summary>
    ///     Catches a code-colored column (offset, hex or ASCII) whose style leaves WinUI's own contrast adjustment on.
    ///     Under a Windows contrast theme that adjustment draws every run in the window text color, so a search match
    ///     looks like every other byte (BMT build 21 in the Windows Sandbox, December 7); the palette's runs already
    ///     carry the system's colors there. Near miss: the hex column's style without the setter.
    /// </summary>
    [Fact]
    public void TheCodeColoredColumnsKeepTheirColorsUnderAContrastTheme()
    {
        var styles = Styles();
        Assert.Empty(AdjustedColumns(styles));

        Setter(styles, HexViewThemeRules.ByteTextStyleKey, ContrastAdjustment)!.Remove();
        Assert.Equal(HexViewThemeRules.ByteTextStyleKey, Assert.Single(AdjustedColumns(styles)));
    }

    /// <summary>
    ///     Catches a view that misses a Windows contrast theme turned on or off while the host's theme setting is Light
    ///     or Dark: no ActualTheme changes then, so the theme also follows UISettings.ColorValuesChanged, queues its
    ///     refresh onto the view's thread (the event is raised off it) and lets go of the event when disposed, and the
    ///     view repaints on the theme's change and disposes the theme. Near misses: the subscription without its
    ///     release, and a refresh run on the raising thread.
    /// </summary>
    [Fact]
    public void ASystemColorChangeRepaintsTheCodeDrawnParts()
    {
        var theme = Mask(SourceText("HexViewTheme.cs")).Code;
        var view = Mask(SourceText("HexView.cs")).Code;

        Assert.Empty(SystemColorFailures(theme, view));
        Assert.Equal(1, Occurrences(theme, SystemColorsRelease));
        Assert.Equal("HexViewTheme.cs does not let go of ColorValuesChanged", Assert.Single(
            SystemColorFailures(theme.Replace(SystemColorsRelease, string.Empty, StringComparison.Ordinal), view)));
        Assert.Equal("OnSystemColorsChanged does not queue a refresh onto the view's thread", Assert.Single(
            SystemColorFailures(theme.Replace("TryEnqueue(", "Invoke(", StringComparison.Ordinal), view)));
    }

    /// <summary>
    ///     Each scan reports each break in code that breaks every rule once, and nothing in prose, in a data key, in a
    ///     string that looks like a comment, or in the palette's own members.
    /// </summary>
    [Fact]
    public void TheScansSeeWhatTheyLookFor()
    {
        const string broken = """
            // A partial class, BethesdaMultitool and Colors.Red are prose in a comment.
            namespace Demo;

            internal sealed partial class Demo
            {
                private void Build(LocalizationController localization, string automationPrefix)
                {
                    _go.Content = "Go";
                    ToolTipService.SetToolTip(_go, "Go there");
                    HexViewStrings.Identify(localization, _go, "Fixed", "Go", "AssetContent.Go");
                    HexViewStrings.Bind(localization, _go, ContentControl.ContentProperty, "Go");
                    HexViewStrings.Bind(localization, _go, AutomationProperties.NameProperty, "HexView.Missing");
                    AutomationProperties.SetAutomationId(_go, "Fixed.Go");
                    _go.Background = new SolidColorBrush(Colors.Red);
                    var label = "/* not a comment */ BethesdaMultitool";
                }
            }
            """;
        const string clean = """
            namespace Demo;

            internal sealed class Demo
            {
                private void Build(LocalizationController localization, string automationPrefix)
                {
                    HexViewStrings.Identify(localization, _go, automationPrefix, "Go", "AssetContent.Go");
                    AutomationProperties.SetAutomationId(_area, HexViewStrings.AutomationId(automationPrefix, "Area"));
                    _area.Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
                    _frame.Background = theme.Brush(palette.Colors.Track);
                    error.Data["HexView.FailedCallback"] = callbackError;
                }
            }
            """;
        var catalog = new HashSet<string>(StringComparer.Ordinal) { "AssetContent.Go" };
        string[] structure = ["Demo.cs declares a partial type", "Demo.cs names BethesdaMultitool"];
        string[] text =
        [
            "Demo.cs sets Content to \"Go\"",
            "Demo.cs passes \"Go there\" to ToolTipService.SetToolTip",
            "Demo.cs binds HexViewStrings.Bind to \"Go\", which is not a HexView or AssetContent key",
            "Demo.cs reads \"HexView.Missing\", which the en-US catalog lacks"
        ];
        string[] automation =
        [
            "Demo.cs identifies _go without the host's prefix",
            "Demo.cs sets the automation id of _go without the host's prefix"
        ];
        string[] colors = ["Demo.cs states the color Colors.Red"];

        Assert.Equal(structure, StructureFailures("Demo.cs", broken));
        Assert.Equal(text, TextFailures("Demo.cs", broken, catalog));
        Assert.Equal(automation, AutomationFailures("Demo.cs", broken));
        Assert.Equal(colors, ColorFailures("Demo.cs", broken));
        Assert.Empty(StructureFailures("Clean.cs", clean));
        Assert.Empty(TextFailures("Clean.cs", clean, catalog));
        Assert.Empty(AutomationFailures("Clean.cs", clean));
        Assert.Empty(ColorFailures("Clean.cs", clean));
    }

    /// <summary>A partial type, or an application's name in code or in a string.</summary>
    private static List<string> StructureFailures(string file, string text)
    {
        var (code, literals) = Mask(text);
        var failures = new List<string>();
        if (Partial.IsMatch(code))
        {
            failures.Add(file + " declares a partial type");
        }

        var searched = code + "\n" + string.Join('\n', literals);
        failures.AddRange(ApplicationName.Matches(searched).Select(match => file + " names " + match.Value));
        return failures;
    }

    /// <summary>
    ///     A display property or display call given a literal, a key argument that is not a catalog key, and a catalog
    ///     key the en-US catalog lacks.
    /// </summary>
    private static List<string> TextFailures(string file, string text, IReadOnlySet<string> catalog)
    {
        var (code, literals) = Mask(text);
        var failures = new List<string>();
        foreach (Match match in LiteralAssignment.Matches(code))
        {
            failures.Add($"{file} sets {match.Groups["property"].Value} to \"{Literal(literals, match)}\"");
        }

        foreach (var name in DisplayCalls)
        {
            foreach (var arguments in Calls(code, name))
            {
                if (arguments.Count > 1 && LiteralOf(arguments[1], literals) is { } shown)
                {
                    failures.Add($"{file} passes \"{shown}\" to {name}");
                }
            }
        }

        foreach (var arguments in Calls(code, "SetRaw"))
        {
            if (arguments.Count > 2 && LiteralOf(arguments[2], literals) is { } raw)
            {
                failures.Add($"{file} sets the raw text \"{raw}\"");
            }
        }

        foreach (var (name, position) in KeyArguments)
        {
            foreach (var arguments in Calls(code, name))
            {
                if (arguments.Count > position && LiteralOf(arguments[position], literals) is { } key &&
                    !CatalogKey.IsMatch(key))
                {
                    failures.Add($"{file} binds {name} to \"{key}\", which is not a HexView or AssetContent key");
                }
            }
        }

        var data = IndexerLiteral.Matches(code).Select(static match => match.Groups["number"].Value)
            .ToHashSet(StringComparer.Ordinal);
        for (var number = 0; number < literals.Count; number++)
        {
            var literal = literals[number];
            if (CatalogKey.IsMatch(literal) && !catalog.Contains(literal) &&
                !data.Contains(number.ToString(CultureInfo.InvariantCulture)))
            {
                failures.Add($"{file} reads \"{literal}\", which the en-US catalog lacks");
            }
        }

        return failures;
    }

    /// <summary>An Identify, AutomationId or SetAutomationId call that does not use the host's prefix.</summary>
    private static List<string> AutomationFailures(string file, string text)
    {
        var (code, _) = Mask(text);
        var failures = new List<string>();
        foreach (var arguments in Calls(code, "HexViewStrings.Identify"))
        {
            if (arguments.Count < 5 || arguments[2] != PrefixName)
            {
                failures.Add($"{file} identifies {arguments.ElementAtOrDefault(1)} without the host's prefix");
            }
        }

        foreach (var arguments in Calls(code, "HexViewStrings.AutomationId"))
        {
            if (arguments.Count != 2 || arguments[0] != PrefixName)
            {
                failures.Add($"{file} builds the id {arguments.ElementAtOrDefault(1)} without the host's prefix");
            }
        }

        foreach (var arguments in Calls(code, "SetAutomationId"))
        {
            if (arguments.Count != 2 || !PrefixUse.IsMatch(arguments[1]))
            {
                failures.Add(
                    $"{file} sets the automation id of {arguments.ElementAtOrDefault(0)} without the host's prefix");
            }
        }

        return failures;
    }

    /// <summary>
    ///     A FromArgb call with numbers, a named color other than Transparent, or a hexadecimal color string.
    /// </summary>
    private static List<string> ColorFailures(string file, string text)
    {
        var (code, literals) = Mask(text);
        var failures = LiteralColor.Matches(code).Select(match => $"{file} states the color {match.Value}").ToList();
        failures.AddRange(literals.Where(static literal => HexColor.IsMatch(literal))
            .Select(literal => $"{file} states the color \"{literal}\""));
        return failures;
    }

    /// <summary>
    ///     A HexOffsetInput.TryParse or Format call, or a call of the toolbar's ShowOffset, that leaves out the offset
    ///     base or states one. The only stated base allowed is the toolbar's no-source text,
    ///     <see cref="NoSourceOffset" />.
    /// </summary>
    private static List<string> OffsetBaseFailures(string file, string text)
    {
        var (code, _) = Mask(text);
        var failures = new List<string>();
        failures.AddRange(Calls(code, "HexOffsetInput.TryParse")
            .Where(static arguments => arguments.Count != 4 || !CarriesOffsetBase(arguments[2]))
            .Select(_ => file + " reads an offset without the offset base"));
        failures.AddRange(Calls(code, "HexOffsetInput.Format")
            .Where(static arguments => !arguments.SequenceEqual(NoSourceOffset, StringComparer.Ordinal) &&
                                       (arguments.Count != 2 || !CarriesOffsetBase(arguments[1])))
            .Select(_ => file + " shows an offset without the offset base"));
        failures.AddRange(Calls(code, "_toolbar.ShowOffset")
            .Where(static arguments => arguments.Count != 2 || !CarriesOffsetBase(arguments[1]))
            .Select(_ => file + " gives the toolbar an offset without the offset base"));
        return failures;
    }

    /// <summary>
    ///     Whether an argument carries the offset base: the layout's OffsetBase, or the offsetBase parameter that
    ///     HexToolbar.ShowOffset passes on.
    /// </summary>
    private static bool CarriesOffsetBase(string argument) =>
        argument == "offsetBase" || argument.Contains("OffsetBase", StringComparison.Ordinal);

    /// <summary>The Settle calls of masked code that settle Found or FoundInvalidText.</summary>
    private static List<List<string>> FoundSettles(string code) =>
    [
        .. Calls(code, "Settle").Where(static arguments =>
            arguments.Count > 0 && arguments[0] is "HexViewStatus.Found" or "HexViewStatus.FoundInvalidText")
    ];

    /// <summary>A Found settle whose offset is not the layout's shown offset.</summary>
    private static List<string> FoundOffsetFailures(string file, string text)
    {
        var (code, _) = Mask(text);
        return
        [
            .. FoundSettles(code)
                .Where(static arguments =>
                    arguments.Count != 2 || !arguments[1].Contains("ShownOffset(", StringComparison.Ordinal))
                .Select(_ => file + " settles Found without the shown offset")
        ];
    }

    /// <summary>The code-colored columns whose style is missing or leaves WinUI's contrast adjustment on.</summary>
    private static List<string> AdjustedColumns(XDocument styles)
    {
        string[] columns =
        [
            HexViewThemeRules.OffsetTextStyleKey, HexViewThemeRules.ByteTextStyleKey,
            HexViewThemeRules.AsciiTextStyleKey
        ];
        return
        [
            .. columns.Where(key => (string?)Setter(styles, key, ContrastAdjustment)?.Attribute("Value") != "None")
        ];
    }

    /// <summary>A style's setter of a property, or null when the style or the setter is missing.</summary>
    private static XElement? Setter(XDocument styles, string styleKey, string property) =>
        styles.Descendants()
            .Where(element => element.Name.LocalName == "Style" && (string?)element.Attribute(XamlKey) == styleKey)
            .Elements()
            .FirstOrDefault(setter => setter.Name.LocalName == "Setter" &&
                                      (string?)setter.Attribute("Property") == property);

    /// <summary>What the theme and the view lack to repaint on a change of the system's colors.</summary>
    /// <param name="theme">HexViewTheme.cs, masked.</param>
    /// <param name="view">HexView.cs, masked.</param>
    private static List<string> SystemColorFailures(string theme, string view)
    {
        var failures = new List<string>();
        if (!theme.Contains(SystemColorsListen, StringComparison.Ordinal))
        {
            failures.Add("HexViewTheme.cs does not listen to ColorValuesChanged");
        }

        if (!theme.Contains(SystemColorsRelease, StringComparison.Ordinal))
        {
            failures.Add("HexViewTheme.cs does not let go of ColorValuesChanged");
        }

        var handler = MemberBody(theme, SystemColorsHandler);
        if (!handler.Contains("TryEnqueue(", StringComparison.Ordinal) ||
            !handler.Contains("Refresh()", StringComparison.Ordinal))
        {
            failures.Add("OnSystemColorsChanged does not queue a refresh onto the view's thread");
        }

        if (!view.Contains("_theme.Changed +=", StringComparison.Ordinal))
        {
            failures.Add("HexView.cs does not repaint when its theme changes");
        }

        if (!view.Contains("_theme.Dispose();", StringComparison.Ordinal))
        {
            failures.Add("HexView.cs does not dispose its theme");
        }

        return failures;
    }

    /// <summary>
    ///     A member's text from its signature to the next member's accessibility, or empty when it is missing.
    /// </summary>
    private static string MemberBody(string code, string signature)
    {
        var start = code.IndexOf(signature, StringComparison.Ordinal);
        if (start < 0)
        {
            return string.Empty;
        }

        var bodyStart = start + signature.Length;
        var next = new[] { "\n    private ", "\n    public ", "\n    internal " }
            .Select(keyword => code.IndexOf(keyword, bodyStart, StringComparison.Ordinal))
            .Where(static index => index >= 0)
            .DefaultIfEmpty(code.Length)
            .Min();
        return code[start..next];
    }

    /// <summary>How often a text occurs in code, without overlaps.</summary>
    private static int Occurrences(string code, string text)
    {
        var count = 0;
        for (var index = code.IndexOf(text, StringComparison.Ordinal); index >= 0;
             index = code.IndexOf(text, index + text.Length, StringComparison.Ordinal))
        {
            count++;
        }

        return count;
    }

    /// <summary>
    ///     A brush property of the style dictionary (attribute or setter) that is not a theme resource or Transparent.
    /// </summary>
    private static List<string> StyleFailures(XDocument styles)
    {
        var failures = new List<string>();
        foreach (var element in styles.Descendants())
        {
            foreach (var attribute in element.Attributes())
            {
                var property = element.Name.LocalName == "Setter" && attribute.Name.LocalName == "Value"
                    ? (string?)element.Attribute("Property") ?? string.Empty
                    : attribute.Name.LocalName;
                if (BrushProperties.Contains(property, StringComparer.Ordinal) &&
                    attribute.Value != "Transparent" &&
                    !attribute.Value.StartsWith("{ThemeResource ", StringComparison.Ordinal))
                {
                    failures.Add($"{element.Name.LocalName} {property} is {attribute.Value}, not a theme resource");
                }
            }
        }

        return failures;
    }

    /// <summary>
    ///     Removes a source's comments and replaces each string literal (regular, verbatim, interpolated or raw) with
    ///     its number in quotes, and each character literal with a space in quotes.
    /// </summary>
    /// <returns>The masked code, and each literal's text by number (escapes kept as written).</returns>
    private static (string Code, List<string> Literals) Mask(string source)
    {
        var code = new StringBuilder(source.Length);
        var literals = new List<string>();
        var index = 0;
        while (index < source.Length)
        {
            var current = source[index];
            var next = index + 1 < source.Length ? source[index + 1] : '\0';
            if (current == '/' && next == '/')
            {
                index = source.IndexOf('\n', index);
                if (index < 0)
                {
                    break;
                }

                continue;
            }

            if (current == '/' && next == '*')
            {
                var end = source.IndexOf("*/", index + 2, StringComparison.Ordinal);
                index = end < 0 ? source.Length : end + 2;
                code.Append(' ');
                continue;
            }

            if (current == '\'')
            {
                index = SkipCharacter(source, index);
                code.Append("' '");
                continue;
            }

            if (StringStart(source, index) is { } quote)
            {
                index = ReadString(source, index, quote, out var text);
                code.Append('"').Append(literals.Count.ToString(CultureInfo.InvariantCulture)).Append('"');
                literals.Add(text);
                continue;
            }

            code.Append(current);
            index++;
        }

        return (code.ToString(), literals);
    }

    /// <summary>
    ///     The position of a string literal's opening quote when one starts here (after any $ and @), else null.
    /// </summary>
    private static int? StringStart(string source, int index)
    {
        var position = index;
        while (position < source.Length && source[position] is '$' or '@')
        {
            position++;
        }

        return position < source.Length && source[position] == '"' ? position : null;
    }

    /// <summary>Reads a string literal from its prefix to its closing quote.</summary>
    /// <returns>The position after the literal.</returns>
    private static int ReadString(string source, int start, int quote, out string text)
    {
        if (source.AsSpan(quote).StartsWith("\"\"\"", StringComparison.Ordinal))
        {
            var close = source.IndexOf("\"\"\"", quote + 3, StringComparison.Ordinal);
            var end = close < 0 ? source.Length : close;
            text = source[(quote + 3)..end];
            return Math.Min(end + 3, source.Length);
        }

        var prefix = source.AsSpan(start, quote - start);
        var verbatim = prefix.Contains('@');
        var interpolated = prefix.Contains('$');
        var builder = new StringBuilder();
        var index = quote + 1;
        while (index < source.Length)
        {
            var current = source[index];
            var next = index + 1 < source.Length ? source[index + 1] : '\0';
            if (current == '"' && verbatim && next == '"')
            {
                builder.Append('"');
                index += 2;
            }
            else if (current == '"')
            {
                text = builder.ToString();
                return index + 1;
            }
            else if (current == '\\' && !verbatim)
            {
                builder.Append(current).Append(next);
                index += 2;
            }
            else if (current == '{' && interpolated && next == '{')
            {
                builder.Append("{{");
                index += 2;
            }
            else if (current == '{' && interpolated)
            {
                index = SkipHole(source, index + 1);
            }
            else
            {
                builder.Append(current);
                index++;
            }
        }

        text = builder.ToString();
        return source.Length;
    }

    /// <summary>Skips an interpolation hole, nested strings included.</summary>
    /// <returns>The position after the hole's closing brace.</returns>
    private static int SkipHole(string source, int index)
    {
        var depth = 0;
        while (index < source.Length)
        {
            if (StringStart(source, index) is { } quote)
            {
                index = ReadString(source, index, quote, out _);
                continue;
            }

            switch (source[index])
            {
                case '{':
                    depth++;
                    break;
                case '}' when depth == 0:
                    return index + 1;
                case '}':
                    depth--;
                    break;
            }

            index++;
        }

        return index;
    }

    /// <summary>Skips a character literal.</summary>
    /// <returns>The position after its closing quote.</returns>
    private static int SkipCharacter(string source, int index)
    {
        var position = index + 1;
        while (position < source.Length && source[position] != '\'')
        {
            position += source[position] == '\\' ? 2 : 1;
        }

        return Math.Min(position + 1, source.Length);
    }

    /// <summary>The argument lists of every call to a name in masked code.</summary>
    private static List<List<string>> Calls(string code, string name)
    {
        var call = new Regex(@"(?<!\w)" + Regex.Escape(name) + @"\s*\(", RegexOptions.CultureInvariant, MatchTimeout);
        return [.. call.Matches(code).Select(match => Arguments(code, match.Index + match.Length))];
    }

    /// <summary>The top-level arguments of a call, trimmed, from just after its opening parenthesis.</summary>
    private static List<string> Arguments(string code, int start)
    {
        var arguments = new List<string>();
        var depth = 0;
        var begin = start;
        for (var index = start; index < code.Length; index++)
        {
            switch (code[index])
            {
                case '(' or '[' or '{':
                    depth++;
                    break;
                case ')' or ']' or '}' when depth > 0:
                    depth--;
                    break;
                case ')':
                    arguments.Add(code[begin..index].Trim());
                    return arguments;
                case ',' when depth == 0:
                    arguments.Add(code[begin..index].Trim());
                    begin = index + 1;
                    break;
            }
        }

        throw new InvalidOperationException("A call's argument list does not close.");
    }

    /// <summary>The literal an argument is, or null when the argument is anything else.</summary>
    private static string? LiteralOf(string argument, List<string> literals)
    {
        var match = WholeLiteral.Match(argument);
        return match.Success ? Literal(literals, match) : null;
    }

    /// <summary>The literal a match's "number" group names.</summary>
    private static string Literal(List<string> literals, Match match) =>
        literals[int.Parse(match.Groups["number"].Value, CultureInfo.InvariantCulture)];

    /// <summary>The embedded Documents/Hex sources, by file name, in ordinal order.</summary>
    private static List<(string File, string Text)> Sources() =>
    [
        .. typeof(HexViewSourceContractTests).Assembly.GetManifestResourceNames()
            .Where(static name => name.StartsWith(SourcePrefix, StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .Select(static name => (name[SourcePrefix.Length..], Read(name)))
    ];

    /// <summary>One embedded Documents/Hex source's text.</summary>
    /// <param name="file">The file name, such as "HexView.cs".</param>
    private static string SourceText(string file) => Read(SourcePrefix + file);

    /// <summary>The keys of the embedded en-US catalog.</summary>
    private static HashSet<string> CatalogKeys()
    {
        using var stream = Open(CatalogResource);
        using var document = JsonDocument.Parse(stream);
        return document.RootElement.EnumerateObject().Select(static property => property.Name)
            .ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>The embedded style dictionary.</summary>
    private static XDocument Styles()
    {
        using var stream = Open(StylesResource);
        return XDocument.Load(stream);
    }

    /// <summary>An embedded resource's text.</summary>
    private static string Read(string resource)
    {
        using var stream = Open(resource);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    /// <summary>An embedded resource's stream.</summary>
    private static Stream Open(string resource) =>
        typeof(HexViewSourceContractTests).Assembly.GetManifestResourceStream(resource) ??
        throw new InvalidOperationException(resource + " is not embedded.");
}
