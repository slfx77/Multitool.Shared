using System.Globalization;
using System.Text.RegularExpressions;

namespace Slfx77.Multitool.Media.MemoryCards;

/// <summary>The dates and file order PCSX2 keeps beside the files of a folder card's save.</summary>
/// <remarks>
///     A small YAML file that maps each file name, and <c>$ROOT</c> for the folder itself, to an order and two times in
///     seconds since 1970. Emulator versions write it in either of YAML's two styles. An entry this reader does not
///     understand is left out, since nothing in the save depends on it.
/// </remarks>
internal sealed class Ps2FolderCardIndex
{
    internal const string FileName = "_pcsx2_index";
    internal const string FolderItself = "$ROOT";
    private const long MaximumBytes = 1024 * 1024;

    // Either "name: {a: 1,b: 2}" after a line start, a comma or an opening brace, or a line "name:" followed by indented
    // "a: 1" lines.
    private static readonly Regex EntryPattern = new(
        """(?:(?<=^|[,{])\s*(?<name>[^,{}\r\n]+?):\s*\{(?<values>[^{}]*)\}|^(?<name>\S[^\r\n]*?):[ \t]*\r?\n(?<values>(?:[ \t]+[^\r\n]*(?:\r?\n|$))+))""",
        RegexOptions.Multiline | RegexOptions.ExplicitCapture | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    private static readonly Regex ValuePattern = new("""(?<key>order|timeCreated|timeModified):\s*(?<number>\d+)""",
        RegexOptions.ExplicitCapture | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    private readonly Dictionary<string, Facts> _entries = new(StringComparer.Ordinal);

    internal static Ps2FolderCardIndex Read(string folder)
    {
        var index = new Ps2FolderCardIndex();
        var path = Path.Combine(folder, FileName);
        if (new FileInfo(path) is { Exists: true, Length: <= MaximumBytes })
        {
            foreach (Match entry in EntryPattern.Matches(File.ReadAllText(path)))
            {
                var values = ValuePattern.Matches(entry.Groups["values"].Value)
                    .ToLookup(static value => value.Groups["key"].Value, static value => value.Groups["number"].Value);
                index._entries.TryAdd(entry.Groups["name"].Value.Trim().Trim('"', '\''), new Facts(
                    Number(values["order"]) is { } order and <= int.MaxValue ? (int)order : int.MaxValue,
                    Time(values["timeCreated"]), Time(values["timeModified"])));
            }
        }

        return index;
    }

    internal Facts Of(string name) => _entries.GetValueOrDefault(name, new Facts(int.MaxValue, null, null));

    private static long? Number(IEnumerable<string> values) =>
        long.TryParse(values.FirstOrDefault(), NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : null;

    private static DateTimeOffset? Time(IEnumerable<string> values) =>
        Number(values) is { } seconds && seconds <= DateTimeOffset.MaxValue.ToUnixTimeSeconds()
            ? DateTimeOffset.FromUnixTimeSeconds(seconds)
            : null;

    /// <summary>What the index says about one file.</summary>
    internal readonly record struct Facts(int Order, DateTimeOffset? Created, DateTimeOffset? Modified);
}
