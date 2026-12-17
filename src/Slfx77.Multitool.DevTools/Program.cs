using System.Text.Json;
using System.Xml;

namespace Slfx77.Multitool.DevTools;

/// <summary>Provides repository-explicit developer analysis and dependency-policy commands.</summary>
public static class Program
{
    /// <summary>Runs a command, returning 0 for success, 1 for failed checks, or 2 for incomplete/configuration failures.</summary>
    public static async Task<int> Main(string[] args)
    {
        if (args.Length == 0 || args[0] is "--help" or "-h" or "help")
        {
            Console.WriteLine("""
                              multitool-dev inventory --root PATH --out PATH [--policy JSON] [--baseline JSON] [--ledger JSON]
                              multitool-dev graph --inventory JSON --out PATH
                              multitool-dev graph --root PATH --out PATH [--policy JSON]
                              multitool-dev review-check --inventory JSON --ledger JSON
                              multitool-dev layering --layers JSON (--inventory JSON | --root PATH) [--out PATH] [--policy JSON]
                              multitool-dev dependencies check|sync --root PATH --manifest JSON

                              Inventory uses read-only MSBuild evaluation and Roslyn semantic analysis. It does not restore or build.
                              Source policy: {"schemaVersion":1,"sourceRoots":["src","tests","tools"],"exclusions":[{"path":"src/vendor","kind":"imported","reason":"Upstream code"}]}
                              Complexity reviews start unreviewed; branch counts do not prove time or space complexity.
                              Layering judges resolved first-party call and type-signature dependencies against ordered layers.
                              Layering policy: {"schemaVersion":1,"scope":["src/**"],"layers":[{"name":"media","paths":["src/Media/"]},{"name":"format","paths":["src/Formats/"]}]}
                              Dependency synchronization writes Directory.Packages.props before a separate restore.
                              Exit codes: 0 success, 1 check failure, 2 incomplete analysis or invalid configuration.
                              """);
            return 0;
        }

        try
        {
            var command = args[0];
            var argumentStart = command == "dependencies" ? 2 : 1;
            var options = ParseOptions(args.Skip(argumentStart).ToArray());
            switch (command)
            {
                case "inventory":
                    return await InventoryAsync(options);
                case "graph":
                    var graphInventory = options.TryGetValue("inventory", out var inventoryPath)
                        ? ReportJson.Read<SourceInventory>(inventoryPath)
                        : await AnalyzeAsync(options);
                    GraphReports.Write(Required(options, "out"), graphInventory);
                    Console.WriteLine(
                        $"Graph contains {graphInventory.Nodes.Count} nodes and {graphInventory.Edges.Count} static edges.");
                    return graphInventory.Complete ? 0 : 2;
                case "review-check":
                    var issues = ReviewChecks.Check(ReportJson.Read<SourceInventory>(Required(options, "inventory")),
                        ReportJson.Read<ReviewLedger>(Required(options, "ledger")));
                    foreach (var issue in issues)
                    {
                        Console.WriteLine(issue);
                    }

                    return issues.Count == 0 ? 0 : 1;
                case "layering":
                    return await LayeringAsync(options);
                case "dependencies":
                    if (args.Length < 2 || args[1] is not ("check" or "sync"))
                    {
                        throw new ArgumentException("dependencies requires check or sync.");
                    }

                    var policy = ReportJson.Read<DependencyPolicy>(Required(options, "manifest"));
                    var root = Required(options, "root");
                    if (args[1] == "sync")
                    {
                        DependencyChecks.Sync(root, policy);
                    }

                    var dependencyIssues = DependencyChecks.Check(root, policy);
                    foreach (var issue in dependencyIssues)
                    {
                        Console.WriteLine(issue);
                    }

                    return dependencyIssues.Count == 0 ? 0 : 1;
                default:
                    throw new ArgumentException($"Unknown command: {command}");
            }
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidDataException or IOException
                                              or JsonException or XmlException or OperationCanceledException)
        {
            Console.Error.WriteLine(exception.Message);
            return 2;
        }
    }

