using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Slfx77.Multitool.DevTools;

/// <summary>Links captured source compilations using explicit, bounded framework choices without stale output assemblies.</summary>
internal static class ProjectReferenceResolver
{
    /// <summary>Links acyclic references in dependency order and reports unsupported/cyclic boundaries explicitly.</summary>
    /// <param name="projects">All selected and captured project/framework source compilations.</param>
    /// <param name="inventory">Receives project binding edges and limitations.</param>
    /// <param name="cancellationToken">Cancels graph construction and each dependency-order step.</param>
    /// <returns>Fresh compilations referring only to selected current source snapshots and existing external metadata.</returns>
    internal static IReadOnlyList<ProjectCompilation> Link(IReadOnlyList<ProjectCompilation> projects,
        SourceInventory inventory, CancellationToken cancellationToken)
    {
        var comparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        var byPath = projects.GroupBy(project => project.Project.Path, comparer)
            .ToDictionary(group => group.Key, group => group.ToArray(), comparer);
        var byId = projects.ToDictionary(project => project.Id, StringComparer.Ordinal);
        var bindings = new Dictionary<string, List<SourceProjectBinding>>(StringComparer.Ordinal);
        foreach (var project in projects)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var selected = new List<SourceProjectBinding>();
            foreach (var reference in project.Project.ProjectReferences)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var label = SourceDiscovery.Normalize(Path.GetRelativePath(inventory.RepositoryRoot, reference.Path));
                var targetId = "project-file:" + label;
                inventory.Nodes.Add(new GraphNode(targetId, "project", label));
                if (!reference.ReferenceOutputAssembly)
                {
                    inventory.Edges.Add(new GraphEdge(project.Id, targetId, "project-reference",
                        "excluded-from-compilation",
                        "Evaluated ReferenceOutputAssembly=false; retained as a project dependency only."));
                    continue;
                }

                if (reference.UnsupportedMetadata is not null)
                {
                    Unresolved(project.Id, targetId, "Unsupported reference metadata: " + reference.UnsupportedMetadata,
                        inventory);
                    continue;
                }

                if (reference.Aliases.Any(alias => alias != "global" && !SyntaxFacts.IsValidIdentifier(alias)))
                {
                    Unresolved(project.Id, targetId, "Invalid evaluated assembly alias; target is not guessed.",
                        inventory);
                    continue;
                }

                if (!byPath.TryGetValue(reference.Path, out var candidates))
                {
                    var reason = label.StartsWith("../", StringComparison.Ordinal)
                        ? "External project lies outside the selected source inventory."
                        : "Referenced project is missing, excluded, or failed source evaluation.";
                    Unresolved(project.Id, targetId, reason, inventory);
                    continue;
                }

                var target = SelectFramework(project.Project, reference, candidates);
                if (target is null)
                {
                    Unresolved(project.Id, targetId,
                        $"Unknown or ambiguous framework negotiation from {project.Project.Framework}; " +
                        $"requested {reference.Framework ?? "compatible source framework"}, available {string.Join(", ", candidates.Select(candidate => candidate.Project.Framework))}.",
                        inventory);
                    continue;
                }

                selected.Add(new SourceProjectBinding(target.Id, reference.Aliases));
            }

