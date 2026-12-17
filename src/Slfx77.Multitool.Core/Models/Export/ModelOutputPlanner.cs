using System.ComponentModel;
using Slfx77.Multitool.Core.Models.Sources;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Plans all destinations, skips, content recognition and writer preflight before any model is converted.</summary>
/// <remarks>
///     Adapters enumerate metadata and retain original source owners. This planner runs on one worker,
///     never invokes reader Read or writer Plan/Write, and creates no destination directories or files.
/// </remarks>
public sealed class ModelOutputPlanner
{
    private const int MaximumIssues = 1024;
    private const int MaximumOrphanedStages = 65536;
    private readonly ModelSourceRegistry _readers;
    private readonly TimeProvider _timeProvider;

    /// <summary>Composes the existing explicit reader/writer registries and an optional report clock.</summary>
    /// <param name="readers">Application reader registrations; no reader is discovered implicitly.</param>
    /// <param name="writers">Implemented writer registrations used for dependency preflight.</param>
    /// <param name="timeProvider">Report timestamp source, or the system UTC clock.</param>
    public ModelOutputPlanner(ModelSourceRegistry readers, ModelWriterRegistry writers,
        TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(readers);
        ArgumentNullException.ThrowIfNull(writers);
        _readers = readers;
        WriterRegistry = writers;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <summary>The exact implementations whose environments are returned by preflight.</summary>
    internal ModelWriterRegistry WriterRegistry { get; }

    /// <summary>Plans one metadata snapshot off the calling thread, retaining source leases under caller ownership.</summary>
    /// <param name="request">The immutable metadata/output snapshot.</param>
    /// <param name="cancellationToken">Cancels metadata traversal, probing and writer preflight.</param>
    /// <returns>A complete plan; global errors prohibit all writes while terminal item outcomes remain distinct.</returns>
    public Task<ModelOutputPlan> PlanAsync(ModelOutputRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        return Task.Run(() => PlanCoreAsync(request, cancellationToken), cancellationToken);
    }

    /// <summary>Completes global path checks before payload probes, then preflights the selected writer.</summary>
    private async Task<ModelOutputPlan> PlanCoreAsync(ModelOutputRequest request, CancellationToken cancellationToken)
    {
        var errors = new List<ModelPlanIssue>();
        var warnings = new List<ModelPlanIssue>();
        var items = PlanDestinations(request, errors, cancellationToken);
        ModelReportPath? report = null;
        ModelWriterEnvironment? environment = null;
        if (errors.Count == 0 && request.ReportPath is { } reportPath)
        {
            try
            {
                if (request.ReportIsDirectoryHint)
                {
                    throw new ArgumentException("A model report requires a JSON filename, not a directory path.");
                }

                report = ModelReportPath.Create(reportPath,
                    items.Select(item => item.Input.PhysicalInputPath)
                        .Concat(items.Where(item => item.OutputPath is not null).Select(item => item.OutputPath!)),
                    _timeProvider, cancellationToken);
            }
            catch (Exception error) when (IsPlanningFailure(error))
            {
                AddIssue(errors, "report-path", error.Message);
            }
        }

        if (errors.Count == 0)
        {
            ObserveStages(items, errors, warnings, cancellationToken);
            if (errors.Count == 0)
            {
                await ProbeAsync(items, errors, cancellationToken).ConfigureAwait(false);
            }
        }

        if (errors.Count == 0)
        {
            try
            {
                environment = await WriterRegistry.PreflightAsync(request.Options, cancellationToken)
                    .ConfigureAwait(false);
                if (environment.RequiresExecutable && environment.ExecutablePath is null)
                {
                    AddIssue(errors, "writer-executable-missing",
                        "The " + environment.Format +
                        " writer requires an external executable that preflight could not locate.");
                }
            }
            catch (Exception error) when (IsPlanningFailure(error))
            {
                AddIssue(errors, "writer-preflight", error.Message);
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new ModelOutputPlan(request, items, report, environment, errors, warnings);
    }

    /// <summary>Builds every destination and catches global aliases before an existing-output skip can hide a collision.</summary>
    private static List<ModelOutputItem> PlanDestinations(ModelOutputRequest request, List<ModelPlanIssue> errors,
        CancellationToken cancellationToken)
    {
        var items = new List<ModelOutputItem>();
        var direct = request.Inputs.Count == 1 && request.Inputs[0].Origin == ModelInputOrigin.NamedFile;
        var asDirectory = request.OutputIsDirectoryHint || Directory.Exists(request.OutputPath) || !direct;
        if (!asDirectory)
        {
            var extension = Path.GetExtension(request.OutputPath);
            if (extension.Length == 0)
            {
                asDirectory = true;
            }
            else if (!StringComparer.OrdinalIgnoreCase.Equals(extension, "." + request.Options.Format))
            {
                AddIssue(errors, "output-extension",
                    "The output filename extension does not match the selected model format.");
            }
        }

        long outputCharacters = 0;
        foreach (var input in request.Inputs.OrderBy(input => input.PhysicalInputPath, StringComparer.Ordinal)
                     .ThenBy(input => input.RelativePath, StringComparer.Ordinal)
                     .ThenBy(input => input.Source.Reference.SourceId, StringComparer.Ordinal)
                     .ThenBy(input => input.Source.Reference.OccurrenceId, StringComparer.Ordinal))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (input.InputDirectory is { } inputRoot && asDirectory &&
                ModelPathPolicy.IsWithin(request.OutputPath, inputRoot))
            {
                if (ModelPathPolicy.Comparer.Equals(request.OutputPath, inputRoot))
                {
                    AddIssue(errors, "output-is-input-directory",
                        "A recursive input cannot also be its excluded output directory.");
                }
                else if (ModelPathPolicy.IsWithin(input.PhysicalInputPath, request.OutputPath))
                {
                    continue;
                }
            }

            try
            {
                var relative = input.OutputRelativePath is { } outputRelative
                    ? Path.ChangeExtension(outputRelative, request.Options.Format)
                    : DefaultRelativePath(input, request.Options.Format);
                var destination = asDirectory
                    ? ModelPathPolicy.NormalizeAbsolute(Path.Combine(request.OutputPath,
                        ModelPathPolicy.RequireSafeRelative(relative).Replace('/', Path.DirectorySeparatorChar)))
                    : request.OutputPath;
                ModelPathPolicy.RequireSafeRelative(Path.GetFileName(destination));
                outputCharacters += destination.Length;
                if (outputCharacters > ModelOutputRequest.MaximumPathCharacters)
                {
                    throw new ArgumentException("The model output plan exceeds its path-text budget.");
                }

                items.Add(new ModelOutputItem(input, destination, null, null, null));
            }
            catch (Exception error) when (IsPlanningFailure(error))
            {
                items.Add(new ModelOutputItem(input, null, null, ModelItemOutcome.Failed, Bound(error.Message)));
            }
        }

        var inputs = new HashSet<string>(items.Select(item => item.Input.PhysicalInputPath), ModelPathPolicy.Comparer);
        var destinations = new Dictionary<string, int>(ModelPathPolicy.Comparer);
        for (var index = 0; index < items.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var item = items[index];
            if (item.OutputPath is not { } destination)
            {
                continue;
            }

            if (!destinations.TryAdd(destination, index))
            {
                AddIssue(errors, "output-collision", "Multiple source occurrences map to " + destination, index);
            }

            if (inputs.Contains(destination))
            {
                AddIssue(errors, "output-is-input", "A planned output equals a physical input: " + destination, index);
            }

            try
            {
                if (Directory.Exists(destination))
                {
                    items[index] = WithOutcome(item, ModelItemOutcome.Failed,
                        "The output filename is an existing directory.");
                }
                else if (FindFileParent(destination) is { } parent)
                {
                    items[index] = WithOutcome(item, ModelItemOutcome.Failed, "An output parent is a file: " + parent);
                }
                else if (File.Exists(destination) && !request.Options.Overwrite)
                {
                    items[index] = WithOutcome(item, ModelItemOutcome.Skipped, "exists");
                }
            }
            catch (Exception error) when (IsPlanningFailure(error))
            {
                items[index] = WithOutcome(item, ModelItemOutcome.Failed, Bound(error.Message));
            }
        }

        ValidateDestinationParents(destinations, inputs, errors, cancellationToken);
        return items;
    }

    /// <summary>Preserves the original loose-file or container layout when no adapter output mapping was supplied.</summary>
    /// <param name="input">The unchanged physical and logical source mapping.</param>
    /// <param name="format">The admitted writer's output extension.</param>
    /// <returns>The original relative output filename, before path validation and collision checks.</returns>
    private static string DefaultRelativePath(ModelInputItem input, string format)
    {
        return input.Origin == ModelInputOrigin.ContainerEntry
            ? Path.GetFileNameWithoutExtension(input.PhysicalInputPath) + "/" + input.RelativePath + "." + format
            : Path.ChangeExtension(input.RelativePath, format);
    }

    /// <summary>Rejects file/directory conflicts with sorted prefix searches and no retained ancestor-path copies.</summary>
    /// <param name="destinations">All destination files indexed with the platform path policy.</param>
    /// <param name="inputs">All physical input files protected by the request.</param>
    /// <param name="errors">The bounded global diagnostic destination.</param>
    /// <param name="cancellationToken">Cancels traversal between destination identities.</param>
    private static void ValidateDestinationParents(Dictionary<string, int> destinations, HashSet<string> inputs,
        List<ModelPlanIssue> errors, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var ordered = destinations.Keys.ToArray();
        Array.Sort(ordered, ModelPathPolicy.Comparer);
        foreach (var (destination, index) in destinations)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (ModelPathPolicy.HasSortedDescendant(destination, ordered))
            {
                AddIssue(errors, "output-parent-collision",
                    "A planned output is also required as a directory: " + destination, index);
            }
        }

        foreach (var input in inputs)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (ModelPathPolicy.HasSortedDescendant(input, ordered))
            {
                AddIssue(errors, "output-parent-is-input",
                    "A physical input is also required as an output directory: " + input);
            }
        }
    }

