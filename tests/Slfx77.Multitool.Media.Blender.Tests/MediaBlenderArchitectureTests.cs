using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Processes;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Architecture gates for Media.Blender (D:216, plan §4): assembly closure, no kind dispatch in C# or Python.</summary>
public sealed class MediaBlenderArchitectureTests
{
    private static readonly Regex KindLiteral =
        new(@"^[A-Za-z0-9_-]+(\.[A-Za-z0-9_-]+)+$", RegexOptions.CultureInvariant);

    private static readonly string[] ApplicationPrefixes = ["bmt", "nmt", "awe", "mt", "shared"];

    private static readonly Regex ElementTargetKindComparison = new(
        @"(?:\(\s*[A-Za-z_]\w*\.get\(\s*[""']target[""']\s*\)\s+or\s+\{\s*\}\s*\)|[A-Za-z_]\w*\.get\(\s*[""']target[""']\s*\))\.get\(\s*[""']kind[""']\s*\)\s*(?:==|!=)\s*[""'](?<domain>[A-Za-z]+)[""']",
        RegexOptions.CultureInvariant);

    private static readonly Regex[] PythonKindComparisons =
    [
        new(@"\[\s*[""']kind[""']\s*\]\s*(==|!=|\sin\s)\s*[""'(\[]", RegexOptions.CultureInvariant),
        new(@"[""'][^""'\n]*[""']\s*(==|!=)\s*[^\n]*\[\s*[""']kind[""']\s*\]", RegexOptions.CultureInvariant),
        new(@"\.get\(\s*[""']kind[""']\s*\)\s*(==|!=)", RegexOptions.CultureInvariant)
    ];

    /// <summary>
    ///     The compiled assembly references only Core, Processing and the framework: no Media, SharpGLTF, ImageSharp or
    ///     System.Drawing.
    /// </summary>
    [Fact]
    public void AssemblyReferencesOnlyCoreProcessingAndTheFramework()
    {
        var assembly = typeof(ModelBlendWriter).Assembly;
        Assert.Equal("Slfx77.Multitool.Media.Blender", assembly.GetName().Name);
        var references = assembly.GetReferencedAssemblies().Select(reference => reference.Name!).ToList();
        Assert.DoesNotContain(references, name => name is "Slfx77.Multitool.Media" or "SharpGLTF.Core"
            or "SharpGLTF.Toolkit"
            or "SixLabors.ImageSharp" or "System.Drawing.Common" or "System.CommandLine");
        var own = references.Where(name => name.StartsWith("Slfx77.", StringComparison.Ordinal))
            .OrderBy(name => name, StringComparer.Ordinal).ToList();
        Assert.Equal(["Slfx77.Multitool.Core", "Slfx77.Multitool.Media.Processing"], own);
        Assert.All(references.Except(own), name => Assert.True(
            name.StartsWith("System", StringComparison.Ordinal) ||
            name.StartsWith("Microsoft", StringComparison.Ordinal) || name == "netstandard", name));
        Assert.Same(typeof(MediaProcessRunner).Assembly, typeof(MediaProcessOptions).Assembly);
    }

