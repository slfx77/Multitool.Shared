// SPDX-License-Identifier: 0BSD

using System.Xml.Linq;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Slfx77.Multitool.WinUI.Direct3D12.Shaders;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes;

/// <summary>Reads the renderer's programs from the checkout under the manifest names its project embeds them by.</summary>
/// <remarks>
///     The renderer assembly is not loaded by these tests, so its embedded resources are read where they come from: the
///     project's <c>EmbeddedResource</c> items give each program's manifest name and file. A resource holds the file's
///     exact bytes, so the text read here is the text the renderer compiles.
/// </remarks>
internal static class NeutralShaderCheckout
{
    private const string ProjectFile = "Slfx77.Multitool.WinUI.Direct3D12.csproj";

    private static readonly Lazy<string> Folder = new(FindProjectDirectory);

    private static readonly Lazy<IReadOnlyDictionary<string, string>> Programs = new(ReadEmbeddedPrograms);

    /// <summary>Gets the renderer project's folder in the checkout.</summary>
    internal static string ProjectDirectory => Folder.Value;

    /// <summary>Gets manifest name to file path for every embedded HLSL program of the renderer project.</summary>
    internal static IReadOnlyDictionary<string, string> EmbeddedPrograms => Programs.Value;

    /// <summary>Creates the <c>neutral</c> inventory over the checkout's programs.</summary>
    /// <returns>The inventory the renderer builds over its embedded resources, with the same texts.</returns>
    internal static ShaderInventory CreateInventory()
    {
        return SceneShaderCompiler.CreateInventory(new ShaderSourceTable(EmbeddedPrograms.Keys, ReadProgram));
    }

    /// <summary>Reads one embedded program's text from its file.</summary>
    /// <param name="resourceName">The manifest name.</param>
    /// <returns>The text.</returns>
    internal static string ReadProgram(string resourceName)
    {
        return File.ReadAllText(EmbeddedPrograms[resourceName]);
    }

    /// <summary>Lists every HLSL file of the renderer project outside its build folders.</summary>
    /// <returns>Full paths.</returns>
    internal static IEnumerable<string> ProgramsOnDisk()
    {
        return Directory.EnumerateFiles(ProjectDirectory, "*.hlsl*", SearchOption.AllDirectories)
            .Where(static path =>
            {
                var relative = Path.GetRelativePath(ProjectDirectory, path).Replace('\\', '/');
                return !relative.StartsWith("bin/", StringComparison.Ordinal) &&
                       !relative.StartsWith("obj/", StringComparison.Ordinal);
            })
            .Select(Path.GetFullPath);
    }

    /// <summary>Finds the renderer project by walking up from the test output.</summary>
    /// <returns>The project folder.</returns>
    /// <exception cref="FileNotFoundException">The tests do not run inside a checkout.</exception>
    private static string FindProjectDirectory()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            var candidate = Path.Combine(folder.FullName, "src", "Slfx77.Multitool.WinUI.Direct3D12");
            if (File.Exists(Path.Combine(candidate, ProjectFile)))
            {
                return candidate;
            }
        }

        throw new FileNotFoundException("The neutral inventory tests need the checkout's renderer project.", ProjectFile);
    }

    /// <summary>Reads the project's embedded HLSL items.</summary>
    /// <returns>Manifest name to full file path.</returns>
    private static SortedDictionary<string, string> ReadEmbeddedPrograms()
    {
        var project = XDocument.Load(Path.Combine(ProjectDirectory, ProjectFile));
        var programs = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var item in project.Descendants("EmbeddedResource"))
        {
            var include = (string?)item.Attribute("Include");
            var name = (string?)item.Attribute("LogicalName");
            if (include is not null && name is not null && include.EndsWith(".hlsl", StringComparison.OrdinalIgnoreCase))
            {
                programs.Add(name, Path.GetFullPath(Path.Combine(ProjectDirectory, include)));
            }
        }

        return programs;
    }
}