    /// <summary>Reads one bounded prefix only for unskipped items, preserving unsupported and ambiguous recognition.</summary>
    private async Task ProbeAsync(List<ModelOutputItem> items, List<ModelPlanIssue> errors,
        CancellationToken cancellationToken)
    {
        for (var index = 0; index < items.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var item = items[index];
            if (item.Outcome is not null)
            {
                continue;
            }

            try
            {
                var candidate = await ModelSourceCandidate.CreateAsync(item.Input.Source, cancellationToken)
                    .ConfigureAwait(false);
                var selection = _readers.Probe(candidate, cancellationToken);
                var outcome = selection.Kind switch
                {
                    ModelSourceSelectionKind.NotAModel => ModelItemOutcome.NotAModel,
                    ModelSourceSelectionKind.Unsupported => ModelItemOutcome.Unsupported,
                    ModelSourceSelectionKind.Ambiguous => ModelItemOutcome.Failed,
                    _ => (ModelItemOutcome?)null
                };
                var reason = selection.Kind switch
                {
                    ModelSourceSelectionKind.NotAModel => "No registered reader recognized model content.",
                    ModelSourceSelectionKind.Unsupported => selection.Matches[0].Result.Reason,
                    ModelSourceSelectionKind.Ambiguous => "Multiple registered readers recognized model content.",
                    _ => null
                };
                items[index] = new ModelOutputItem(item.Input, item.OutputPath, selection, outcome,
                    reason is null ? null : Bound(reason), item.OrphanedStages);
                if (selection.Kind == ModelSourceSelectionKind.Ambiguous)
                {
                    AddIssue(errors, "ambiguous-reader", reason!, index);
                }
            }
            catch (Exception error) when (IsPlanningFailure(error))
            {
                items[index] = WithOutcome(item, ModelItemOutcome.Failed, Bound(error.Message));
            }
        }
    }