    /// <summary>Writes the source inventory, audit, and merged review queue with optional snapshot provenance.</summary>
    private static async Task<int> InventoryAsync(Dictionary<string, string> options)
    {
        var inventory = await AnalyzeAsync(options);
        var output = Path.GetFullPath(Required(options, "out"));
        var previous = options.TryGetValue("ledger", out var ledger) ? ReportJson.Read<ReviewLedger>(ledger) : null;
        ReportJson.Write(Path.Combine(output, "inventory.json"), inventory);
        ReportJson.Write(Path.Combine(output, "audit.json"),
            new { schemaVersion = 1, inventory.Complete, inventory.AuditIssues, inventory.Exclusions });
        ReportJson.Write(Path.Combine(output, "review-ledger.json"), ReviewChecks.Merge(inventory, previous));
        if (options.TryGetValue("baseline", out var baseline))
        {
            var text = File.ReadAllText(baseline);
            using var document = JsonDocument.Parse(text);
            if (!document.RootElement.TryGetProperty("head", out var head)
                || !document.RootElement.TryGetProperty("files", out var files) ||
                files.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidDataException("Snapshot baseline requires head and files properties.");
            }

            ReportJson.Write(Path.Combine(output, "snapshot-provenance.json"), new
            {
                schemaVersion = 1,
                baselinePath = Path.GetFullPath(baseline),
                baselineHash = ReportJson.Hash(text),
                head = head.GetString(),
                trackedSnapshotEntries = files.EnumerateObject().Count(),
                note =
                    "Snapshot provenance is recorded separately; each method and source file carries its current source hash."
            });
        }

        Console.WriteLine(
            $"Inventoried {inventory.Methods.Count} authored callables across {inventory.Projects.Count} project/framework evaluations; "
            + $"{inventory.AuditIssues.Count} audit findings. Complexity claims remain unreviewed until a reviewer supplies evidence.");
        foreach (var diagnostic in inventory.Diagnostics)
        {
            Console.WriteLine(diagnostic);
        }

        return inventory.Complete ? 0 : 2;
    }

    /// <summary>Judges an inventory against an ordered layering and writes the report beside its verdict.</summary>
    private static async Task<int> LayeringAsync(Dictionary<string, string> options)
    {
        var inventory = options.TryGetValue("inventory", out var inventoryPath)
            ? ReportJson.Read<SourceInventory>(inventoryPath)
            : await AnalyzeAsync(options);
        var report = LayeringChecks.Check(inventory, ReportJson.Read<LayeringPolicy>(Required(options, "layers")));
        if (options.TryGetValue("out", out var output))
        {
            ReportJson.Write(output, report);
        }

        foreach (var issue in report.Issues)
        {
            Console.WriteLine(issue);
        }

        foreach (var violation in report.Violations)
        {
            Console.WriteLine(
                $"{violation.Rule}: {violation.FromFile} ({violation.FromLayer}) -> {violation.ToFile} "
                + $"({violation.ToLayer}) via {violation.EdgeKind}/{violation.Resolution} x{violation.Occurrences}: "
                + $"{violation.From} -> {violation.To}");
        }

        Console.WriteLine(
            $"Layering judged {report.EdgeCensus.GetValueOrDefault("dependenciesJudged")} first-party dependencies "
            + $"across {report.Files.Count} classified files in {report.Layers.Length} layers: "
            + $"{report.Violations.Count} violations, {report.Issues.Count} issues, "
            + $"{report.UnclassifiedFiles.Count} unclassified scoped files, "
            + $"{report.EdgeCensus.GetValueOrDefault("dependenciesPermittedByAnAllowance")} permitted by exception.");
        foreach (var limitation in report.Limitations)
        {
            Console.WriteLine("limit: " + limitation);
        }

        if (!report.CompleteSourceInventory)
        {
            Console.WriteLine(
                "Source inventory is incomplete; this layering judgement is incomplete by the same amount.");
            return 2;
        }

        return report.Violations.Count == 0 && report.Issues.Count == 0 ? 0 : 1;
    }

    /// <summary>Loads explicit source policy or applies documented managed-source defaults.</summary>
    private static Task<SourceInventory> AnalyzeAsync(Dictionary<string, string> options)
    {
        var policy = options.TryGetValue("policy", out var path)
            ? ReportJson.Read<SourcePolicy>(path)
            : new SourcePolicy();
        return SourceAnalyzer.AnalyzeAsync(Required(options, "root"), policy);
    }

    /// <summary>Parses unique named value options and rejects positional or repeated arguments.</summary>
    private static Dictionary<string, string> ParseOptions(string[] args)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var index = 0; index < args.Length; index += 2)
        {
            if (!args[index].StartsWith("--", StringComparison.Ordinal) || index + 1 >= args.Length
                                                                        || !result.TryAdd(args[index][2..],
                                                                            args[index + 1]))
            {
                throw new ArgumentException($"Expected a unique --name value option at: {args[index]}");
            }
        }

        return result;
    }

    /// <summary>Reads a required nonempty command option.</summary>
    private static string Required(Dictionary<string, string> options, string name)
    {
        return options.TryGetValue(name, out var value) && !string.IsNullOrWhiteSpace(value)
            ? value
            : throw new ArgumentException($"Missing --{name}.");
    }
}
