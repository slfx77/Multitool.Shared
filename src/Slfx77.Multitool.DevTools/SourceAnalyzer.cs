using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Xml;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Slfx77.Multitool.DevTools;

/// <summary>Builds evaluated source inventories and conservative static semantic dependency graphs.</summary>
public static class SourceAnalyzer
{
    /// <summary>Evaluates selected projects and inventories authored C# callables without invoking build or restore targets.</summary>
    public static async Task<SourceInventory> AnalyzeAsync(string repositoryRoot, SourcePolicy policy,
        CancellationToken cancellationToken = default)
    {
        var root = Path.GetFullPath(repositoryRoot);
        var inventory = new SourceInventory
        {
            RepositoryRoot = root,
            ToolVersion = typeof(SourceAnalyzer).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
                .InformationalVersion ?? "unknown"
        };
        var sourceFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var evaluatedSources = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var projectPaths = SourceDiscovery.Projects(root, policy, inventory.Exclusions, sourceFiles);
        var semanticPaths = SemanticReferenceProjects.Select(root, policy.SemanticReferenceProjects, projectPaths)
            .ToHashSet(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
        if (projectPaths.Count == 0)
        {
            inventory.Diagnostics.Add("error: No managed projects found inside the selected source roots.");
        }

        var evaluatedProjects = new List<EvaluatedProject>();
        foreach (var path in projectPaths.Concat(semanticPaths).Order(StringComparer.Ordinal))
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                var evaluations = await MsBuildReader.ReadAsync(path, cancellationToken);
                if (evaluations.Count == 0)
                {
                    inventory.Diagnostics.Add($"error: No target framework evaluated for {Relative(root, path)}.");
                }

                foreach (var project in evaluations)
                {
                    evaluatedSources.UnionWith(project.Sources);
                    evaluatedProjects.Add(project);
                }
            }
            catch (Exception exception) when (exception is InvalidDataException or IOException or JsonException)
            {
                inventory.Diagnostics.Add($"error: {Relative(root, path)}: {exception.Message}");
            }
        }