    /// <summary>Scans each existing output parent once and records only exact model staging filenames.</summary>
    private static void ObserveStages(List<ModelOutputItem> items, List<ModelPlanIssue> errors,
        List<ModelPlanIssue> warnings, CancellationToken cancellationToken)
    {
        var grouped = items.Select((item, index) => (Item: item, Index: index))
            .Where(entry => entry.Item.OutputPath is not null)
            .GroupBy(entry => Path.GetDirectoryName(entry.Item.OutputPath!)!, ModelPathPolicy.Comparer);
        var retained = 0;
        foreach (var group in grouped)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!Directory.Exists(group.Key))
            {
                continue;
            }

            var byName = group.ToDictionary(entry => Path.GetFileName(entry.Item.OutputPath!)!,
                ModelPathPolicy.Comparer);
            var stages = new Dictionary<int, List<string>>();
            try
            {
                foreach (var path in Directory.EnumerateFiles(group.Key, "*.tmp", SearchOption.TopDirectoryOnly))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var name = Path.GetFileName(path);
                    if (!TryStageOutputName(name, out var outputName) ||
                        !byName.TryGetValue(outputName, out var entry))
                    {
                        continue;
                    }

                    if (++retained > MaximumOrphanedStages)
                    {
                        AddIssue(errors, "staging-budget",
                            "The model plan exceeds its orphaned-stage observation budget.");
                        return;
                    }

                    if (!stages.TryGetValue(entry.Index, out var list))
                    {
                        stages.Add(entry.Index, list = []);
                    }

                    list.Add(ModelPathPolicy.NormalizeAbsolute(path));
                    AddIssue(warnings, "orphaned-stage",
                        "An exact model staging file was left beside its output: " + path, entry.Index);
                }

