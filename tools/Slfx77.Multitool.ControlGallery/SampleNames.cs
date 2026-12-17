// SPDX-License-Identifier: 0BSD
using System.Text.Json;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>
/// Names, ids and counts out of the games the workspace samples show. They are kept with the other sample data, outside the
/// repository, and never written in the code.
/// </summary>
internal static class SampleNames
{
    private static IReadOnlyDictionary<string, string> _values = new Dictionary<string, string>();

    /// <summary>Reads the names that belong to a site folder. Without the file every name is empty.</summary>
    internal static void Read(string site)
    {
        string path = Path.Combine(site, "..", "native-pictures", "names.json");
        if (File.Exists(path)) _values = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(path))!;
    }

    internal static string Get(string key) => _values.TryGetValue(key, out string? value) ? value : string.Empty;
}
