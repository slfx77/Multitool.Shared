using System.Diagnostics;
using System.Text.Json;

namespace Slfx77.Multitool.DevTools;

/// <summary>Reads source and dependency inputs from MSBuild evaluation without restoring or building.</summary>
internal static class MsBuildReader
{
    /// <summary>Evaluates every declared framework of a managed project.</summary>
    public static async Task<IReadOnlyList<EvaluatedProject>> ReadAsync(string path, CancellationToken cancellationToken)
    {
        using var initial = await EvaluateAsync(path, null, cancellationToken);
        var properties = initial.RootElement.GetProperty("Properties");
        var frameworks = String(properties, "TargetFrameworks");
        if (string.IsNullOrWhiteSpace(frameworks))
        {
            frameworks = String(properties, "TargetFramework");
        }

        var result = new List<EvaluatedProject>();
        foreach (var framework in frameworks.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            using var evaluation = await EvaluateAsync(path, framework, cancellationToken);
            var root = evaluation.RootElement;
            var projectDirectory = Path.GetDirectoryName(path)!;
            var compile = Items(root, "Compile").Select(item => ItemPath(item, projectDirectory)).ToArray();
            var references = Items(root, "ProjectReference").Select(item => ItemPath(item, projectDirectory)).ToArray();
            var central = Items(root, "PackageVersion").GroupBy(item => String(item, "Identity"), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(group => group.Key, group => String(group.Last(), "Version"), StringComparer.OrdinalIgnoreCase);
            var packages = Items(root, "PackageReference").Select(item =>
            {
                var name = String(item, "Identity");
                var version = String(item, "VersionOverride");
                if (version.Length == 0)
                {
                    version = String(item, "Version");
                }

                return new EvaluatedPackage(name, version.Length > 0 ? version : central.GetValueOrDefault(name, "unresolved"));
            }).ToArray();
            var constants = String(root.GetProperty("Properties"), "DefineConstants").Split(';', StringSplitOptions.RemoveEmptyEntries);
            var implicitUsings = String(root.GetProperty("Properties"), "ImplicitUsings");
            result.Add(new EvaluatedProject(path, framework, compile, references, packages, constants,
                implicitUsings is "enable" or "true"));
        }

        return result;
    }

    /// <summary>Runs a bounded, read-only MSBuild property and item query with argument-safe process invocation.</summary>
    private static async Task<JsonDocument> EvaluateAsync(string path, string? framework, CancellationToken cancellationToken)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = Path.GetDirectoryName(path)!,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        start.ArgumentList.Add("msbuild");
        start.ArgumentList.Add(path);
        start.ArgumentList.Add("-nologo");
        start.ArgumentList.Add("-getProperty:TargetFramework,TargetFrameworks,DefineConstants,ImplicitUsings");
        start.ArgumentList.Add("-getItem:Compile,ProjectReference,PackageReference,PackageVersion");
        if (framework is not null)
        {
            start.ArgumentList.Add("-p:TargetFramework=" + framework);
        }

        start.Environment["DOTNET_gcServer"] = "0";
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Could not start dotnet msbuild.");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromMinutes(2));
        var stdout = process.StandardOutput.ReadToEndAsync(timeout.Token);
        var stderr = process.StandardError.ReadToEndAsync(timeout.Token);
        try
        {
            await process.WaitForExitAsync(timeout.Token);
            var output = await stdout;
            var error = await stderr;
            if (process.ExitCode != 0)
            {
                throw new InvalidDataException($"MSBuild evaluation failed ({process.ExitCode}): {error}{output}");
            }

            var startIndex = output.IndexOf('{');
            if (startIndex < 0)
            {
                throw new InvalidDataException("MSBuild returned no JSON evaluation output.");
            }

            return JsonDocument.Parse(output[startIndex..]);
        }
        catch (OperationCanceledException)
        {
            if (!process.HasExited)
            {
                process.Kill(true);
            }

            throw;
        }
    }

    /// <summary>Reads an optional evaluated item collection.</summary>
    private static JsonElement[] Items(JsonElement root, string name) =>
        root.TryGetProperty("Items", out var items) && items.TryGetProperty(name, out var array)
            ? array.EnumerateArray().ToArray() : [];

    /// <summary>Reads string metadata without inventing a missing value.</summary>
    private static string String(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) ? value.GetString() ?? "" : "";

    /// <summary>Resolves an evaluated item's full path against its containing project.</summary>
    private static string ItemPath(JsonElement item, string directory)
    {
        var path = String(item, "FullPath");
        return Path.GetFullPath(path.Length > 0 ? path : Path.Combine(directory, String(item, "Identity")));
    }
}