                foreach (var (index, paths) in stages)
                {
                    paths.Sort(StringComparer.Ordinal);
                    var item = items[index];
                    items[index] = new ModelOutputItem(item.Input, item.OutputPath, item.Selection, item.Outcome,
                        item.Reason, paths.AsReadOnly());
                }
            }
            catch (Exception error) when (IsPlanningFailure(error))
            {
                AddIssue(errors, "staging-observation", error.Message);
            }
        }
    }

    /// <summary>Recognizes exactly the shared writer staging convention, without matching arbitrary temporary files.</summary>
    /// <param name="name">A file's basename.</param>
    /// <param name="outputName">The original output basename when recognition succeeds.</param>
    /// <returns>Whether the name is .output-name.32-hex-guid.tmp.</returns>
    internal static bool TryStageOutputName(string name, out string outputName)
    {
        outputName = string.Empty;
        if (!name.StartsWith('.') || !name.EndsWith(".tmp", StringComparison.Ordinal) || name.Length <= 38)
        {
            return false;
        }

        var separator = name.Length - 37;
        if (name[separator] != '.' || !Guid.TryParseExact(name.AsSpan(separator + 1, 32), "N", out _))
        {
            return false;
        }

        outputName = name[1..separator];
        return outputName.Length > 0;
    }

    /// <summary>Finds a blocking physical file in a destination's parent chain without creating directories.</summary>
    private static string? FindFileParent(string destination)
    {
        var current = Path.GetDirectoryName(destination);
        while (current is not null)
        {
            if (File.Exists(current))
            {
                return current;
            }

            if (Directory.Exists(current))
            {
                return null;
            }

            current = Path.GetDirectoryName(current);
        }

        return null;
    }

    /// <summary>Copies an item's planning data with one terminal outcome.</summary>
    private static ModelOutputItem WithOutcome(ModelOutputItem item, ModelItemOutcome outcome, string reason)
    {
        return new ModelOutputItem(item.Input, item.OutputPath, item.Selection, outcome, reason, item.OrphanedStages);
    }

    /// <summary>
    ///     Identifies ordinary input, filesystem, registry and dependency failures; cancellation and fatal faults
    ///     propagate.
    /// </summary>
    private static bool IsPlanningFailure(Exception error)
    {
        return error is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException
            or NotSupportedException
            or Win32Exception;
    }

    /// <summary>Retains bounded diagnostics without allowing repeated bad inputs to allocate unlimited error text.</summary>
    private static void AddIssue(List<ModelPlanIssue> issues, string code, string message, int? itemIndex = null)
    {
        if (issues.Count > MaximumIssues)
        {
            return;
        }

        issues.Add(issues.Count == MaximumIssues
            ? new ModelPlanIssue("additional-issues", "Additional planning diagnostics were omitted.")
            : new ModelPlanIssue(code, Bound(message), itemIndex));
    }

    /// <summary>Retains a diagnostic prefix and an explicit truncation marker when a provider exceeds its text budget.</summary>
    private static string Bound(string message)
    {
        return message.Length <= 2048 ? message : message[..2048] + " [truncated]";
    }
}