        var captured = new List<ProjectCompilation>();
        foreach (var project in evaluatedProjects)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                captured.Add(PrepareProject(root, policy, project, inventory, semanticPaths.Contains(project.Path),
                    cancellationToken));
            }
            catch (Exception exception) when (exception is InvalidDataException or IOException or JsonException)
            {
                inventory.Diagnostics.Add($"error: {Relative(root, project.Path)}: {exception.Message}");
            }
        }

        var linked = ProjectReferenceResolver.Link(captured, inventory, cancellationToken);
        var projectOwners = linked.ToDictionary(project => (Compilation)project.Compilation, project => project.Id);
        foreach (var project in linked)
        {
            AnalyzeProject(root, project, projectOwners, inventory, cancellationToken);
        }

        foreach (var source in sourceFiles.Except(evaluatedSources, StringComparer.OrdinalIgnoreCase))
        {
            var relative = Relative(root, source);
            var exclusion = SourceDiscovery.Exclusion(relative, policy);
            inventory.Exclusions.Add(new ExcludedSource(relative, exclusion?.Kind ?? "not-compiled",
                exclusion?.Reason ??
                "Not included in Compile items for any evaluated project/framework; no authored-method coverage is claimed."));
        }

        return inventory with
        {
            Complete = !inventory.Diagnostics.Any(message => message.StartsWith("error:", StringComparison.Ordinal)),
            Projects = inventory.Projects.OrderBy(project => project.Id, StringComparer.Ordinal).ToList(),
            Methods = inventory.Methods.OrderBy(method => method.Id, StringComparer.Ordinal).ToList(),
            Exclusions = inventory.Exclusions.Distinct().OrderBy(item => item.Path, StringComparer.Ordinal).ToList(),
            AuditIssues = inventory.AuditIssues.Distinct().OrderBy(item => item.File, StringComparer.Ordinal)
                .ThenBy(item => item.Line).ThenBy(item => item.Rule, StringComparer.Ordinal).ToList(),
            Nodes = inventory.Nodes.DistinctBy(node => node.Id).OrderBy(node => node.Id, StringComparer.Ordinal)
                .ToList(),
            Edges = inventory.Edges.Distinct().OrderBy(edge => edge.From, StringComparer.Ordinal)
                .ThenBy(edge => edge.To, StringComparer.Ordinal).ThenBy(edge => edge.Kind, StringComparer.Ordinal)
                .ToList()
        };
    }

    /// <summary>Analyzes one framework independently to keep conditional sources and identities explicit.</summary>
    private static ProjectCompilation PrepareProject(string root, SourcePolicy policy, EvaluatedProject project,
        SourceInventory inventory, bool semanticOnly, CancellationToken cancellationToken)
    {
        var projectPath = Relative(root, project.Path);
        var projectId = $"project:{projectPath}@{project.Framework}";
        inventory.Nodes.Add(new GraphNode(projectId, semanticOnly ? "semantic-project" : "project",
            $"{projectPath} ({project.Framework})"));
        if (semanticOnly)
        {
            inventory.Exclusions.Add(new ExcludedSource(projectPath, "semantic-reference-project",
                    $"{projectId}: Explicit source compilation for type binding only; no authored bodies are inventoried.")
                { SourceHash = ReportJson.HashFile(project.Path) });
        }

        AddProjectDependencies(root, project, projectId, inventory);
        var trees = new List<SyntaxTree>();
        var generatedTrees = new List<SyntaxTree>();
        var fileHashes = new Dictionary<string, string>(StringComparer.Ordinal);
        var parseOptions = new CSharpParseOptions(LanguageVersion.Preview, preprocessorSymbols: project.Constants);
        foreach (var source in project.Sources.Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.Ordinal))
        {
            var relative = Relative(root, source);
            if (semanticOnly)
            {
                SemanticReferenceProjects.RequireContainedFile(root, relative);
            }

            var exclusion = SourceDiscovery.Exclusion(relative, policy);
            if (!semanticOnly && exclusion is not null)
            {
                inventory.Exclusions.Add(new ExcludedSource(relative, exclusion.Kind, exclusion.Reason));
                continue;
            }

            if (relative.StartsWith("../", StringComparison.Ordinal))
            {
                inventory.Exclusions.Add(new ExcludedSource(relative, "external-linked-source",
                    "Source is outside the selected repository."));
                inventory.Diagnostics.Add(
                    $"error: Linked source requires its own explicit repository inventory: {relative}");
                continue;
            }

            if (!File.Exists(source))
            {
                inventory.Diagnostics.Add(
                    $"error: Evaluated compile item is missing: {relative} ({project.Framework}).");
                continue;
            }

            var bytes = File.ReadAllBytes(source);
            using var input = new MemoryStream(bytes, false);
            using var reader = new StreamReader(input, Encoding.UTF8, true);
            var text = reader.ReadToEnd();
            if (semanticOnly)
            {
                var tree = CSharpSyntaxTree.ParseText(text, parseOptions, source, cancellationToken: cancellationToken);
                inventory.Exclusions.Add(new ExcludedSource(relative, "semantic-reference-source",
                        $"{projectId}: Evaluated Compile input retained only for semantic binding; no authored-body or audit coverage.")
                    { SourceHash = Convert.ToHexString(SHA256.HashData(bytes)) });
                foreach (var diagnostic in tree.GetDiagnostics(cancellationToken)
                             .Where(item => item.Severity == DiagnosticSeverity.Error))
                {
                    inventory.Diagnostics.Add($"error: Semantic input syntax: {relative}: {diagnostic}");
                }

                generatedTrees.Add(tree);
                continue;
            }

            if (IsGenerated(relative, text))
            {
                inventory.Exclusions.Add(new ExcludedSource(relative, "generated",
                    "Generated filename, output directory, or auto-generated header."));
                generatedTrees.Add(CSharpSyntaxTree.ParseText(text, parseOptions, source,
                    cancellationToken: cancellationToken));
                continue;
            }

            if (HasExcludedSegment(relative))
            {
                inventory.Exclusions.Add(new ExcludedSource(relative, "imported-or-native",
                    "Compile item is under an excluded vendor or native directory."));
                continue;
            }

            fileHashes[source] = Convert.ToHexString(SHA256.HashData(bytes));
            trees.Add(CSharpSyntaxTree.ParseText(text, parseOptions, source, cancellationToken: cancellationToken));
        }

        inventory.Projects.Add(new ProjectRecord(projectId, projectPath, project.Framework, trees.Count));
        if (project.ImplicitUsings)
        {
            generatedTrees.Add(CSharpSyntaxTree.ParseText("""
                                                          global using System;
                                                          global using System.Collections.Generic;
                                                          global using System.IO;
                                                          global using System.Linq;
                                                          global using System.Net.Http;
                                                          global using System.Threading;
                                                          global using System.Threading.Tasks;
                                                          """, parseOptions, cancellationToken: cancellationToken));
        }

        var references = ReadMetadataReferences(project, projectId, inventory);
        var outputKind = project.OutputType switch
        {
            "Exe" => OutputKind.ConsoleApplication,
            "WinExe" => OutputKind.WindowsApplication,
            _ => OutputKind.DynamicallyLinkedLibrary
        };
        var compilation = CSharpCompilation.Create(project.AssemblyName, trees.Concat(generatedTrees), references,
            new CSharpCompilationOptions(outputKind, allowUnsafe: true));
        compilation = SourceAssemblyIdentity.Apply(root, project, projectId, compilation, inventory, semanticOnly,
            cancellationToken);
        return new ProjectCompilation(project, projectPath, projectId, trees, fileHashes, compilation);
    }

    /// <summary>Inventories declarations before walking calls with a tree-local semantic model and complete source identities.</summary>
    /// <param name="root">Absolute selected repository root.</param>
    /// <param name="snapshot">Captured source compilation and exact raw file hashes.</param>
    /// <param name="projectOwners">Ownership of every immutable linked source compilation.</param>
    /// <param name="inventory">Receives authored callables, audit findings and dependency edges.</param>
    /// <param name="cancellationToken">Cancels syntax traversal and semantic queries.</param>
    private static void AnalyzeProject(string root, ProjectCompilation snapshot,
        Dictionary<Compilation, string> projectOwners, SourceInventory inventory, CancellationToken cancellationToken)
    {
        var project = snapshot.Project;
        var projectPath = snapshot.Path;
        var projectId = snapshot.Id;
        var trees = snapshot.Trees;
        var fileHashes = snapshot.FileHashes;
        var compilation = snapshot.Compilation;
        var assemblyOwners = new Dictionary<IAssemblySymbol, string>(SymbolEqualityComparer.Default)
            { [compilation.Assembly] = projectId };
        foreach (var reference in compilation.References.OfType<CompilationReference>())
        {
            if (projectOwners.TryGetValue(reference.Compilation, out var owner)
                && compilation.GetAssemblyOrModuleSymbol(reference) is IAssemblySymbol assembly)
            {
                assemblyOwners[assembly] = owner;
            }
        }

        var topLevelFiles = trees.Count(tree => tree.GetRoot(cancellationToken) is CompilationUnitSyntax unit
                                                && unit.Members.OfType<GlobalStatementSyntax>().Any());
        if (topLevelFiles > 1)
        {
            inventory.Diagnostics.Add(
                $"error: Multiple top-level statement files in {projectId}; each authored body is inventoried, but a unique entry point is not assumed.");
        }

        // Retain declarations and their identities, not every tree's bound-body cache, between passes.
        var methods = new List<(SyntaxNode Node, IMethodSymbol? Symbol, MethodRecord Record)>();
        foreach (var tree in trees)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var syntax = tree.GetRoot(cancellationToken);
            foreach (var diagnostic in tree.GetDiagnostics(cancellationToken)
                         .Where(item => item.Severity == DiagnosticSeverity.Error))
            {
                inventory.Diagnostics.Add($"error: Syntax coverage: {Relative(root, tree.FilePath)}: {diagnostic}");
            }

            var model = compilation.GetSemanticModel(tree, true);
            var relative = Relative(root, tree.FilePath);
            AuditPartials(root, relative, syntax, model, inventory);
            if (syntax is CompilationUnitSyntax unit && unit.Members.OfType<GlobalStatementSyntax>().Any())
            {
                var globals = unit.Members.OfType<GlobalStatementSyntax>().ToArray();
                var id = projectId + "::top-level:" + relative;
                var symbol = topLevelFiles == 1 ? compilation.GetEntryPoint(cancellationToken) : null;
                var line = tree.GetLineSpan(globals[0].Span, cancellationToken).StartLinePosition.Line + 1;
                var documented = HasDocumentation(globals[0]);
                var method = new MethodRecord(id, projectPath, project.Framework,
                    "Top-level statements (" + relative + ")",
                    relative, line, "TopLevelStatements", ReportJson.Hash(unit.ToFullString()),
                    fileHashes[tree.FilePath], documented, BranchPoints(unit));
                inventory.Methods.Add(method);
                inventory.Nodes.Add(new GraphNode(id, "method", method.Symbol));
                inventory.Edges.Add(new GraphEdge(projectId, id, "contains-method", "resolved"));
                if (!documented)
                {
                    inventory.AuditIssues.Add(new AuditIssue("XML_DOCUMENTATION", relative, line, method.Symbol,
                        "Authored top-level work has no callable XML summary; a documented explicit entry point can make this contract reviewable."));
                }

                if (symbol is null)
                {
                    inventory.Diagnostics.Add($"error: Top-level entry point could not be resolved: {relative}:{line}");
                }

                methods.Add((unit, symbol, method));
            }

            foreach (var node in syntax.DescendantNodes().Where(IsCallable))
            {
                var symbol = CallableSymbol(node, model, cancellationToken);
                var identity = symbol is null
                    ? $"unresolved:{relative}:{node.SpanStart}"
                    : SymbolIdentity(symbol);
                if (symbol?.IsPartialDefinition == true && symbol.PartialImplementationPart is not null)
                {
                    identity += "::partial-declaration";
                }

                var id = projectId + "::" + identity;
                var documented = HasDocumentation(node);
                var invalidLocalXml = node is LocalFunctionStatementSyntax && node.GetLeadingTrivia()
                    .Any(trivia => trivia.GetStructure() is DocumentationCommentTriviaSyntax);
                var structuredLocal = !invalidLocalXml && HasStructuredLocalDocumentation(node);
                var line = tree.GetLineSpan(node.Span, cancellationToken).StartLinePosition.Line + 1;
                var method = new MethodRecord(id, projectPath, project.Framework, symbol?.ToDisplayString() ?? identity,
                    relative, line, node.Kind().ToString(), ReportJson.Hash(node.ToFullString()),
                    fileHashes[tree.FilePath],
                    documented, BranchPoints(node), structuredLocal);
                inventory.Methods.Add(method);
                inventory.Nodes.Add(new GraphNode(id, "method", method.Symbol));
                inventory.Edges.Add(new GraphEdge(projectId, id, "contains-method", "resolved"));
                if (invalidLocalXml)
                {
                    inventory.AuditIssues.Add(new AuditIssue("INVALID_LOCAL_XML_DOCUMENTATION", relative, line,
                        method.Symbol,
                        "C# does not support XML documentation on local functions (CS1587); use an adjacent structured ordinary-comment summary."));
                }
                else if (!documented && !structuredLocal)
                {
                    inventory.AuditIssues.Add(new AuditIssue("XML_DOCUMENTATION", relative, line, method.Symbol,
                        node is LocalFunctionStatementSyntax
                            ? "Authored local function requires an adjacent structured ordinary-comment summary."
                            : "Authored callable requires an XML summary describing its current behavior."));
                }

                if (symbol is null)
                {
                    inventory.Diagnostics.Add($"error: Callable symbol could not be resolved: {relative}:{line}");
                }

                methods.Add((node, symbol, method));
            }

            AddTypes(projectId, relative, syntax, model, assemblyOwners, inventory, cancellationToken);
        }

        var localIds = new Dictionary<ISymbol, string>(SymbolEqualityComparer.Default);
        foreach (var method in methods.Where(item => item.Symbol is not null))
        {
            localIds.TryAdd(method.Symbol!.OriginalDefinition, method.Record.Id);
        }

        // The complete declaration index preserves forward calls; grouping keeps the original tree/method order.
        foreach (var treeMethods in methods.GroupBy(method => method.Node.SyntaxTree))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var model = compilation.GetSemanticModel(treeMethods.Key, true);
            foreach (var method in treeMethods)
            {
                AddCalls(method.Node, method.Record.Id, model, localIds, assemblyOwners, inventory,
                    cancellationToken);
            }
        }

        inventory.Diagnostics.Add(
            $"note: {projectId}: Static calls do not enumerate possible virtual/interface targets, "
            + "reflection targets, or generated bodies. Unresolved semantic calls are emitted explicitly. "
            + "Anonymous-function implementation methods remain part of their authored enclosing callable.");
    }

    /// <summary>Recognizes authored method, constructor, operator, accessor, and local-function declarations.</summary>
    private static bool IsCallable(SyntaxNode node)
    {
        return node is BaseMethodDeclarationSyntax or LocalFunctionStatementSyntax
               || node is TypeDeclarationSyntax { ParameterList: not null }
               || node is AccessorDeclarationSyntax { Body: not null } or AccessorDeclarationSyntax
               {
                   ExpressionBody: not null
               }
               || node is PropertyDeclarationSyntax { ExpressionBody: not null } or IndexerDeclarationSyntax
               {
                   ExpressionBody: not null
               };
    }

    /// <summary>Returns a declared callable symbol, including expression-bodied property getters.</summary>
    private static IMethodSymbol? CallableSymbol(SyntaxNode node, SemanticModel model,
        CancellationToken cancellationToken)
    {
        return model.GetDeclaredSymbol(node, cancellationToken) switch
        {
            IMethodSymbol method => method,
            IPropertySymbol property => property.GetMethod,
            INamedTypeSymbol type => type.InstanceConstructors.FirstOrDefault(constructor =>
                !constructor.IsImplicitlyDeclared),
            _ => null
        };
    }

    /// <summary>Produces identities stable across line-number changes and qualified by containing local-function scope.</summary>
    private static string SymbolIdentity(IMethodSymbol symbol)
    {
        if (symbol.MethodKind == MethodKind.LocalFunction && symbol.ContainingSymbol is IMethodSymbol owner)
        {
            return SymbolIdentity(owner) + "::local:" +
                   symbol.ToDisplayString(SymbolDisplayFormat.CSharpErrorMessageFormat);
        }

        var documentationId = symbol.GetDocumentationCommentId();
        if (documentationId is not null)
        {
            return documentationId;
        }

        return (symbol.ContainingSymbol is IMethodSymbol parent
                   ? SymbolIdentity(parent)
                   : symbol.ContainingSymbol.ToDisplayString())
               + "::" + symbol.ToDisplayString(SymbolDisplayFormat.CSharpErrorMessageFormat);
    }

    /// <summary>Accepts substantive XML summaries on a callable or its containing property.</summary>
    private static bool HasDocumentation(SyntaxNode node)
    {
        var owner = node is AccessorDeclarationSyntax ? node.Parent?.Parent ?? node : node;
        return owner.GetLeadingTrivia().Select(trivia => trivia.GetStructure())
            .OfType<DocumentationCommentTriviaSyntax>()
            .SelectMany(comment => comment.Content.OfType<XmlElementSyntax>())
            .Any(element => element.StartTag.Name.LocalName.ValueText == "summary"
                            && element.Content.ToFullString().Any(char.IsLetterOrDigit));
    }

    /// <summary>Recognizes a compiler-valid structured ordinary summary immediately before a local function only.</summary>
    /// <param name="node">The authored declaration whose leading trivia is inspected.</param>
    /// <returns>Whether one well-formed, substantive summary documents the local function.</returns>
    /// <remarks>
    ///     Blank lines, directives and other trivia stop adjacency. Only ordinary line-comment trivia is parsed, never
    ///     strings or body text. Work and temporary storage are linear in the adjacent comment length; DTDs are prohibited.
    ///     The substantive-content criterion matches XML summaries, without making ordinary members exempt from XML.
    /// </remarks>
    private static bool HasStructuredLocalDocumentation(SyntaxNode node)
    {
        if (node is not LocalFunctionStatementSyntax)
        {
            return false;
        }

        var trivia = node.GetLeadingTrivia();
        var lines = new List<string>();
        var lineBreaks = 0;
        for (var index = trivia.Count - 1; index >= 0; index--)
        {
            var item = trivia[index];
            if (item.IsKind(SyntaxKind.WhitespaceTrivia))
            {
                continue;
            }

            if (item.IsKind(SyntaxKind.EndOfLineTrivia))
            {
                if (++lineBreaks > 1)
                {
                    break;
                }

                continue;
            }

            if (!item.IsKind(SyntaxKind.SingleLineCommentTrivia))
            {
                break;
            }

            lines.Add(item.ToString()[2..]);
            lineBreaks = 0;
        }

        if (lines.Count == 0)
        {
            return false;
        }

        lines.Reverse();
        using var text = new StringReader("<documentation>" + string.Join("\n", lines) + "</documentation>");
        using var reader = XmlReader.Create(text, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null
        });
        try
        {
            var document = XDocument.Load(reader);
            var summaries = document.Root!.Elements()
                .Where(element => element.Name.LocalName == "summary").ToArray();
            return summaries.Length == 1 && summaries[0].Nodes()
                .Any(content => content.ToString(SaveOptions.DisableFormatting).Any(char.IsLetterOrDigit));
        }
        catch (XmlException)
        {
            return false;
        }
    }

    /// <summary>Counts visible branch syntax as an inventory metric, not an asymptotic complexity claim.</summary>
    private static int BranchPoints(SyntaxNode node)
    {
        return ScopeDescendants(node)
            .Count(child => child is IfStatementSyntax or ForStatementSyntax or ForEachStatementSyntax
                                or WhileStatementSyntax
                                or DoStatementSyntax or ConditionalExpressionSyntax or SwitchExpressionArmSyntax
                                or CatchClauseSyntax
                            || child.IsKind(SyntaxKind.LogicalAndExpression) ||
                            child.IsKind(SyntaxKind.LogicalOrExpression));
    }

    /// <summary>Audits authored partial declarations while recording the exact generator or XAML exception basis.</summary>
    private static void AuditPartials(string root, string relative, SyntaxNode syntax, SemanticModel model,
        SourceInventory inventory)
    {
        foreach (var declaration in syntax.DescendantNodes().OfType<TypeDeclarationSyntax>()
                     .Where(type => type.Modifiers.Any(SyntaxKind.PartialKeyword)))
        {
            var symbol = model.GetDeclaredSymbol(declaration);
            var symbolName = symbol?.ToDisplayString() ?? declaration.Identifier.ValueText;
            var line = declaration.SyntaxTree.GetLineSpan(declaration.Span).StartLinePosition.Line + 1;
            var source = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
            var xaml = (source.EndsWith(".xaml.cs", StringComparison.OrdinalIgnoreCase) && File.Exists(source[..^3]))
                       || symbol?.DeclaringSyntaxReferences.Any(reference =>
                           reference.SyntaxTree.FilePath.EndsWith(".xaml.cs", StringComparison.OrdinalIgnoreCase)
                           && File.Exists(reference.SyntaxTree.FilePath[..^3])) == true;
            var generated = symbol?.BaseType?.Name == "JsonSerializerContext"
                            || HasWinRtGeneratorRequirement(symbol, model)
                            || declaration.DescendantNodes().OfType<AttributeSyntax>().Any(attribute =>
                                attribute.Name.ToString() is "GeneratedRegex" or "GeneratedRegexAttribute"
                                    or "LibraryImport" or "LibraryImportAttribute"
                                    or "System.Text.RegularExpressions.GeneratedRegex"
                                    or "System.Runtime.InteropServices.LibraryImport");
            if (xaml || generated)
            {
                inventory.Exclusions.Add(new ExcludedSource(relative + "#" + symbolName, "partial-exception",
                    xaml
                        ? "Paired XAML code-behind requires a generated partial declaration."
                        : "JSON, regex, or interop source generation requires a partial declaration."));
            }
            else
            {
                inventory.AuditIssues.Add(new AuditIssue("NON_GENERATED_PARTIAL", relative, line, symbolName,
                    "Authored partial type has no recognized XAML or source-generator requirement."));
            }
        }
    }

    /// <summary>
    ///     Recognizes this type's WinRT generator marker across partial declarations, including an explicit WinRT
    ///     spelling or import when target metadata is unavailable.
    /// </summary>
    /// <param name="symbol">The merged type symbol; resolved attributes from other namespaces never qualify.</param>
    /// <param name="model">Current tree model; sibling attribute bindings are inspected without retaining their models.</param>
    private static bool HasWinRtGeneratorRequirement(INamedTypeSymbol? symbol, SemanticModel model)
    {
        if (symbol is null)
        {
            return false;
        }

        foreach (var attribute in symbol.GetAttributes())
        {
            if (attribute.AttributeClass is { TypeKind: not TypeKind.Error } resolved)
            {
                if (resolved.ToDisplayString() == "WinRT.GeneratedWinRTExposedTypeAttribute")
                {
                    return true;
                }

                continue;
            }

            if (attribute.ApplicationSyntaxReference?.GetSyntax() is not AttributeSyntax syntax
                || syntax.Parent?.Parent is not TypeDeclarationSyntax)
            {
                continue;
            }

            var marker = syntax.Name switch
            {
                IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
                QualifiedNameSyntax { Right: IdentifierNameSyntax identifier } => identifier.Identifier.ValueText,
                _ => null
            };
            if (marker is not ("GeneratedWinRTExposedType" or "GeneratedWinRTExposedTypeAttribute"))
            {
                continue;
            }

            var attributeModel = syntax.SyntaxTree == model.SyntaxTree
                ? model
                : model.Compilation.GetSemanticModel(syntax.SyntaxTree);
            if (syntax.Name is QualifiedNameSyntax qualified)
            {
                if (IsWinRtNamespace(qualified.Left, attributeModel))
                {
                    return true;
                }
            }
            else if (syntax.Name is IdentifierNameSyntax identifier)
            {
                if (attributeModel.GetAliasInfo(identifier) is not null)
                {
                    continue;
                }

                var imports = syntax.Ancestors().OfType<BaseNamespaceDeclarationSyntax>()
                    .SelectMany(declaration => declaration.Usings)
                    .Concat(syntax.SyntaxTree.GetCompilationUnitRoot().Usings);
                if (imports.Any(import => import.Alias is null && !import.StaticKeyword.IsKind(SyntaxKind.StaticKeyword)
                                                               && import.Name is { } name &&
                                                               IsWinRtNamespace(name, attributeModel)))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>
    ///     Accepts only the global WinRT namespace or its unresolved spelling, rejecting aliases, foreign relative
    ///     namespaces and ambiguous bindings.
    /// </summary>
    /// <param name="name">Attribute qualifier or namespace-import name from the supplied model's tree.</param>
    /// <param name="model">Semantic model used to resolve global aliases and relative namespace lookup.</param>
    private static bool IsWinRtNamespace(NameSyntax name, SemanticModel model)
    {
        var globallyQualified = name is AliasQualifiedNameSyntax
        {
            Alias.Identifier.ValueText: "global", Name.Identifier.ValueText: "WinRT"
        };
        if (!globallyQualified && (name is not IdentifierNameSyntax { Identifier.ValueText: "WinRT" } identifier
                                   || model.GetAliasInfo(identifier) is not null))
        {
            return false;
        }

        var binding = model.GetSymbolInfo(name);
        return binding.CandidateSymbols.IsEmpty && (binding.Symbol is null
                                                    || binding.Symbol is INamespaceSymbol
                                                    {
                                                        Name: "WinRT", ContainingNamespace.IsGlobalNamespace: true
                                                    });
    }

    /// <summary>Records type ownership and statically declared base/signature dependencies.</summary>
    /// <param name="projectId">The owning project/framework evaluation identity.</param>
    /// <param name="relative">This syntax tree's repository-relative path, carried so a type is attributable to a file.</param>
    /// <param name="syntax">The syntax tree root being inventoried.</param>
    /// <param name="model">The tree's semantic model.</param>
    /// <param name="assemblyOwners">Assembly symbols as seen by this compilation.</param>
    /// <param name="inventory">Receives type nodes and their declared dependency edges.</param>
    /// <param name="cancellationToken">Cancels a large traversal.</param>
    private static void AddTypes(string projectId, string relative, SyntaxNode syntax, SemanticModel model,
        Dictionary<IAssemblySymbol, string> assemblyOwners, SourceInventory inventory,
        CancellationToken cancellationToken)
    {
        foreach (var declaration in syntax.DescendantNodes()
                     .Where(child => child is BaseTypeDeclarationSyntax or DelegateDeclarationSyntax))
        {
            if (model.GetDeclaredSymbol(declaration, cancellationToken) is not INamedTypeSymbol type)
            {
                continue;
            }

            var typeId = projectId + "::type:" + type.ToDisplayString();
            inventory.Nodes.Add(new GraphNode(typeId, "type", type.ToDisplayString()));
            // The declaring file travels with the ownership edge: a type node alone carries no path, and a
            // path-based rule such as LayeringChecks cannot place a type without one. A partial type yields
            // one edge per declaring file, which keeps the split visible rather than collapsing it.
            inventory.Edges.Add(new GraphEdge(projectId, typeId, "contains-type", "resolved", relative));
            var referenced = new List<ITypeSymbol?> { type.BaseType };
            referenced.AddRange(type.Interfaces);
            foreach (var member in type.GetMembers())
            {
                switch (member)
                {
                    case IFieldSymbol field:
                        referenced.Add(field.Type);
                        break;
                    case IPropertySymbol property:
                        referenced.Add(property.Type);
                        break;
                    case IEventSymbol eventSymbol:
                        referenced.Add(eventSymbol.Type);
                        break;
                    case IMethodSymbol method:
                        referenced.Add(method.ReturnType);
                        referenced.AddRange(method.Parameters.Select(parameter => parameter.Type));
                        break;
                }
            }

            referenced.AddRange(declaration
                .DescendantNodes(child => child == declaration ||
                                          child is not (BaseTypeDeclarationSyntax or DelegateDeclarationSyntax))
                .OfType<TypeSyntax>().Where(typeSyntax => !IsLanguageOnlySyntax(typeSyntax, model, cancellationToken))
                .Select(typeSyntax => model.GetTypeInfo(typeSyntax, cancellationToken).Type));
            foreach (var dependency in referenced.Where(typeSymbol => typeSymbol is not null)
                         .SelectMany(typeSymbol => ExpandTypes(typeSymbol!))
                         .Distinct<INamedTypeSymbol>(SymbolEqualityComparer.Default))
            {
                var dependencyId = AssemblyOwner(dependency.ContainingAssembly, assemblyOwners)
                                   + "::type:" + dependency.OriginalDefinition.ToDisplayString();
                inventory.Nodes.Add(
                    new GraphNode(dependencyId, "type", dependency.OriginalDefinition.ToDisplayString()));
                inventory.Edges.Add(new GraphEdge(typeId, dependencyId, "type-signature",
                    dependency.TypeKind == TypeKind.Error ? "unresolved" : "resolved"));
            }
        }
    }

    /// <summary>Recognizes only semantic language constructs that use identifier-shaped syntax without denoting a type.</summary>
    /// <param name="syntax">One candidate from type/signature traversal; argument descendants are visited independently.</param>
    /// <param name="model">Current source semantic model.</param>
    /// <param name="cancellationToken">Cancels operation and constraint-symbol resolution.</param>
    /// <returns>Whether this exact operator/constraint identifier must not create a pseudo-type edge.</returns>
    private static bool IsLanguageOnlySyntax(TypeSyntax syntax, SemanticModel model,
        CancellationToken cancellationToken)
    {
        if (syntax.Parent is InvocationExpressionSyntax invocation && invocation.Expression == syntax
                                                                   && model.GetOperation(invocation,
                                                                       cancellationToken) is INameOfOperation)
        {
            return true;
        }

        return syntax is IdentifierNameSyntax { Identifier.Text: "notnull" }
               && syntax.Parent is TypeConstraintSyntax { Parent: TypeParameterConstraintClauseSyntax clause }
               && model.GetSymbolInfo(clause.Name, cancellationToken).Symbol is ITypeParameterSymbol
               {
                   HasNotNullConstraint: true
               };
    }

    /// <summary>Includes array, pointer, and generic-argument types in signature dependency edges.</summary>
    private static IEnumerable<INamedTypeSymbol> ExpandTypes(ITypeSymbol type)
    {
        if (type is INamedTypeSymbol named)
        {
            yield return named;
            foreach (var argument in named.TypeArguments.Where(argument =>
                         !SymbolEqualityComparer.Default.Equals(argument, named)))
            foreach (var child in ExpandTypes(argument))
            {
                yield return child;
            }
        }
        else if (type is IArrayTypeSymbol array)
        {
            foreach (var child in ExpandTypes(array.ElementType))
            {
                yield return child;
            }
        }
        else if (type is IPointerTypeSymbol pointer)
        {
            foreach (var child in ExpandTypes(pointer.PointedAtType))
            {
                yield return child;
            }
        }
    }

    /// <summary>Records direct call sites and distinguishes unknown, dynamic, and virtual dispatch.</summary>
    private static void AddCalls(SyntaxNode node, string caller, SemanticModel model,
        Dictionary<ISymbol, string> localIds, Dictionary<IAssemblySymbol, string> assemblyOwners,
        SourceInventory inventory, CancellationToken cancellationToken)
    {
        var scope = ScopeDescendants(node).ToArray();
        foreach (var call in scope.Where(child => child is InvocationExpressionSyntax
                     or BaseObjectCreationExpressionSyntax
                     or ConstructorInitializerSyntax))
        {
            if (model.GetOperation(call, cancellationToken) is INameOfOperation)
            {
                continue;
            }

            var symbol = model.GetSymbolInfo(call, cancellationToken).Symbol as IMethodSymbol;
            if (symbol is null)
            {
                var position = call.GetLocation().GetLineSpan().StartLinePosition;
                var expression = call.ToString();
                var id = caller + "::unresolved:" + position.Line + ":" + position.Character;
                inventory.Nodes.Add(new GraphNode(id, "unresolved", expression));
                inventory.Edges.Add(new GraphEdge(caller, id, "call", "unresolved",
                    "Dynamic dispatch, missing metadata, or unresolved overload; target is not guessed."));
                continue;
            }

            AddResolvedCall(caller, symbol, localIds, assemblyOwners, inventory);
            if (symbol.ContainingNamespace.ToDisplayString().StartsWith("System.Reflection", StringComparison.Ordinal)
                || symbol.ContainingType.ToDisplayString() == "System.Activator"
                || (symbol.ContainingType.ToDisplayString() == "System.Type" &&
                    symbol.Name.StartsWith("Get", StringComparison.Ordinal)))
            {
                var unresolved = caller + "::reflection-target:" + call.SpanStart;
                inventory.Nodes.Add(new GraphNode(unresolved, "unresolved", "Runtime reflection target"));
                inventory.Edges.Add(new GraphEdge(caller, unresolved, "call", "unresolved",
                    "Reflection target depends on runtime data."));
            }
        }

        var operatorScope = scope.Where(child => !IsCallable(child)).ToArray();
        foreach (var site in OperatorCallSites.Enumerate(node, operatorScope, model, cancellationToken))
        {
            if (site.Symbol is { } symbol)
            {
                AddResolvedCall(caller, symbol, localIds, assemblyOwners, inventory);
            }
            else
            {
                var position = site.Site.GetLocation().GetLineSpan().StartLinePosition;
                var id = caller + "::operator-unresolved:" + position.Line + ":" + position.Character;
                inventory.Nodes.Add(new GraphNode(id, "unresolved", site.Site.ToString()));
                inventory.Edges.Add(new GraphEdge(caller, id, "call", "unresolved", site.Limitation));
            }
        }
    }

    /// <summary>Uses the same exact source/external identity and runtime-dispatch policy for every resolved method.</summary>
    /// <param name="caller">The existing authored owner, including anonymous-function work.</param>
    /// <param name="symbol">The exact method supplied by the current semantic model.</param>
    /// <param name="localIds">Authored method identities for this source project/framework.</param>
    /// <param name="assemblyOwners">Current source assembly ownership as seen by this compilation.</param>
    /// <param name="inventory">Receives the declared target without guessing runtime implementations.</param>
    private static void AddResolvedCall(string caller, IMethodSymbol symbol, Dictionary<ISymbol, string> localIds,
        Dictionary<IAssemblySymbol, string> assemblyOwners, SourceInventory inventory)
    {
        var definition = (symbol.ReducedFrom ?? symbol).OriginalDefinition;
        var target = localIds.GetValueOrDefault(definition)
                     ?? AssemblyOwner(symbol.ContainingAssembly, assemblyOwners) + "::" +
                     SymbolIdentity(definition);
        inventory.Nodes.Add(new GraphNode(target, "method", symbol.ToDisplayString()));
        var dispatch = "resolved";
        if (symbol.MethodKind == MethodKind.DelegateInvoke)
        {
            dispatch = "delegate-runtime-dispatch";
        }
        else if (symbol.IsVirtual || symbol.IsAbstract || symbol.ContainingType.TypeKind == TypeKind.Interface)
        {
            dispatch = "declared-target-runtime-dispatch";
        }

        inventory.Edges.Add(new GraphEdge(caller, target, "call", dispatch));
    }

    /// <summary>Records direct project and declared package dependencies from the evaluated MSBuild items.</summary>
    private static void AddProjectDependencies(string root, EvaluatedProject project, string projectId,
        SourceInventory inventory)
    {
        foreach (var reference in project.ProjectReferences)
        {
            var label = Relative(root, reference.Path);
            var id = "project-file:" + label;
            inventory.Nodes.Add(new GraphNode(id, "project", label));
            inventory.Edges.Add(new GraphEdge(projectId, id, "project-reference", "declared"));
        }

        foreach (var package in project.Packages)
        {
            var id = "package-declaration:" + package.Name + "/" + package.Version;
            inventory.Nodes.Add(new GraphNode(id, "package", package.Name + " " + package.Version));
            inventory.Edges.Add(new GraphEdge(projectId, id, "package-reference", "declared"));
        }
    }

    /// <summary>Loads runtime and restored package metadata while preserving missing-resolution limitations.</summary>
    private static List<MetadataReference> ReadMetadataReferences(EvaluatedProject project, string projectId,
        SourceInventory inventory)
    {
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var platformAssemblies = AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") as string ?? "";
        var runtimeDirectory = Path.GetDirectoryName(typeof(object).Assembly.Location);
        foreach (var path in platformAssemblies.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            if (string.Equals(Path.GetDirectoryName(path), runtimeDirectory,
                    OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
            {
                paths.Add(path);
            }
        }

        inventory.Diagnostics.Add(
            $"note: {projectId}: Framework metadata uses the executing .NET {Environment.Version.Major}.{Environment.Version.Minor} runtime; target-specific missing APIs remain unresolved. Application DLLs from the tool's runtime closure are excluded.");

        var assetsPath = project.AssetsFile;
        if (File.Exists(assetsPath))
        {
            using var assets = JsonDocument.Parse(File.ReadAllText(assetsPath));
            var document = assets.RootElement;
            var packageFolders = document.GetProperty("packageFolders").EnumerateObject().Select(item => item.Name)
                .ToArray();
            var targets = document.GetProperty("targets").EnumerateObject()
                .Where(item => item.Name == project.Framework
                               || item.Name.StartsWith(project.Framework + "/", StringComparison.Ordinal)).ToArray();
            if (targets.Length > 0)
            {
                var target = targets[0];
                foreach (var library in target.Value.EnumerateObject())
                {
                    var nodeId = "package:" + library.Name;
                    var packageType = library.Value.TryGetProperty("type", out var type) &&
                                      type.GetString() == "package";
                    if (packageType)
                    {
                        inventory.Nodes.Add(new GraphNode(nodeId, "package", library.Name));
                        inventory.Edges.Add(
                            new GraphEdge(projectId, nodeId, "resolved-package", "resolved-from-assets"));
                    }

                    if (packageType && library.Value.TryGetProperty("dependencies", out var dependencies))
                    {
                        foreach (var dependency in dependencies.EnumerateObject())
                        {
                            var resolved = target.Value.EnumerateObject().Select(item => item.Name)
                                .FirstOrDefault(name =>
                                    name.StartsWith(dependency.Name + "/", StringComparison.OrdinalIgnoreCase));
                            var dependencyId = "package:" + (resolved ?? dependency.Name + "/unresolved");
                            inventory.Nodes.Add(new GraphNode(dependencyId, "package", resolved ?? dependency.Name));
                            inventory.Edges.Add(new GraphEdge(nodeId, dependencyId, "package-dependency",
                                resolved is null ? "unresolved" : "resolved-from-assets"));
                        }
                    }

                    if (!packageType || !library.Value.TryGetProperty("compile", out var compile))
                    {
                        continue;
                    }

                    var libraryPath = document.GetProperty("libraries").GetProperty(library.Name).GetProperty("path")
                        .GetString()!;
                    foreach (var assembly in compile.EnumerateObject().Where(item =>
                                 item.Name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)))
                    {
                        var path = packageFolders.Select(folder => Path.Combine(folder, libraryPath, assembly.Name))
                            .FirstOrDefault(File.Exists);
                        if (path is not null)
                        {
                            paths.Add(path);
                        }
                    }
                }
            }
            else
            {
                inventory.Diagnostics.Add($"note: Restored assets have no target {project.Framework}: {project.Path}");
            }
        }
        else
        {
            inventory.Diagnostics.Add(
                $"note: No restored assets for {project.Path}; package graph contains declarations only.");
        }

        var result = new List<MetadataReference>();
        foreach (var path in paths.Order(StringComparer.Ordinal))
        {
            try
            {
                result.Add(MetadataReference.CreateFromFile(path));
            }
            catch (BadImageFormatException)
            {
                inventory.Diagnostics.Add($"note: Non-managed metadata excluded: {path}");
            }
        }

        return result;
    }

    /// <summary>
    ///     Enumerates only one authored callable's work, excluding separate local functions and type bodies from
    ///     top-level code.
    /// </summary>
    /// <param name="node">One callable declaration or a compilation unit representing top-level statements.</param>
    /// <returns>Descendant syntax attributed to this callable under the existing anonymous-function policy.</returns>
    private static IEnumerable<SyntaxNode> ScopeDescendants(SyntaxNode node)
    {
        if (node is CompilationUnitSyntax unit)
        {
            return unit.Members.OfType<GlobalStatementSyntax>().SelectMany(global =>
                global.DescendantNodes(child => !IsCallable(child)));
        }

        return node.DescendantNodes(child => child == node || !IsCallable(child));
    }

    /// <summary>Maps retargeted source assembly symbols to their exact project/framework owner.</summary>
    /// <param name="assembly">A resolved containing assembly or null for an error symbol.</param>
    /// <param name="owners">Assembly symbols as seen by this caller's semantic compilation.</param>
    /// <returns>A source project identity, external assembly identity, or explicit unknown assembly identity.</returns>
    private static string AssemblyOwner(IAssemblySymbol? assembly, Dictionary<IAssemblySymbol, string> owners)
    {
        return assembly is not null && owners.TryGetValue(assembly, out var owner)
            ? owner
            : "assembly:" + (assembly?.Name ?? "unresolved");
    }

    /// <summary>Recognizes generated-source conventions without confusing ordinary partial types with generated code.</summary>
    private static bool IsGenerated(string relative, string text)
    {
        return relative.Split('/').Any(part => part is "obj" or "bin")
               || relative.EndsWith(".g.cs", StringComparison.OrdinalIgnoreCase)
               || relative.EndsWith(".g.i.cs", StringComparison.OrdinalIgnoreCase)
               || text.AsSpan(0, Math.Min(text.Length, 1024))
                   .Contains("<auto-generated", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Recognizes imported or native path boundaries even for explicitly linked Compile items.</summary>
    private static bool HasExcludedSegment(string relative)
    {
        return relative.Split('/').Any(part =>
            part.Equals("vendor", StringComparison.OrdinalIgnoreCase) || part.Equals("third_party",
                                                                          StringComparison.OrdinalIgnoreCase)
                                                                      || part.Equals("third-party",
                                                                          StringComparison.OrdinalIgnoreCase) ||
                                                                      part.Equals("native",
                                                                          StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Formats repository-relative report locations.</summary>
    private static string Relative(string root, string path)
    {
        return SourceDiscovery.Normalize(Path.GetRelativePath(root, path));
    }
}
