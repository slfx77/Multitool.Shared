namespace Slfx77.Multitool.DevTools;

/// <summary>Judges first-party static dependencies against an ordered source layering.</summary>
/// <remarks>
///     <para>
///         This exists because no other check in this tool can express a layering rule.
///         <see cref="DependencyChecks" /> validates central NuGet versions and <see cref="ReviewChecks" />
///         validates review coverage; neither can say that a format reader must not reach into a game adapter.
///         The substrate a layering rule needs is the source inventory: every authored callable carries the file
///         it was declared in, every type declaration records its own file, and every resolved call and
///         type-signature dependency is already an edge between identities that map back to those files.
///     </para>
///     <para>
///         The judgement is therefore exactly as complete as the static graph beneath it, and it says so. It
///         reads the dependencies the analyzer resolved, not the ones a program can reach at runtime, and the
///         report carries both an explicit limitation list and a census of every edge it set aside and why. A
///         clean result means no resolved first-party dependency crosses the layering, which is a narrower claim
///         than "the layering holds" and must not be read as the wider one.
///     </para>
/// </remarks>
public static class LayeringChecks
{
    /// <summary>Judges every scoped, resolved, first-party dependency against the declared layer order.</summary>
    /// <param name="inventory">A source inventory carrying authored callables and static dependency edges.</param>
    /// <param name="policy">The ordered layering to judge against, most general layer first.</param>
    /// <returns>The violations, the file-to-layer assignment, and the coverage the judgement actually had.</returns>
    public static LayeringReport Check(SourceInventory inventory, LayeringPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(policy);
        Validate(policy);
        return new Judgement(inventory, policy).Run();
    }

    /// <summary>Rejects a layering that cannot be applied, rather than judging against a broken rule.</summary>
    private static void Validate(LayeringPolicy policy)
    {
        if (policy.SchemaVersion != 1 || policy.Layers is null || policy.Layers.Length < 2)
        {
            throw new InvalidDataException(
                "Layering policy requires schemaVersion 1 and at least two layers ordered most general first.");
        }

        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var layer in policy.Layers)
        {
            if (string.IsNullOrWhiteSpace(layer.Name) || !names.Add(layer.Name))
            {
                throw new InvalidDataException(
                    $"Layering policy requires a unique nonempty layer name; found '{layer.Name}'.");
            }

            if (layer.Paths is null or { Length: 0 } || layer.Paths.Any(string.IsNullOrWhiteSpace))
            {
                throw new InvalidDataException($"Layer {layer.Name} requires at least one nonempty path pattern.");
            }
        }