            bindings.Add(project.Id, selected);
        }

        var dependencies = bindings.ToDictionary(pair => pair.Key,
            pair => pair.Value.Select(binding => binding.ProjectId).ToHashSet(StringComparer.Ordinal),
            StringComparer.Ordinal);
        var dependents = projects.ToDictionary(project => project.Id, _ => new HashSet<string>(StringComparer.Ordinal),
            StringComparer.Ordinal);
        foreach (var (owner, targets) in dependencies)
        foreach (var target in targets)
            dependents[target].Add(owner);
        var pending = dependencies.ToDictionary(pair => pair.Key, pair => pair.Value.Count, StringComparer.Ordinal);
        var ready = new SortedSet<string>(pending.Where(pair => pair.Value == 0).Select(pair => pair.Key),
            StringComparer.Ordinal);
        var linked = new Dictionary<string, ProjectCompilation>(StringComparer.Ordinal);
        while (ready.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var id = ready.Min!;
            ready.Remove(id);
            linked.Add(id, LinkOne(byId[id], bindings[id], linked, inventory));
            foreach (var dependent in dependents[id])
            {
                pending[dependent]--;
                if (pending[dependent] == 0) ready.Add(dependent);
            }
        }

        // Kahn's remainder includes cycles and their dependents. Do not use traversal-order-dependent partial bindings.
        var remainder = byId.Keys.Where(id => !linked.ContainsKey(id)).ToHashSet(StringComparer.Ordinal);
        foreach (var id in remainder.Order(StringComparer.Ordinal))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var independent = new List<SourceProjectBinding>();
            foreach (var binding in bindings[id])
            {
                if (remainder.Contains(binding.ProjectId))
                    Unresolved(id, binding.ProjectId,
                        "Reference participates in or depends on a project-reference cycle; no cyclic source binding is guessed.",
                        inventory);
                else independent.Add(binding);
            }

            linked.Add(id, LinkOne(byId[id], independent, linked, inventory));
        }

        return projects.Select(project => linked[project.Id]).ToArray();
    }

    /// <summary>Selects an explicit/exact target or the same .NET runtime version's portable base for a platform caller.</summary>
    /// <param name="caller">The calling project's evaluated framework properties.</param>
    /// <param name="reference">Optional explicit target override.</param>
    /// <param name="candidates">Only current snapshots of the referenced project.</param>
    /// <returns>A uniquely justified framework, or null when compatibility/ambiguity needs unsupported negotiation.</returns>
    private static ProjectCompilation? SelectFramework(EvaluatedProject caller, EvaluatedProjectReference reference,
        ProjectCompilation[] candidates)
    {
        var requested = reference.Framework ?? caller.Framework;
        var exact = candidates.Where(candidate =>
            candidate.Project.Framework.Equals(requested, StringComparison.OrdinalIgnoreCase)).ToArray();
        if (exact.Length > 0) return exact.Length == 1 ? exact[0] : null;
        if (reference.Framework is not null || caller.PlatformIdentifier.Length == 0 ||
            caller.FrameworkIdentifier != ".NETCoreApp") return null;
        var portable = candidates.Where(candidate => candidate.Project.PlatformIdentifier.Length == 0
                                                     && candidate.Project.FrameworkIdentifier ==
                                                     caller.FrameworkIdentifier
                                                     && candidate.Project.FrameworkVersion == caller.FrameworkVersion)
            .ToArray();
        return portable.Length == 1 ? portable[0] : null;
    }

    /// <summary>Attaches available direct/transitive compilations, preserving aliases and explicit assembly-name conflicts.</summary>
    /// <param name="project">Snapshot whose own source compilation remains unchanged.</param>
    /// <param name="bindings">Only dependency-order-safe reference choices.</param>
    /// <param name="linked">Already completed dependency compilations.</param>
    /// <param name="inventory">Receives binding provenance and unresolved conflict diagnostics.</param>
    /// <returns>A new immutable Roslyn compilation with current source references.</returns>
    private static ProjectCompilation LinkOne(ProjectCompilation project, List<SourceProjectBinding> bindings,
        Dictionary<string, ProjectCompilation> linked, SourceInventory inventory)
    {
        var references = new Dictionary<Compilation, HashSet<string>>();
        foreach (var binding in bindings)
        {
            var target = linked[binding.ProjectId];
            var aliases = binding.Aliases.Length == 0 ? ["global"] : binding.Aliases;
            AddReference(target.Compilation, aliases, references);
            if (!project.Project.DisableTransitiveProjectReferences)
                foreach (var transitive in target.Compilation.References.OfType<CompilationReference>())
                {
                    // An alias belongs to its declaring project reference, not a downstream caller.
                    if (!transitive.Properties.Aliases.IsEmpty && !transitive.Properties.Aliases.Contains("global"))
                    {
                        Unresolved(project.Id, "assembly:" + transitive.Compilation.AssemblyName,
                            "Transitive reference has a non-global alias; restored visibility is not guessed.",
                            inventory);
                        continue;
                    }

                    AddReference(transitive.Compilation, ["global"], references);
                }
        }

        var conflicts = references.Keys
            .GroupBy(compilation => compilation.AssemblyName, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1 || string.Equals(group.Key, project.Compilation.AssemblyName,
                StringComparison.OrdinalIgnoreCase))
            .SelectMany(group => group).ToHashSet();
        foreach (var binding in bindings)
        {
            var target = linked[binding.ProjectId];
            if (conflicts.Contains(target.Compilation))
                Unresolved(project.Id, target.Id,
                    "Different current projects/frameworks have the same assembly name; semantic binding is ambiguous.",
                    inventory);
            else
                inventory.Edges.Add(new GraphEdge(project.Id, target.Id, "project-reference", "resolved-from-source",
                    "Bound to captured current source with an explicit/exact or same-version platform-to-portable framework choice."));
        }

        var sourceReferences = new List<MetadataReference>();
        foreach (var (compilation, aliases) in references)
        {
            if (conflicts.Contains(compilation))
            {
                Unresolved(project.Id, "assembly:" + compilation.AssemblyName,
                    "Different current projects/frameworks have the same assembly name; semantic binding is ambiguous.",
                    inventory);
                continue;
            }

            sourceReferences.Add(
                compilation.ToMetadataReference(aliases.Order(StringComparer.Ordinal).ToImmutableArray()));
        }

        return project with { Compilation = project.Compilation.AddReferences(sourceReferences) };
    }

    /// <summary>Merges aliases for the same exact immutable source compilation without duplicating its assembly.</summary>
    /// <param name="compilation">The current dependency compilation.</param>
    /// <param name="aliases">Explicit aliases contributing to this caller.</param>
    /// <param name="references">Per-caller reference set being assembled.</param>
    private static void AddReference(Compilation compilation, IEnumerable<string> aliases,
        Dictionary<Compilation, HashSet<string>> references)
    {
        if (!references.TryGetValue(compilation, out var current))
        {
            current = new HashSet<string>(StringComparer.Ordinal);
            references.Add(compilation, current);
        }

        current.UnionWith(aliases);
    }

    /// <summary>Emits an unresolved project edge with a diagnostic reason rather than using cached build outputs.</summary>
    /// <param name="owner">Calling project/framework graph identity.</param>
    /// <param name="target">Known or unresolved target identity.</param>
    /// <param name="reason">Specific unsupported boundary.</param>
    /// <param name="inventory">Mutable output artifact receiving the limitation.</param>
    private static void Unresolved(string owner, string target, string reason, SourceInventory inventory)
    {
        inventory.Nodes.Add(new GraphNode(target,
            target.StartsWith("assembly:", StringComparison.Ordinal) ? "unresolved" : "project", target));
        inventory.Edges.Add(new GraphEdge(owner, target, "project-reference", "unresolved", reason));
        inventory.Diagnostics.Add($"note: {owner}: {reason}");
    }
}