    /// <summary>
    ///     No source compares SceneNativeState.Kind (copying it is allowed), and no equality tests a namespaced kind
    ///     literal (D:109).
    /// </summary>
    [Fact]
    public void NoSourceDispatchesOnNativeKind()
    {
        var directory = BlendTestPaths.BlenderSourceDirectory();
        Assert.SkipWhen(directory is null || !Directory.Exists(directory),
            "The Media.Blender sources are not reachable from this test host.");
        var files = Directory.EnumerateFiles(directory!, "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar,
                               StringComparison.Ordinal)
                           && !file.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar,
                               StringComparison.Ordinal))
            .OrderBy(file => file, StringComparer.Ordinal).ToList();
        Assert.NotEmpty(files);
        var trees = files.Select(file => CSharpSyntaxTree.ParseText(File.ReadAllText(file), path: file)).ToList();
        var compilation = CSharpCompilation.Create("blender-architecture-walk", trees, PlatformReferences(),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: NullableContextOptions.Enable));

        var violations = new List<string>();
        foreach (var tree in trees)
        {
            var model = compilation.GetSemanticModel(tree);
            var root = tree.GetRoot(TestContext.Current.CancellationToken);
            violations.AddRange(NativeKindComparisons(root, model));
            foreach (var binary in root.DescendantNodes().OfType<BinaryExpressionSyntax>())
                if (binary.IsKind(SyntaxKind.EqualsExpression) || binary.IsKind(SyntaxKind.NotEqualsExpression))
                    foreach (var side in new[] { binary.Left, binary.Right })
                        if (IsKindLiteral(side))
                            violations.Add(Location(binary) + ": compares a namespaced kind literal");
            foreach (var pattern in root.DescendantNodes().OfType<ConstantPatternSyntax>())
                if (IsKindLiteral(pattern.Expression))
                    violations.Add(Location(pattern) + ": matches a namespaced kind literal");
            foreach (var label in root.DescendantNodes().OfType<CaseSwitchLabelSyntax>())
                if (IsKindLiteral(label.Value))
                    violations.Add(Location(label) + ": switches on a namespaced kind literal");
        }

        Assert.True(violations.Count == 0, string.Join(Environment.NewLine, violations));
    }

    /// <summary>
    ///     The comparison detector can fail: a synthetic source that compares, switches on and calls Equals on
    ///     SceneNativeState.Kind is flagged three times, while a pass-through copy of the kind is not.
    /// </summary>
    [Fact]
    public void NativeKindDetectorFlagsComparisonsButNotCopies()
    {
        const string source = """
                              using Slfx77.Multitool.Core.Models;
                              internal static class Probe
                              {
                                  internal static bool A(SceneNativeState s) => s.Kind == "bmt.nif.block";
                                  internal static int B(SceneNativeState s) => s.Kind switch { "x" => 1, _ => 0 };
                                  internal static bool C(SceneNativeState s) => s.Kind.Equals("y", System.StringComparison.Ordinal);
                                  internal static string D(SceneNativeState s) => s.Kind;
                              }
                              """;
        var tree = CSharpSyntaxTree.ParseText(source, path: "Probe.cs",
            cancellationToken: TestContext.Current.CancellationToken);
        var compilation = CSharpCompilation.Create("native-kind-control", [tree], PlatformReferences(),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var found = NativeKindComparisons(tree.GetRoot(TestContext.Current.CancellationToken),
            compilation.GetSemanticModel(tree)).ToList();
        Assert.Equal([
            "Probe.cs:4: compares SceneNativeState.Kind", "Probe.cs:5: compares SceneNativeState.Kind",
            "Probe.cs:6: compares SceneNativeState.Kind"
        ], found);
    }

    /// <summary>
    ///     Finds every place that compares SceneNativeState.Kind (D:212 item 3): an operand of == or !=, an is
    ///     pattern, a switch statement or expression, or an Equals/StartsWith/EndsWith/Contains/Compare call. Reading
    ///     the kind to copy it into the package is a pass-through, not dispatch, and is allowed.
    /// </summary>
    private static IEnumerable<string> NativeKindComparisons(SyntaxNode root, SemanticModel model)
    {
        foreach (var access in root.DescendantNodes().OfType<MemberAccessExpressionSyntax>())
        {
            if (access.Name.Identifier.ValueText != "Kind") continue;
            if (model.GetTypeInfo(access.Expression).Type?.Name != nameof(SceneNativeState)) continue;
            SyntaxNode node = access;
            while (node.Parent is ParenthesizedExpressionSyntax or PostfixUnaryExpressionSyntax) node = node.Parent;
            var compares = node.Parent switch
            {
                BinaryExpressionSyntax binary => binary.IsKind(SyntaxKind.EqualsExpression) ||
                                                 binary.IsKind(SyntaxKind.NotEqualsExpression),
                IsPatternExpressionSyntax => true,
                SwitchStatementSyntax => true,
                SwitchExpressionSyntax => true,
                MemberAccessExpressionSyntax receiver when receiver.Expression == node =>
                    receiver.Name.Identifier.ValueText is "Equals" or "StartsWith" or "EndsWith" or "Contains"
                        or "CompareTo",
                ArgumentSyntax { Parent.Parent: InvocationExpressionSyntax call } =>
                    call.Expression is MemberAccessExpressionSyntax
                    {
                        Name.Identifier.ValueText: "Equals" or "Compare" or "CompareOrdinal"
                    },
                _ => false
            };
            if (compares) yield return Location(access) + ": compares SceneNativeState.Kind";
        }
    }

    /// <summary>The trusted platform assemblies plus Core and Processing, for semantic models over Media.Blender source.</summary>
    private static List<MetadataReference> PlatformReferences()
    {
        return ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Where(path => path.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
            .Concat([typeof(ModelDocument).Assembly.Location, typeof(MediaProcessRunner).Assembly.Location])
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path)).ToList();
    }

    /// <summary>
    ///     The importer does not dispatch on opaque native kinds; explicit element-reference target domains are
    ///     permitted.
    /// </summary>
    [Fact]
    public void ImportScriptNeverDispatchesOnKind()
    {
        var script = File.Exists(BlendTestPaths.OutputImportScript)
            ? BlendTestPaths.OutputImportScript
            : BlendTestPaths.BlenderSourceDirectory() is { } directory
                ? Path.Combine(directory, "Python", "import_model.py")
                : null;
        Assert.SkipWhen(script is null || !File.Exists(script),
            "import_model.py is neither in the build output nor in the sources.");
        var text = File.ReadAllText(script!);
        Assert.StartsWith("# SPDX-License-Identifier: 0BSD", text, StringComparison.Ordinal);
        Assert.False(ContainsPythonNativeKindDispatch(text), "The importer compares an opaque native kind.");
        Assert.DoesNotContain("assert ", text, StringComparison.Ordinal);
        Assert.Contains("(5, 0, 0)", text, StringComparison.Ordinal);
        Assert.Contains("packageVersion", text, StringComparison.Ordinal);
        Assert.DoesNotContain("hasattr(", text, StringComparison.Ordinal);
    }

    /// <summary>Only an explicit target getter compared with a defined element domain is exempted from the native-kind gate.</summary>
    /// <param name="snippet">A focused importer expression.</param>
    /// <param name="forbidden">Whether the expression must be reported as opaque native dispatch.</param>
    [Theory]
    [InlineData("(row.get('target') or {}).get('kind') == 'Skin'", false)]
    [InlineData("row.get('target').get('kind') != 'Node'", false)]
    [InlineData("(row.get('target') or {}).get('kind') == 'bmt.nif.block'", true)]
    [InlineData("(row.get('target') or {}).get('kind') == 'NotAnElement'", true)]
    [InlineData("row.get('kind') == 'Skin'", true)]
    [InlineData("row['kind'] == 'bmt.nif.block'", true)]
    [InlineData("'bmt.nif.block' != row['kind']", true)]
    [InlineData("(row.get('target') or {}).get('kind') == 'Skin' and row.get('kind') == 'bmt.nif.block'", true)]
    public void PythonKindDetectorDistinguishesExplicitElementTargets(string snippet, bool forbidden)
    {
        Assert.Equal(forbidden, ContainsPythonNativeKindDispatch(snippet));
    }

    /// <summary>Exempts only explicit target-domain comparisons, preserving checks on all remaining native-kind accesses.</summary>
    /// <param name="text">The importer source or a focused regression snippet.</param>
    /// <returns>Whether a remaining comparison dispatches on an unqualified or opaque native kind.</returns>
    private static bool ContainsPythonNativeKindDispatch(string text)
    {
        var nativeText = ElementTargetKindComparison.Replace(text, match =>
            Enum.TryParse<SceneElementKind>(match.Groups["domain"].Value, out var kind) && Enum.IsDefined(kind)
                ? "element_reference_comparison"
                : match.Value);
        return PythonKindComparisons.Any(pattern => pattern.IsMatch(nativeText));
    }

    private static bool IsKindLiteral(ExpressionSyntax expression)
    {
        if (expression is not LiteralExpressionSyntax { Token.Value: string value }) return false;
        if (!KindLiteral.IsMatch(value)) return false;
        var segments = value.Split('.');
        return segments.Length > 2 || ApplicationPrefixes.Contains(segments[0], StringComparer.OrdinalIgnoreCase);
    }

    private static string Location(SyntaxNode node)
    {
        var span = node.GetLocation().GetLineSpan();
        return Path.GetFileName(span.Path) + ":" +
               (span.StartLinePosition.Line + 1).ToString(CultureInfo.InvariantCulture);
    }
}