        foreach (var allowance in policy.Allowances ?? [])
        {
            if (string.IsNullOrWhiteSpace(allowance.From) || string.IsNullOrWhiteSpace(allowance.To)
                                                          || string.IsNullOrWhiteSpace(allowance.Reason))
            {
                throw new InvalidDataException(
                    "Every layering allowance requires a from pattern, a to pattern, and a recorded reason.");
            }
        }
    }

    /// <summary>Holds one judgement's accumulating state so no counter is threaded through an argument list.</summary>
    private sealed class Judgement
    {
        private readonly int[] _allowanceUse;
        private readonly LayerAllowance[] _allowances;
        private readonly Dictionary<string, LayerAssignment> _assignments = new(StringComparer.Ordinal);
        private readonly Dictionary<string, int> _census = new(StringComparer.Ordinal);
        private readonly SourceInventory _inventory;
        private readonly List<string> _issues = [];
        private readonly Dictionary<string, string> _methodFiles = new(StringComparer.Ordinal);
        private readonly LayeringPolicy _policy;
        private readonly Dictionary<string, HashSet<string>> _typeFiles = new(StringComparer.Ordinal);
        private readonly List<string> _unclassified = [];
        private readonly Dictionary<string, LayerViolation> _violations = new(StringComparer.Ordinal);

        /// <summary>Binds one inventory to one already-validated layering.</summary>
        /// <param name="inventory">The analyzed source inventory.</param>
        /// <param name="policy">The validated layering.</param>
        internal Judgement(SourceInventory inventory, LayeringPolicy policy)
        {
            _inventory = inventory;
            _policy = policy;
            _allowances = policy.Allowances ?? [];
            _allowanceUse = new int[_allowances.Length];
        }

        /// <summary>Classifies every scoped file, judges every resolved dependency, and reports the coverage.</summary>
        /// <returns>The completed layering report.</returns>
        internal LayeringReport Run()
        {
            MapTypeFiles();
            MapMethodFiles();
            ClassifyFiles();
            foreach (var edge in _inventory.Edges)
            {
                JudgeEdge(edge);
            }

            ReportTypesSplitAcrossLayers();
            if (_policy.RequireEveryScopedFileClassified)
            {
                _issues.AddRange(_unclassified.Select(file => $"{file}: no layer claims this scoped file."));
            }

            return new LayeringReport
            {
                CompleteSourceInventory = _inventory.Complete,
                Layers = _policy.Layers.Select(layer => layer.Name).ToArray(),
                Issues = _issues,
                Violations = _violations.Values
                    .OrderByDescending(violation => violation.Occurrences)
                    .ThenBy(violation => violation.FromFile, StringComparer.Ordinal)
                    .ThenBy(violation => violation.ToFile, StringComparer.Ordinal)
                    .ThenBy(violation => violation.From, StringComparer.Ordinal)
                    .ThenBy(violation => violation.To, StringComparer.Ordinal).ToList(),
                Files = _assignments.Values.OrderBy(file => file.File, StringComparer.Ordinal).ToList(),
                UnclassifiedFiles = _unclassified,
                EdgeCensus = _census.OrderBy(entry => entry.Key, StringComparer.Ordinal)
                    .ToDictionary(entry => entry.Key, entry => entry.Value, StringComparer.Ordinal),
                AllowancesApplied = _allowances
                    .Select((allowance, index) =>
                        new LayerAllowanceUse(allowance.From, allowance.To, allowance.Reason,
                            _allowanceUse[index]))
                    .ToList(),
                Limitations =
                [
                    "Only resolved first-party call and type-signature dependencies are judged. Reflection "
                    + "targets, dynamic dispatch, string-named types, dependency-injection wiring and build-time "
                    + "composition are invisible to this rule, and a clean result does not cover them.",
                    "A declared-target-runtime-dispatch call names the interface or virtual member the caller was "
                    + "written against, not the implementation that runs, so the layer judged is the contract's.",
                    "A file no layer claims is reported rather than assumed correct; its dependencies are judged "
                    + "in neither direction.",
                    "Counts come from the inventory as analyzed. If that inventory is incomplete this judgement "
                    + "is incomplete by exactly the same amount."
                ]
            };
        }

        /// <summary>Adds one to a named coverage counter, so every set-aside edge stays a reported number.</summary>
        /// <param name="key">The counter name.</param>
        private void Count(string key)
        {
            _census[key] = _census.GetValueOrDefault(key) + 1;
        }

        /// <summary>Maps each type identity to every authored file declaring part of it.</summary>
        private void MapTypeFiles()
        {
            foreach (var edge in _inventory.Edges)
            {
                if (edge.Kind != "contains-type" || string.IsNullOrEmpty(edge.Detail))
                {
                    continue;
                }

                if (!_typeFiles.TryGetValue(edge.To, out var files))
                {
                    files = new HashSet<string>(StringComparer.Ordinal);
                    _typeFiles[edge.To] = files;
                }

                files.Add(edge.Detail);
            }
        }

        /// <summary>Maps each authored callable identity to its declaring file.</summary>
        private void MapMethodFiles()
        {
            foreach (var method in _inventory.Methods)
            {
                if (!_methodFiles.TryAdd(method.Id, method.File))
                {
                    Count("duplicateMethodIdentities");
                }
            }
        }

        /// <summary>Assigns every scoped file to a layer, collecting the ones no layer claims.</summary>
        private void ClassifyFiles()
        {
            foreach (var file in _methodFiles.Values.Concat(_typeFiles.Values.SelectMany(set => set))
                         .Distinct(StringComparer.Ordinal)
                         .Where(InScope)
                         .OrderBy(file => file, StringComparer.Ordinal))
            {
                var assignment = Classify(file);
                if (assignment is null)
                {
                    _unclassified.Add(file);
                }
                else
                {
                    _assignments[file] = assignment;
                }
            }
        }

        /// <summary>Reports whether the layering governs one file at all.</summary>
        /// <param name="file">A repository-relative source file.</param>
        /// <returns>Whether the policy's scope covers it.</returns>
        private bool InScope(string file)
        {
            return _policy.Scope is null or { Length: 0 }
                   || _policy.Scope.Any(pattern => PathGlob.IsMatch(pattern, file));
        }

        /// <summary>Assigns one file to the layer whose pattern names the most of its path without a wildcard.</summary>
        /// <param name="file">A scoped, repository-relative source file.</param>
        /// <returns>The assignment, or null when no pattern claims the file.</returns>
        private LayerAssignment? Classify(string file)
        {
            (string Layer, string Pattern, int Rank, int Depth)? best = null;
            var ambiguous = false;
            for (var rank = 0; rank < _policy.Layers.Length; rank++)
            {
                foreach (var pattern in _policy.Layers[rank].Paths)
                {
                    if (!PathGlob.IsMatch(pattern, file))
                    {
                        continue;
                    }

                    // The more of a path a pattern spells out literally, the more specifically it claims that file,
                    // so a format directory beats the media category it sits inside without either being reordered.
                    var depth = PathGlob.LiteralDepth(pattern);
                    if (best is null || depth > best.Value.Depth)
                    {
                        best = (_policy.Layers[rank].Name, pattern, rank, depth);
                        ambiguous = false;
                    }
                    else if (depth == best.Value.Depth && rank != best.Value.Rank)
                    {
                        ambiguous = true;
                    }
                }
            }

            if (best is null)
            {
                return null;
            }

            if (ambiguous)
            {
                _issues.Add($"{file}: equally specific patterns in more than one layer claim this file; "
                            + $"the first declared layer '{best.Value.Layer}' was used.");
            }

            return new LayerAssignment(file, best.Value.Layer, best.Value.Pattern, best.Value.Rank);
        }

        /// <summary>Routes one inventory edge to the files it connects, or counts why it could not be judged.</summary>
        /// <param name="edge">One static dependency edge.</param>
        private void JudgeEdge(GraphEdge edge)
        {
            switch (edge.Kind)
            {
                case "call":
                    Count("callEdges");
                    if (!_methodFiles.TryGetValue(edge.From, out var callerFile))
                    {
                        Count("callEdgesWithoutAnAuthoredCaller");
                    }
                    else if (_methodFiles.TryGetValue(edge.To, out var calleeFile))
                    {
                        Judge(edge.Kind, edge.Resolution, callerFile, calleeFile, edge.From, edge.To);
                    }
                    else if (edge.Resolution == "unresolved")
                    {
                        Count("callEdgesTheAnalyzerCouldNotResolve");
                    }
                    else
                    {
                        Count("callEdgesLeavingAuthoredSource");
                    }

                    break;
                case "type-signature":
                    Count("typeSignatureEdges");
                    if (!_typeFiles.TryGetValue(edge.From, out var declaringFiles))
                    {
                        Count("typeSignatureEdgesWithoutAnAuthoredDeclaration");
                    }
                    else if (!_typeFiles.TryGetValue(edge.To, out var dependencyFiles))
                    {
                        Count("typeSignatureEdgesLeavingAuthoredSource");
                    }
                    else
                    {
                        foreach (var declaringFile in declaringFiles.OrderBy(file => file, StringComparer.Ordinal))
                        foreach (var dependencyFile in dependencyFiles.OrderBy(file => file, StringComparer.Ordinal))
                        {
                            Judge(edge.Kind, edge.Resolution, declaringFile, dependencyFile, edge.From, edge.To);
                        }
                    }

                    break;
                default:
                    Count("edgesOfAKindThisRuleDoesNotJudge");
                    break;
            }
        }

        /// <summary>Judges one resolved dependency between two files and records the outcome.</summary>
        /// <param name="edgeKind">The inventory edge kind that carried it.</param>
        /// <param name="resolution">How the analyzer resolved it.</param>
        /// <param name="fromFile">The depending file.</param>
        /// <param name="toFile">The depended-upon file.</param>
        /// <param name="from">The depending node identity.</param>
        /// <param name="to">The depended-upon node identity.</param>
        private void Judge(string edgeKind, string resolution, string fromFile, string toFile, string from, string to)
        {
            // A dependency inside one file cannot cross a layer, because a file has exactly one layer.
            if (string.Equals(fromFile, toFile, StringComparison.Ordinal))
            {
                Count("dependenciesWithinOneFile");
                return;
            }

            if (!_assignments.TryGetValue(fromFile, out var source)
                || !_assignments.TryGetValue(toFile, out var target))
            {
                Count("dependenciesWithAnUnscopedOrUnclassifiedEndpoint");
                return;
            }

            Count("dependenciesJudged");
            var rule = Rule(source, target);
            if (rule is null)
            {
                return;
            }

            var permitted = PermittingAllowance(fromFile, toFile);
            if (permitted >= 0)
            {
                _allowanceUse[permitted]++;
                Count("dependenciesPermittedByAnAllowance");
                return;
            }

            // The file pair belongs in the key, not just the node pair. A partial type declared across
            // several files is judged once per declaring file, so keying on the nodes alone collapses
            // those judgements into one record that names only the ordinal-first file - and an
            // allowance ledger derived from that report silently misses the pairs it never named.
            var key = string.Join('\n', rule, edgeKind, resolution, from, to, fromFile, toFile);
            _violations[key] = _violations.TryGetValue(key, out var existing)
                ? existing with { Occurrences = existing.Occurrences + 1 }
                : new LayerViolation(rule, edgeKind, resolution, source.Layer, source.Partition, fromFile, from,
                    target.Layer, target.Partition, toFile, to, 1);
        }

        /// <summary>Returns the rule a dependency breaks, or null when the layering permits it.</summary>
        /// <param name="source">The depending file's assignment.</param>
        /// <param name="target">The depended-upon file's assignment.</param>
        /// <returns>The broken rule's name, or null.</returns>
        private string? Rule(LayerAssignment source, LayerAssignment target)
        {
            // Depending on a more specific layer is the inversion this rule exists to name.
            if (target.Rank > source.Rank)
            {
                return "layer-order";
            }

            // Peers sit at one rank but are siblings; one game adapter reaching into another is a crossing the
            // rank comparison alone cannot see, so it is named separately and only where the layer asks for it.
            return target.Rank == source.Rank
                   && !string.Equals(source.Partition, target.Partition, StringComparison.Ordinal)
                   && _policy.Layers[source.Rank].IsolatePeers
                ? "peer-isolation"
                : null;
        }

        /// <summary>Finds the first recorded allowance permitting one file-to-file dependency.</summary>
        /// <param name="fromFile">The depending file.</param>
        /// <param name="toFile">The depended-upon file.</param>
        /// <returns>The allowance's index, or -1 when none permits it.</returns>
        private int PermittingAllowance(string fromFile, string toFile)
        {
            for (var index = 0; index < _allowances.Length; index++)
            {
                if (PathGlob.IsMatch(_allowances[index].From, fromFile)
                    && PathGlob.IsMatch(_allowances[index].To, toFile))
                {
                    return index;
                }
            }

            return -1;
        }

        /// <summary>Names each partial type whose declaring files landed in different layers.</summary>
        private void ReportTypesSplitAcrossLayers()
        {
            foreach (var type in _typeFiles
                         .Where(entry => entry.Value.Select(file => _assignments.GetValueOrDefault(file)?.Layer)
                             .Where(layer => layer is not null).Distinct(StringComparer.Ordinal).Count() > 1)
                         .OrderBy(entry => entry.Key, StringComparer.Ordinal))
            {
                _issues.Add($"{type.Key}: this type is declared across more than one layer, so its own layer is "
                            + "ambiguous and each dependency it carries was judged once from every declaring file.");
            }
        }
    }
}
