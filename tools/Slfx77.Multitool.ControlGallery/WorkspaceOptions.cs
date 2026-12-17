// SPDX-License-Identifier: 0BSD
using System.Globalization;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>The command line of the workspace gallery: the design site's folder, a page, a size and an optional picture.</summary>
/// <param name="Site">The folder of the browser concepts, whose own data fills the native pages.</param>
/// <param name="Route">The concept page's address, for example #maps/t2.</param>
/// <param name="Width">The page width in effective pixels.</param>
/// <param name="Height">The page height in effective pixels.</param>
/// <param name="Light">Whether the page is shown in the light theme.</param>
/// <param name="Capture">A PNG to write before closing, or null to keep the window open.</param>
/// <param name="Walk">A text file for the result of using every control once before the picture, or null.</param>
internal sealed record WorkspaceOptions(string Site, string Route, int Width, int Height, bool Light, string? Capture, string? Walk)
{
    internal const string Command = "--workspace";

    /// <summary>Reads the arguments after the command, or reports what is missing.</summary>
    internal static WorkspaceOptions Parse(IReadOnlyList<string> arguments)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        for (int i = 3; i + 1 < arguments.Count; i += 2) values[arguments[i]] = arguments[i + 1];
        if (arguments.Count < 3 || !Directory.Exists(arguments[2]))
            throw new ArgumentException("Usage: --workspace <site folder> [--route <page>] [--size <w>x<h>] [--theme light] [--capture <new.png> [--walk <new.txt>]]");
        int[] size = [.. values.GetValueOrDefault("--size", "1280x900").Split('x').Select(v => int.Parse(v, CultureInfo.InvariantCulture))];
        string? capture = values.GetValueOrDefault("--capture"), walk = values.GetValueOrDefault("--walk");
        return new WorkspaceOptions(Path.GetFullPath(arguments[2]), values.GetValueOrDefault("--route", "#maps/t2"), size[0], size[1],
            values.GetValueOrDefault("--theme") == "light",
            capture is null ? null : Path.GetFullPath(capture), walk is null ? null : Path.GetFullPath(walk));
    }
}
