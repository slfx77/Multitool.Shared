// SPDX-License-Identifier: 0BSD

using System.Diagnostics;
using System.Globalization;
using Slfx77.Multitool.WinUI.Direct3D12.Shaders;

namespace Slfx77.Multitool.ShaderPackTool;

/// <summary>Compiles shader inventories into packs: <c>Slfx77.Multitool.ShaderPackTool output-folder inventory...</c>.</summary>
/// <remarks>
///     Started by <c>build/Multitool.ShaderPack.targets</c> after an application's build, with the application's output
///     folder and the inventories it draws with: the identifier of one the tool knows, or <c>@</c> and the path of a
///     work list the application wrote. Each inventory is compiled in full and its pack written atomically; the first
///     failure stops the run and leaves earlier packs as they were. Errors are written in MSBuild's canonical form,
///     one line each, so the build lists them as errors. Exit codes: 0 every pack written, 1 a pack could not be
///     written, 2 the command line is wrong.
/// </remarks>
internal static class Program
{
    private const string Origin = "Slfx77.Multitool.ShaderPackTool";

    /// <summary>Packs every inventory named on the command line into the output folder.</summary>
    /// <param name="args">The output folder, then one or more inventory identifiers or work lists.</param>
    /// <returns>The exit code.</returns>
    private static int Main(string[] args)
    {
        var known = string.Join(", ", KnownShaderInventories.Identifiers);
        if (args.Length < 2 || string.IsNullOrWhiteSpace(args[0]))
        {
            Fail("MTSP0002", $"usage: {Origin} output-folder inventory|@work-list...; known inventories: {known}");
            return 2;
        }

        var inventories = new List<ShaderInventory>();
        foreach (var identifier in args.Skip(1).Distinct(StringComparer.Ordinal))
        {
            if (identifier.StartsWith('@'))
            {
                try
                {
                    inventories.Add(KnownShaderInventories.ReadWorkList(identifier[1..]));
                }
                catch (Exception failure) when (failure is InvalidDataException or IOException or
                                                UnauthorizedAccessException)
                {
                    Fail("MTSP0005", $"work list '{identifier[1..]}': {failure.Message}");
                    return 2;
                }

                continue;
            }

            if (!KnownShaderInventories.TryGet(identifier, out var inventory))
            {
                Fail("MTSP0002", $"unknown inventory '{identifier}'; known inventories: {known}");
                return 2;
            }

            inventories.Add(inventory);
        }

        foreach (var inventory in inventories)
        {
            try
            {
                var watch = Stopwatch.StartNew();
                var entries = ShaderInventoryCompilation.CompileAll(inventory, CancellationToken.None);
                var path = ShaderPackFile.Write(args[0], inventory, ShaderInventoryCompilation.ReadCompilers(inventory),
                    entries);
                var bytes = entries.Values.Sum(static bytecode => (long)bytecode.Length);
                Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                    $"{Origin}: {inventory.Identifier}: {entries.Count} entries, {bytes} bytes, {watch.Elapsed.TotalSeconds:F1} s: {path}"));
            }
            catch (AggregateException failure)
            {
                foreach (var inner in failure.Flatten().InnerExceptions)
                {
                    Fail("MTSP0001", $"inventory '{inventory.Identifier}': {inner.Message}");
                }

                return 1;
            }
            catch (Exception failure)
            {
                Fail("MTSP0001", $"inventory '{inventory.Identifier}': {failure.Message}");
                return 1;
            }
        }

        return 0;
    }

    /// <summary>Writes one error line in MSBuild's canonical form.</summary>
    /// <param name="code">The error code.</param>
    /// <param name="message">The message; its line breaks are joined, because MSBuild reads one error per line.</param>
    private static void Fail(string code, string message)
    {
        Console.Error.WriteLine($"{Origin} : error {code}: {message.ReplaceLineEndings(" | ")}");
    }
}
