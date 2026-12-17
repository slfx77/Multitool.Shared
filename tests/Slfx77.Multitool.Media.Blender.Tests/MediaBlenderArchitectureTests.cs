using System.Globalization;
using System.Text;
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

    private static readonly Regex PythonTargetAssignment = new(
        @"^(?<alias>[A-Za-z_]\w*)\s*=\s*(?<owner>[A-Za-z_]\w*)\.get\(\s*[""']target[""']\s*\)(?:\s+or\s+\{\s*\})?$",
        RegexOptions.CultureInvariant);

    private static readonly Regex PythonAliasKindComparison = new(
        @"(?<![\w.])(?<alias>[A-Za-z_]\w*)\.get\(\s*[""']kind[""']\s*\)\s*(?:==|!=)\s*[""'](?<domain>[A-Za-z]+)[""']",
        RegexOptions.CultureInvariant);

    private static readonly Regex PythonReadMember = new(
        @"(?<![\w.])(?<name>[A-Za-z_]\w*)(?:\.get\(\s*[""'](?<member>[A-Za-z_]\w*)[""']\s*\)|\[\s*[""'](?<member>[A-Za-z_]\w*)[""']\s*\])",
        RegexOptions.CultureInvariant);

    private static readonly Regex[] PythonKindComparisons =
    [
        new(@"\[\s*[""']kind[""']\s*\]\s*(==|!=|\sin\s)\s*[""'(\[]", RegexOptions.CultureInvariant),
        new(@"[""'][^""'\n]*[""']\s*(==|!=)\s*[^\n]*\[\s*[""']kind[""']\s*\]", RegexOptions.CultureInvariant),
        new(@"\.get\(\s*[""']kind[""']\s*\)\s*(==|!=|(?:not\s+)?in\s)", RegexOptions.CultureInvariant),
        new(@"[""'][^""'\n]*[""']\s*(==|!=)\s*[^\n]*\.get\(\s*[""']kind[""']\s*\)", RegexOptions.CultureInvariant)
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
            {
                if (binary.IsKind(SyntaxKind.EqualsExpression) || binary.IsKind(SyntaxKind.NotEqualsExpression))
                {
                    foreach (var side in new[] { binary.Left, binary.Right })
                    {
                        if (IsKindLiteral(side))
                        {
                            violations.Add(Location(binary) + ": compares a namespaced kind literal");
                        }
                    }
                }
            }

            foreach (var pattern in root.DescendantNodes().OfType<ConstantPatternSyntax>())
            {
                if (IsKindLiteral(pattern.Expression))
                {
                    violations.Add(Location(pattern) + ": matches a namespaced kind literal");
                }
            }

            foreach (var label in root.DescendantNodes().OfType<CaseSwitchLabelSyntax>())
            {
                if (IsKindLiteral(label.Value))
                {
                    violations.Add(Location(label) + ": switches on a namespaced kind literal");
                }
            }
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
            if (access.Name.Identifier.ValueText != "Kind")
            {
                continue;
            }

            if (model.GetTypeInfo(access.Expression).Type?.Name != nameof(SceneNativeState))
            {
                continue;
            }

            SyntaxNode node = access;
            while (node.Parent is ParenthesizedExpressionSyntax or PostfixUnaryExpressionSyntax)
            {
                node = node.Parent;
            }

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
            if (compares)
            {
                yield return Location(access) + ": compares SceneNativeState.Kind";
            }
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
        var scripts = BlendTestPaths.ImporterSources();
        Assert.SkipWhen(scripts.Count == 0,
            "import_model.py is neither in the build output nor in the sources.");
        var texts = scripts.Select(File.ReadAllText).ToList();
        Assert.All(texts, source =>
        {
            Assert.StartsWith("# SPDX-License-Identifier: 0BSD", source, StringComparison.Ordinal);
            Assert.False(ContainsPythonNativeKindDispatch(source),
                "An importer module compares an opaque native kind.");
            Assert.DoesNotContain("assert ", source, StringComparison.Ordinal);
            Assert.DoesNotContain("hasattr(", source, StringComparison.Ordinal);
        });
        var text = string.Join(Environment.NewLine, texts);
        Assert.Contains("(5, 0, 0)", text, StringComparison.Ordinal);
        Assert.Contains("packageVersion", text, StringComparison.Ordinal);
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

    /// <summary>Direct getter aliases require preceding local provenance, defined domains and no mutation or escape.</summary>
    /// <param name="snippet">A focused Python source fragment with significant statement order and indentation.</param>
    /// <param name="forbidden">Whether a native/unproved kind comparison must remain visible to the detector.</param>
    [Theory]
    [InlineData("target = row.get('target') or {}\nif target.get('kind') == 'Node':\n    pass", false)]
    [InlineData("element = row.get('target')\nindex = element.get('index')\nreturn element.get('kind') != 'Skin'",
        false)]
    [InlineData(
        "target = row.get('target') or {}\nif not isinstance(target, dict):\n    raise ValueError()\nif target.get('kind') == 'Document':\n    pass",
        false)]
    [InlineData("def check(row):\n    target = row.get('target') or {}\n    return target.get('kind') == 'Animation'",
        false)]
    [InlineData("if flag:\n    target = row.get('target')\n    if target.get('kind') == 'Primitive':\n        pass",
        false)]
    [InlineData(
        "target = row.get('target')\nif (target.get('kind') == 'Node'\n        or target.get('kind') == 'Skin'):\n    pass",
        false)]
    [InlineData("target = row.get('target')\ntarget = other.get('target')\nif target.get('kind') == 'Node':\n    pass",
        false)]
    [InlineData("target = row.get('target')\nlabel = row['description']\nreturn target.get('kind') == 'Node'", false)]
    [InlineData("if target.get('kind') == 'Node':\n    pass", true)]
    [InlineData("target = row.get('native')\nif target.get('kind') == 'Node':\n    pass", true)]
    [InlineData("if target.get('kind') == 'Node':\n    pass\ntarget = row.get('target')", true)]
    [InlineData("target = row.get('target')\ntarget = native\nif target.get('kind') == 'Node':\n    pass", true)]
    [InlineData("target = row.get('target')\ntarget, other = pair\nif target.get('kind') == 'Node':\n    pass", true)]
    [InlineData("target = row.get('target')\nrow = other\nif target.get('kind') == 'Node':\n    pass", true)]
    [InlineData("if flag:\n    target = row.get('target')\nif target.get('kind') == 'Node':\n    pass", true)]
    [InlineData("target = row.get('target')\nif flag:\n    target = native\nif target.get('kind') == 'Node':\n    pass",
        true)]
    [InlineData("if flag:\n    target = row.get('target')\nelse:\n    if target.get('kind') == 'Node':\n        pass",
        true)]
    [InlineData("target = row.get('target')\ndef nested(target):\n    return target.get('kind') == 'Node'", true)]
    [InlineData("target = row.get('target')\ndef nested():\n    return target.get('kind') == 'Node'", true)]
    [InlineData(
        "def first(row):\n    target = row.get('target')\ndef second(target):\n    return target.get('kind') == 'Node'",
        true)]
    [InlineData("target = row.get('target')\ntarget['kind'] = 'bmt.native'\nif target.get('kind') == 'Node':\n    pass",
        true)]
    [InlineData("target = row.get('target')\ntarget.update(native)\nif target.get('kind') == 'Node':\n    pass", true)]
    [InlineData("target = row.get('target')\ndel target['kind']\nif target.get('kind') == 'Node':\n    pass", true)]
    [InlineData(
        "target = row.get('target')\nother = target\nother['kind'] = 'bmt.native'\nif target.get('kind') == 'Node':\n    pass",
        true)]
    [InlineData("target = row.get('target')\nmutate(target)\nif target.get('kind') == 'Node':\n    pass", true)]
    [InlineData("target = row.get('target')\nmutate(row)\nif target.get('kind') == 'Node':\n    pass", true)]
    [InlineData(
        "target = row.get('target')\nrow['target']['kind'] = 'bmt.native'\nif target.get('kind') == 'Node':\n    pass",
        true)]
    [InlineData(
        "target = row.get('target')\nother = row.get('target')\nother.clear()\nif target.get('kind') == 'Node':\n    pass",
        true)]
    [InlineData("target = row.get('target')\nif target.get('kind') == 'bmt.native':\n    pass", true)]
    [InlineData("target = row.get('target')\nif target.get('kind') == 'NotAnElement':\n    pass", true)]
    [InlineData(
        "target = row.get('target')\nif target.get('kind') == 'Node' and row.get('kind') == 'bmt.native':\n    pass",
        true)]
    [InlineData("target = row.get('target')\nif target.get('kind') == 'Node' and target.update(native):\n    pass",
        true)]
    [InlineData("target = row.get('target')\nif self.target.get('kind') == 'Node':\n    pass", true)]
    [InlineData("target = row.get('target')\nvalues = [target.get('kind') == 'Node' for target in native]", true)]
    [InlineData("target = row.get('target')\ncheck = lambda target: target.get('kind') == 'Node'", true)]
    [InlineData("for row in rows:\n    target = row.get('target')\nif target.get('kind') == 'Node':\n    pass", true)]
    [InlineData("# target = row.get('target')\nif target.get('kind') == 'Node':\n    pass", true)]
    [InlineData("note = \"target = row.get('target')\"\nif target.get('kind') == 'Node':\n    pass", true)]
    [InlineData("target = row.get('target'); native = target\nif target.get('kind') == 'Node':\n    pass", true)]
    [InlineData("target = row.get('target')\nif target.get('kind') in ('Node', 'Skin'):\n    pass", true)]
    [InlineData("target = row.get('target')\nif 'bmt.native' == target.get('kind'):\n    pass", true)]
    [InlineData("target = row.get('target')\nif target.get('kind') in\t('Node', 'Skin'):\n    pass", true)]
    [InlineData("value = f\"{native.get('kind') == 'bmt.native'}\"", true)]
    [InlineData("value = Fr'''{native.get('kind') != 'bmt.native'}'''", true)]
    [InlineData("value = rf\"\"\"prefix\n{native.get('kind') == 'bmt.native'}\n\"\"\"", true)]
    [InlineData("value = F\"{native.get(\"kind\") == \"bmt.native\"}\"", true)]
    [InlineData("target = row.get('target')\nvalue = f\"{target.get('kind') == 'Node'}\"", true)]
    [InlineData("note = \"\"\"native.get('kind') == 'bmt.native'\"\"\"", false)]
    [InlineData("# native.get('kind') == 'bmt.native'", false)]
    [InlineData("note = \"f\\\"{native.get('kind') == 'bmt.native'}\\\"\"", false)]
    public void PythonKindDetectorRequiresLocalUnescapedTargetProvenance(string snippet, bool forbidden)
    {
        Assert.Equal(forbidden, ContainsPythonNativeKindDispatch(snippet));
    }

    /// <summary>Exempts explicit or locally proved target-domain comparisons without interpreting arbitrary Python.</summary>
    /// <param name="text">The importer source or a focused regression snippet.</param>
    /// <returns>Whether a remaining comparison dispatches on an unqualified or opaque native kind.</returns>
    private static bool ContainsPythonNativeKindDispatch(string text)
    {
        var aliases = new Dictionary<string, (string Owner, int Indent)>(StringComparer.Ordinal);
        foreach (var statement in PythonStatements(text))
        {
            // F-string interpolation is executable. Its full grammar is deliberately unsupported: never mask a
            // kind comparison merely because it occurs in a formatted string, including a multiline/raw variant.
            if (statement.Formatted && PythonKindComparisons.Any(pattern => pattern.IsMatch(statement.Text)))
            {
                return true;
            }

            foreach (var alias in aliases.Where(pair => pair.Value.Indent > statement.Indent).Select(pair => pair.Key)
                         .ToArray())
            {
                aliases.Remove(alias);
            }

            // No closure, function-parameter, class, lambda or one-line-suite inference is attempted.
            if (Regex.IsMatch(statement.Code, @"^\s*(?:async\s+def|def|class)\b|\blambda\b|;",
                    RegexOptions.CultureInvariant))
            {
                aliases.Clear();
            }

            foreach (var alias in aliases.ToArray())
            {
                if (!PythonNameIsOnlyRead(statement.Text, statement.Code, alias.Key, false) ||
                    !PythonNameIsOnlyRead(statement.Text, statement.Code, alias.Value.Owner, true))
                {
                    // A dict passed elsewhere, mutated or rebound can invalidate every alias of that source owner.
                    foreach (var related in aliases.Where(pair => pair.Value.Owner == alias.Value.Owner)
                                 .Select(pair => pair.Key).ToArray())
                    {
                        aliases.Remove(related);
                    }
                }
            }

            var nativeText = ElementTargetKindComparison.Replace(statement.Text, match =>
                PythonComparisonHasCode(statement.Code, match) && IsElementDomain(match.Groups["domain"].Value)
                    ? new string(' ', match.Length)
                    : match.Value);
            nativeText = PythonAliasKindComparison.Replace(nativeText, match =>
                aliases.ContainsKey(match.Groups["alias"].Value) && PythonComparisonHasCode(statement.Code, match) &&
                IsElementDomain(match.Groups["domain"].Value)
                    ? new string(' ', match.Length)
                    : match.Value);
            if (PythonKindComparisons.Any(pattern =>
                    pattern.Matches(nativeText).Any(match => PythonComparisonHasCode(statement.Code, match))))
            {
                return true;
            }

            // Only this whole-statement direct getter form establishes provenance, and only for later statements.
            var assignment = PythonTargetAssignment.Match(statement.Text.Trim());
            if (assignment.Success && statement.Code.TrimStart()
                    .StartsWith(assignment.Groups["alias"].Value, StringComparison.Ordinal))
            {
                aliases[assignment.Groups["alias"].Value] = (assignment.Groups["owner"].Value, statement.Indent);
            }
        }

        return false;
    }

    /// <summary>Retains the actual finite element-reference domain, never native kind strings or enum-like inventions.</summary>
    private static bool IsElementDomain(string value)
    {
        return Enum.TryParse<SceneElementKind>(value, out var kind) && Enum.IsDefined(kind);
    }

    /// <summary>Rejects matches inside strings/comments while preserving original offsets for literal-domain matching.</summary>
    private static bool PythonComparisonHasCode(string code, Match match)
    {
        var span = code.AsSpan(match.Index, match.Length);
        return span.Contains("==", StringComparison.Ordinal) || span.Contains("!=", StringComparison.Ordinal) ||
               Regex.IsMatch(span.ToString(), @"\bin\b", RegexOptions.CultureInvariant);
    }

    /// <summary>Proves only scalar metadata reads and the importer's explicit dict type check; every other use revokes.</summary>
    private static bool PythonNameIsOnlyRead(string text, string code, string name, bool owner)
    {
        var references = Regex.Matches(code, @"(?<![\w.])" + Regex.Escape(name) + @"\b", RegexOptions.CultureInvariant);
        if (references.Count != 0 && Regex.IsMatch(code, @"\bdel\s", RegexOptions.CultureInvariant))
        {
            return false;
        }

        var members = PythonReadMember.Matches(text).Where(match => match.Groups["name"].Value == name &&
                                                                    (owner
                                                                        ? match.Groups["member"].Value != "target"
                                                                        : match.Groups["member"].Value is "kind"
                                                                            or "index" or "primitiveIndex"
                                                                            or "morphTargetIndex"))
            .Where(match => !Regex.IsMatch(code[(match.Index + match.Length)..], @"^\s*(?:=(?!=)|:=|[+*/%&|^-]=|[.\[])",
                RegexOptions.CultureInvariant))
            .ToArray();
        var typeChecks = Regex.Matches(text, @"(?<![\w.])isinstance\(\s*" + Regex.Escape(name) + @"\s*,\s*dict\s*\)",
            RegexOptions.CultureInvariant);
        foreach (Match reference in references)
        {
            if (!members.Any(match => reference.Index == match.Index) &&
                !typeChecks.Any(match =>
                    reference.Index >= match.Index && reference.Index < match.Index + match.Length))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Groups physical lines by Python delimiters/quoted text; block indentation only narrows alias lifetime.</summary>
    private static IEnumerable<(int Indent, string Text, string Code, bool Formatted)> PythonStatements(string text)
    {
        var source = new StringBuilder();
        var code = new StringBuilder();
        var depth = 0;
        var indent = 0;
        var quote = '\0';
        var triple = false;
        var formatted = false;
        foreach (var line in text.Replace("\r", "", StringComparison.Ordinal).Split('\n'))
        {
            var masked = PythonLineCode(line, ref quote, ref triple, out var visible, out var formattedLine);
            formatted |= formattedLine;
            if (source.Length == 0)
            {
                if (string.IsNullOrWhiteSpace(masked) && quote == '\0')
                {
                    continue;
                }

                indent = 0;
                foreach (var character in line.TakeWhile(character => character is ' ' or '\t'))
                {
                    indent += character == '\t' ? 8 - indent % 8 : 1;
                }
            }

            source.Append(visible).Append('\n');
            code.Append(masked).Append('\n');
            foreach (var character in masked)
            {
                if (character is '(' or '[' or '{')
                {
                    depth++;
                }
                else if (character is ')' or ']' or '}')
                {
                    depth--;
                }
            }

            if (depth != 0 || quote != '\0' || masked.TrimEnd().EndsWith('\\'))
            {
                continue;
            }

            yield return (indent, source.ToString(), code.ToString(), formatted);
            source.Clear();
            code.Clear();
            formatted = false;
        }

        if (source.Length != 0)
        {
            yield return (indent, source.ToString(), code.ToString(), formatted);
        }
    }

    /// <summary>Masks quotes and comments without executing/importing Python or treating text as an alias declaration.</summary>
    private static string PythonLineCode(string line, ref char quote, ref bool triple, out string visible,
        out bool formatted)
    {
        var original = line.ToCharArray();
        var code = line.ToCharArray();
        formatted = false;
        var index = 0;
        while (index < line.Length)
        {
            var character = line[index];
            if (quote != '\0')
            {
                code[index] = ' ';
                if (character == '\\' && index + 1 < line.Length)
                {
                    code[++index] = ' ';
                }
                else if (character == quote && (!triple ||
                                                (index + 2 < line.Length && line[index + 1] == quote &&
                                                 line[index + 2] == quote)))
                {
                    if (triple)
                    {
                        code[++index] = ' ';
                        code[++index] = ' ';
                    }

                    quote = '\0';
                    triple = false;
                }
            }
            else if (character == '#')
            {
                Array.Fill(original, ' ', index, original.Length - index);
                Array.Fill(code, ' ', index, code.Length - index);
                break;
            }
            else if (character is '\'' or '"')
            {
                formatted |= Regex.IsMatch(line[..index], @"(?<![\w.])(?:[rR]?[fF]|[fF][rR])$",
                    RegexOptions.CultureInvariant);
                quote = character;
                triple = index + 2 < line.Length && line[index + 1] == quote && line[index + 2] == quote;
                code[index] = ' ';
                if (triple)
                {
                    code[++index] = ' ';
                    code[++index] = ' ';
                }
            }

            index++;
        }

        visible = new string(original);
        return new string(code);
    }

    /// <summary>
    ///     Recognizes dotted string literals with more than two segments or a known application prefix as possible kind
    ///     identifiers.
    /// </summary>
    /// <param name="expression">Syntax expression inspected without semantic evaluation.</param>
    private static bool IsKindLiteral(ExpressionSyntax expression)
    {
        if (expression is not LiteralExpressionSyntax { Token.Value: string value })
        {
            return false;
        }

        if (!KindLiteral.IsMatch(value))
        {
            return false;
        }

        var segments = value.Split('.');
        return segments.Length > 2 || ApplicationPrefixes.Contains(segments[0], StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Formats a syntax location as its file name and one-based line number using invariant digits.</summary>
    /// <param name="node">Syntax node whose source span identifies the diagnostic location.</param>
    private static string Location(SyntaxNode node)
    {
        var span = node.GetLocation().GetLineSpan();
        return Path.GetFileName(span.Path) + ":" +
               (span.StartLinePosition.Line + 1).ToString(CultureInfo.InvariantCulture);
    }
}
