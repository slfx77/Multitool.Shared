// SPDX-License-Identifier: 0BSD

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace Slfx77.Multitool.DevTools.Tests;

/// <summary>Checks exact semantic operator edges without building fixtures or inferring runtime implementations.</summary>
public sealed class OperatorCallTests
{
    private const string NumberSource = """
                                        namespace Fixture;
                                        public struct Number
                                        {
                                            public static Number operator +(Number value) => value;
                                            public static Number operator -(Number value) => value;
                                            public static Number operator !(Number value) => value;
                                            public static Number operator ~(Number value) => value;
                                            public static Number operator +(Number left, Number right) => left;
                                            public static Number operator <<(Number left, int right) => left;
                                            public static Number operator ++(Number value) => value;
                                            public static Number operator --(Number value) => value;
                                            public static Number operator checked +(Number left, Number right) => left;
                                            public static Number operator checked ++(Number value) => value;
                                            public static implicit operator Number(int value) => default;
                                            public static explicit operator int(Number value) => 0;
                                            public static explicit operator checked int(Number value) => 0;
                                            public static bool operator true(Number value) => true;
                                            public static bool operator false(Number value) => false;
                                            public static Number operator &(Number left, Number right) => left;
                                            public static Number operator |(Number left, Number right) => left;
                                        }
                                        """;

    private static readonly string[] SameLineOperatorMetadataNames =
        ["op_UnaryPlus", "op_Addition", "op_Explicit"];

    /// <summary>Unary, binary, casts, compound assignment and checked/pre/post mutation bind to the actual operator.</summary>
    /// <param name="expression">The authored expression evaluated by Roslyn, never executed by the test.</param>
    /// <param name="metadataName">The exact selected operator method name.</param>
    /// <returns>Completion after one source-backed target and no invented unresolved target are verified.</returns>
    [Theory]
    [InlineData("+a", "op_UnaryPlus")]
    [InlineData("-a", "op_UnaryNegation")]
    [InlineData("!a", "op_LogicalNot")]
    [InlineData("~a", "op_OnesComplement")]
    [InlineData("a + b", "op_Addition")]
    [InlineData("a << 1", "op_LeftShift")]
    [InlineData("++a", "op_Increment")]
    [InlineData("a++", "op_Increment")]
    [InlineData("--a", "op_Decrement")]
    [InlineData("a--", "op_Decrement")]
    [InlineData("(int)a", "op_Explicit")]
    [InlineData("a += b", "op_Addition")]
    [InlineData("checked(a + b)", "op_CheckedAddition")]
    [InlineData("checked(++a)", "op_CheckedIncrement")]
    [InlineData("checked((int)a)", "op_CheckedExplicit")]
    [InlineData("checked(a += b)", "op_CheckedAddition")]
    public async Task ResolvedOperatorsUseTheirActualDeclaredTargets(string expression, string metadataName)
    {
        using var fixture = Fixture("namespace Fixture; public static class Consumer { " +
                                    "public static object Read(Number a, Number b) => " + expression + "; }");
        var inventory = await Analyze(fixture);
        var caller = Caller(inventory);
        var target = Target(inventory, metadataName);
        var edge = Assert.Single(inventory.Edges, edge => edge.From == caller.Id && edge.Kind == "call");
        Assert.Equal(target.Id, edge.To);
        Assert.Equal("resolved", edge.Resolution);
    }

    /// <summary>Nullable lifting retains the selected checked or unchecked underlying operator once.</summary>
    /// <param name="checkedContext">Whether the lifted expression selects the checked overload.</param>
    /// <returns>Completion after the underlying source target is verified without nullable runtime target invention.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LiftedOperatorsRetainTheirUnderlyingMethod(bool checkedContext)
    {
        var expression = checkedContext ? "checked(a + b)" : "a + b";
        using var fixture = Fixture("namespace Fixture; public static class Consumer { " +
                                    "public static Number? Read(Number? a, Number? b) => " + expression + "; }");
        var inventory = await Analyze(fixture);
        var target = Target(inventory, checkedContext ? "op_CheckedAddition" : "op_Addition");
        var edge = Assert.Single(inventory.Edges, edge => edge.From == Caller(inventory).Id && edge.Kind == "call");
        Assert.Equal(target.Id, edge.To);
        Assert.Equal("resolved", edge.Resolution);
    }

    /// <summary>Implicit assignment, argument and return conversions remain visible without duplicate graph edges.</summary>
    /// <returns>Completion after the actual conversion method and ordinary invocation are independently retained.</returns>
    [Fact]
    public async Task ImplicitConversionsInAssignmentsArgumentsAndReturnsAreRetained()
    {
        using var fixture = Fixture("""
                                    namespace Fixture;
                                    public static class Consumer
                                    {
                                        public static Number Read(int value)
                                        {
                                            Number assigned = value;
                                            _ = Accept(value);
                                            return value;
                                        }
                                        public static Number Accept(Number value) => value;
                                    }
                                    """);
        var inventory = await Analyze(fixture);
        var caller = Caller(inventory);
        var target = Target(inventory, "op_Implicit");
        Assert.Single(inventory.Edges, edge => edge.From == caller.Id && edge.To == target.Id && edge.Kind == "call");
        Assert.Contains(inventory.Edges, edge => edge.From == caller.Id && edge.Kind == "call"
                                                                        && edge.To.Contains("Consumer.Accept",
                                                                            StringComparison.Ordinal) &&
                                                                        edge.Resolution == "resolved");
        Assert.DoesNotContain(inventory.Edges, edge => edge.From == caller.Id && edge.Resolution == "unresolved");
    }

    /// <summary>Compound assignment includes both public-model user conversions and the intervening operator.</summary>
    /// <returns>Completion after all three exact source methods are present once.</returns>
    [Fact]
    public async Task CompoundAssignmentIncludesInputAndOutputConversions()
    {
        using var fixture = Fixture("""
                                    namespace Fixture;
                                    public struct Target
                                    {
                                        public static implicit operator Operand(Target value) => default;
                                        public static implicit operator Target(Result value) => default;
                                    }
                                    public struct Operand
                                    {
                                        public static Result operator +(Operand left, Operand right) => default;
                                    }
                                    public struct Result { }
                                    public static class Consumer
                                    {
                                        public static Target Read(Target left, Operand right) { left += right; return left; }
                                    }
                                    """, false);
        var inventory = await Analyze(fixture);
        var caller = Caller(inventory);
        var targets = inventory.Methods
            .Where(method => method.Kind is "OperatorDeclaration" or "ConversionOperatorDeclaration")
            .Select(method => method.Id).Order(StringComparer.Ordinal).ToArray();
        Assert.Equal(3, targets.Length);
        var edges = inventory.Edges.Where(edge => edge.From == caller.Id && edge.Kind == "call").ToArray();
        Assert.Equal(targets, edges.Select(edge => edge.To).Order(StringComparer.Ordinal));
        Assert.All(edges, edge => Assert.Equal("resolved", edge.Resolution));
    }

    /// <summary>Conditional binary operators retain the known target and explicitly disclose the unavailable truth target.</summary>
    /// <param name="operation">The authored conditional binary expression.</param>
    /// <param name="metadataName">Its exact known bitwise operator target.</param>
    /// <param name="truth">The implicit truth operation whose symbol is absent from the public binary model.</param>
    /// <returns>Completion after resolved and unresolved parts are independently verified.</returns>
    [Theory]
    [InlineData("a && b", "op_BitwiseAnd", "false")]
    [InlineData("a || b", "op_BitwiseOr", "true")]
    public async Task ConditionalOperatorsExposeTheirPublicModelLimit(string operation, string metadataName,
        string truth)
    {
        using var fixture = Fixture("namespace Fixture; public static class Consumer { " +
                                    "public static Number Read(Number a, Number b) => " + operation + "; }");
        var inventory = await Analyze(fixture);
        var caller = Caller(inventory);
        Assert.Contains(inventory.Edges, edge => edge.From == caller.Id && edge.To == Target(inventory, metadataName).Id
                                                                        && edge.Kind == "call" &&
                                                                        edge.Resolution == "resolved");
        var unresolved = Assert.Single(inventory.Edges,
            edge => edge.From == caller.Id && edge.Kind == "call" && edge.Resolution == "unresolved");
        Assert.Contains("implicit " + truth + " target", unresolved.Detail, StringComparison.Ordinal);
        Assert.DoesNotContain(inventory.Edges, edge => edge.From == caller.Id
                                                       && (edge.To == Target(inventory, "op_True").Id ||
                                                           edge.To == Target(inventory, "op_False").Id));
    }

    /// <summary>An exposed unary condition truth operator binds to its real declared source method.</summary>
    /// <returns>Completion after the direct conditional truth edge is verified.</returns>
    [Fact]
    public async Task DirectConditionRetainsItsExposedTruthMethod()
    {
        using var fixture = Fixture("namespace Fixture; public static class Consumer { " +
                                    "public static int Read(Number value) { if (value) return 1; return 0; } }");
        var inventory = await Analyze(fixture);
        var target = Target(inventory, "op_True");
        var edge = Assert.Single(inventory.Edges, edge => edge.From == Caller(inventory).Id && edge.Kind == "call");
        Assert.Equal(target.Id, edge.To);
        Assert.Equal("resolved", edge.Resolution);
    }

    /// <summary>Unknown runtime or erroneous operand semantics remain explicit rather than binding by operator spelling.</summary>
    /// <param name="declaration">A dynamic binary/conversion or missing-type binary method.</param>
    /// <returns>Completion after an explicit unresolved operator edge and absence of guessed source targets are verified.</returns>
    [Theory]
    [InlineData("public static dynamic Read(dynamic a, dynamic b) => a + b;")]
    [InlineData("public static int Read(dynamic value) => value;")]
    [InlineData("public static object Read(Missing a, Missing b) => a + b;")]
    public async Task DynamicAndUnresolvedOperatorsAreNotGuessed(string declaration)
    {
        using var fixture = Fixture("namespace Fixture; public static class Consumer { " + declaration + " }");
        var inventory = await Analyze(fixture, declaration.Contains("Missing", StringComparison.Ordinal));
        var caller = Caller(inventory);
        Assert.Contains(inventory.Edges, edge => edge.From == caller.Id && edge.Kind == "call"
                                                                        && edge.Resolution == "unresolved" &&
                                                                        edge.Detail!.Contains("operator",
                                                                            StringComparison.Ordinal));
        Assert.DoesNotContain(inventory.Edges, edge => edge.From == caller.Id && edge.Kind == "call"
                                                                              && edge.Resolution == "resolved");
    }

    /// <summary>Built-in numeric/nullable operations and compile-time nameof operands invent no operator calls.</summary>
    /// <returns>Completion after graph calls remain empty despite neighboring declared user-defined operators.</returns>
    [Fact]
    public async Task BuiltinsAndNameofOperandsDoNotInventCalls()
    {
        using var fixture = Fixture("""
                                    namespace Fixture;
                                    public static class Consumer
                                    {
                                        public static object Read(int value, int? nullable, bool flag)
                                        {
                                            value += 1;
                                            value++;
                                            _ = nullable + nullable;
                                            _ = (long)value;
                                            _ = !flag;
                                            return nameof(Number);
                                        }
                                    }
                                    """);
        var inventory = await Analyze(fixture);
        Assert.DoesNotContain(inventory.Edges, edge => edge.From == Caller(inventory).Id && edge.Kind == "call");
    }

    /// <summary>An explicitly invalid nameof conversion remains compile-time error input, never a runtime operator call.</summary>
    /// <returns>Completion after the independent diagnostics check proves this negative source is erroneous.</returns>
    [Fact]
    public async Task InvalidNameofConversionDoesNotInventRuntimeCalls()
    {
        using var fixture = Fixture("namespace Fixture; public static class Consumer { " +
                                    "public static string Read() => nameof((Number)1); }");
        var inventory = await Analyze(fixture, true);
        Assert.DoesNotContain(inventory.Edges, edge => edge.From == Caller(inventory).Id && edge.Kind == "call");
    }

    /// <summary>Anonymous conversion work belongs to its enclosing callable while local-function work remains separate.</summary>
    /// <returns>Completion after distinct conversion costs have the correct authored owner.</returns>
    [Fact]
    public async Task LambdaAndLocalFunctionOperatorsKeepTheirExistingCallableOwners()
    {
        using var fixture = Fixture("""
                                    using System;
                                    namespace Fixture;
                                    public static class Consumer
                                    {
                                        public static Number Read(int value)
                                        {
                                            int Local(Number input) => (int)input;
                                            Func<Number> factory = () => value;
                                            _ = Local(default);
                                            return factory();
                                        }
                                    }
                                    """);
        var inventory = await Analyze(fixture);
        var caller = Caller(inventory);
        var local = Assert.Single(inventory.Methods, method => method.Kind == "LocalFunctionStatement");
        var implicitTarget = Target(inventory, "op_Implicit").Id;
        var explicitTarget = Target(inventory, "op_Explicit").Id;
        Assert.Single(inventory.Edges,
            edge => edge.From == caller.Id && edge.To == implicitTarget && edge.Kind == "call");
        Assert.DoesNotContain(inventory.Edges, edge => edge.From == caller.Id && edge.To == explicitTarget);
        Assert.Single(inventory.Edges,
            edge => edge.From == local.Id && edge.To == explicitTarget && edge.Kind == "call");
        Assert.DoesNotContain(inventory.Edges, edge => edge.From == local.Id && edge.To == implicitTarget);
    }

    /// <summary>Distinct same-line operator sites keep independent targets or unresolved identities.</summary>
    /// <param name="resolved">Whether the line has three known targets or two unknown runtime operators.</param>
    /// <returns>Completion after every same-line site retains its actual semantic identity.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SameLineOperatorSitesRemainDistinct(bool resolved)
    {
        var member = resolved
            ? "public static object Read(Number a, Number b) { _ = +a; return (int)(a + b); }"
            : "public static object Read(dynamic a, dynamic b) { _ = a + b; return a - b; }";
        using var fixture = Fixture("namespace Fixture; public static class Consumer { " + member + " }");
        var inventory = await Analyze(fixture);
        var edges = inventory.Edges.Where(edge => edge.From == Caller(inventory).Id && edge.Kind == "call").ToArray();
        if (resolved)
        {
            var expected = SameLineOperatorMetadataNames
                .Select(name => Target(inventory, name).Id).Order(StringComparer.Ordinal).ToArray();
            Assert.Equal(expected, edges.Select(edge => edge.To).Order(StringComparer.Ordinal));
            Assert.All(edges, edge => Assert.Equal("resolved", edge.Resolution));
        }
        else
        {
            Assert.Equal(2, edges.Length);
            Assert.Equal(2, edges.Select(edge => edge.To).Distinct(StringComparer.Ordinal).Count());
            Assert.All(edges, edge => Assert.Equal("unresolved", edge.Resolution));
            Assert.Contains(edges, edge => inventory.Nodes.Single(node => node.Id == edge.To).Label == "a + b");
            Assert.Contains(edges, edge => inventory.Nodes.Single(node => node.Id == edge.To).Label == "a - b");
        }
    }

    /// <summary>Top-level operators stay separate from local functions and declared type initializer bodies.</summary>
    /// <returns>Completion after each conversion/operator cost is attributed to its existing authored source owner.</returns>
    [Fact]
    public async Task TopLevelOperatorsRespectExistingLocalAndTypeBoundaries()
    {
        using var fixture = new TemporaryRepository();
        fixture.Write("src/Consumer/Consumer.csproj", Project(executable: true));
        fixture.Write("src/Consumer/Number.cs", NumberSource);
        fixture.Write("src/Consumer/Program.cs", """
                                                 using Fixture;
                                                 Number value = default;
                                                 _ = value + value;
                                                 int Local(Number input) => (int)input;
                                                 _ = Local(value);
                                                 public static class Unrelated
                                                 {
                                                     public static Number Field = 1;
                                                 }
                                                 """);
        var inventory = await Analyze(fixture);
        var entry = Assert.Single(inventory.Methods, method => method.Kind == "TopLevelStatements");
        var local = Assert.Single(inventory.Methods, method => method.Kind == "LocalFunctionStatement");
        var addition = Target(inventory, "op_Addition").Id;
        var explicitTarget = Target(inventory, "op_Explicit").Id;
        var implicitTarget = Target(inventory, "op_Implicit").Id;
        Assert.Single(inventory.Edges, edge => edge.From == entry.Id && edge.To == addition && edge.Kind == "call");
        Assert.DoesNotContain(inventory.Edges,
            edge => edge.From == entry.Id && (edge.To == explicitTarget || edge.To == implicitTarget));
        Assert.Single(inventory.Edges,
            edge => edge.From == local.Id && edge.To == explicitTarget && edge.Kind == "call");
        Assert.DoesNotContain(inventory.Edges, edge => edge.From == local.Id && edge.To == addition);
    }

    /// <summary>Primary-constructor initializers retain conversion work under the existing type-declaration owner.</summary>
    /// <returns>Completion after initializer conversions are attributed once without leaking into a neighboring method.</returns>
    [Fact]
    public async Task PrimaryConstructorInitializersRetainTheirExistingOwner()
    {
        using var fixture = Fixture("""
                                    namespace Fixture;
                                    public class Consumer(int value)
                                    {
                                        public Number Field = value;
                                        public Number Property { get; } = value;
                                        public Number Read() => Field;
                                    }
                                    """);
        var inventory = await Analyze(fixture);
        var constructor = Assert.Single(inventory.Methods, method => method.Kind == "ClassDeclaration");
        var target = Target(inventory, "op_Implicit").Id;
        Assert.Single(inventory.Edges, edge => edge.From == constructor.Id && edge.To == target && edge.Kind == "call");
        Assert.DoesNotContain(inventory.Edges, edge => edge.From == Caller(inventory).Id && edge.To == target);
    }

    /// <summary>Constrained static-abstract operators keep the declared interface target and runtime-dependent label.</summary>
    /// <returns>Completion after no concrete implementation is guessed for the generic caller.</returns>
    [Fact]
    public async Task StaticAbstractOperatorsRetainDeclaredRuntimeDispatch()
    {
        using var fixture = Fixture("""
                                    namespace Fixture;
                                    public interface IValue<T> where T : IValue<T>
                                    {
                                        static abstract T operator +(T left, T right);
                                    }
                                    public struct Value : IValue<Value>
                                    {
                                        public static Value operator +(Value left, Value right) => left;
                                    }
                                    public static class Consumer
                                    {
                                        public static T Read<T>(T left, T right) where T : IValue<T> => left + right;
                                    }
                                    """, false);
        var inventory = await Analyze(fixture);
        var target = Assert.Single(inventory.Methods,
            method => method.Kind == "OperatorDeclaration" && method.Id.Contains("IValue", StringComparison.Ordinal));
        var concrete = Assert.Single(inventory.Methods,
            method => method.Kind == "OperatorDeclaration" && !method.Id.Contains("IValue", StringComparison.Ordinal));
        var edge = Assert.Single(inventory.Edges, edge => edge.From == Caller(inventory).Id && edge.Kind == "call");
        Assert.Equal(target.Id, edge.To);
        Assert.Equal("declared-target-runtime-dispatch", edge.Resolution);
        Assert.DoesNotContain(inventory.Edges, edge => edge.From == Caller(inventory).Id && edge.To == concrete.Id);
    }

    /// <summary>Identically named source/external types and operators retain exact assembly/project ownership.</summary>
    /// <returns>Completion after both current source projects and the external framework type remain distinct.</returns>
    [Fact]
    public async Task SameNamedSourceAndExternalOperatorsKeepExactOwnership()
    {
        using var fixture = new TemporaryRepository();
        fixture.Write("src/First/First.csproj", Project());
        fixture.Write("src/First/Type.cs", "namespace First; public struct TimeSpan { " +
                                           "public static TimeSpan operator +(TimeSpan left, TimeSpan right) => left; }");
        fixture.Write("src/Second/Second.csproj", Project());
        fixture.Write("src/Second/Type.cs", "namespace Second; public struct TimeSpan { " +
                                            "public static TimeSpan operator +(TimeSpan left, TimeSpan right) => left; }");
        fixture.Write("src/Consumer/Consumer.csproj", Project("""
                                                              <ProjectReference Include="../First/First.csproj" />
                                                              <ProjectReference Include="../Second/Second.csproj" />
                                                              """));
        fixture.Write("src/Consumer/Consumer.cs", """
                                                  namespace Fixture;
                                                  public static class Consumer
                                                  {
                                                      public static void Read(First.TimeSpan first, Second.TimeSpan second, System.TimeSpan external)
                                                      {
                                                          _ = first + first;
                                                          _ = second + second;
                                                          _ = external + external;
                                                      }
                                                  }
                                                  """);
        var inventory = await Analyze(fixture);
        var edges = inventory.Edges.Where(edge => edge.From == Caller(inventory).Id && edge.Kind == "call").ToArray();
        Assert.Equal(3, edges.Length);
        Assert.Contains(edges, edge =>
            edge.To ==
            "project:src/First/First.csproj@net10.0::M:First.TimeSpan.op_Addition(First.TimeSpan,First.TimeSpan)"
            && edge.Resolution == "resolved");
        Assert.Contains(edges, edge =>
            edge.To ==
            "project:src/Second/Second.csproj@net10.0::M:Second.TimeSpan.op_Addition(Second.TimeSpan,Second.TimeSpan)"
            && edge.Resolution == "resolved");
        Assert.Contains(edges, edge => edge.To.StartsWith("assembly:", StringComparison.Ordinal)
                                       && edge.To.Contains(
                                           "::M:System.TimeSpan.op_Addition(System.TimeSpan,System.TimeSpan)",
                                           StringComparison.Ordinal)
                                       && edge.Resolution == "resolved");
    }

    /// <summary>Creates a source-only project that rejects accidental build/restore and optionally declares real operators.</summary>
    /// <param name="consumer">The exact independently authored consumer source.</param>
    /// <param name="includeNumber">Whether to include the shared operator-family declaration fixture.</param>
    /// <returns>The uniquely owned temporary source tree.</returns>
    private static TemporaryRepository Fixture(string consumer, bool includeNumber = true)
    {
        var fixture = new TemporaryRepository();
        fixture.Write("src/Consumer/Consumer.csproj", Project());
        fixture.Write("src/Consumer/Consumer.cs", consumer);
        if (includeNumber)
        {
            fixture.Write("src/Consumer/Number.cs", NumberSource);
        }

        return fixture;
    }

    /// <summary>Uses the actual evaluated-source pipeline while checking it never changes or builds fixture source.</summary>
    /// <param name="fixture">The exact disposable source tree.</param>
    /// <param name="expectSourceErrors">Only explicitly negative missing-type/nameof inputs permit and require errors.</param>
    /// <returns>The source inventory with unresolved runtime/model limitations left explicit.</returns>
    private static async Task<SourceInventory> Analyze(TemporaryRepository fixture, bool expectSourceErrors = false)
    {
        var before = Files(fixture.Root);
        ValidateSource(fixture.Root, expectSourceErrors);
        var inventory =
            await SourceAnalyzer.AnalyzeAsync(fixture.Root, new SourcePolicy(), TestContext.Current.CancellationToken);
        Assert.True(inventory.Complete, string.Join("\n", inventory.Diagnostics));
        Assert.Equal(before, Files(fixture.Root));
        Assert.DoesNotContain(Directory.EnumerateDirectories(fixture.Root, "*", SearchOption.AllDirectories),
            path => Path.GetFileName(path) is "bin" or "obj");
        return inventory;
    }

    /// <summary>Rejects false-positive graph fixtures using the existing in-memory Roslyn/runtime-reference test pattern.</summary>
    /// <param name="root">Only this independently authored fixture's source tree.</param>
    /// <param name="expectErrors">Whether a deliberately erroneous negative case must report source errors.</param>
    /// <remarks>
    ///     These small fixtures share one TFM and contain no differing project defines/aliases. Combining their
    ///     trees checks language validity only; actual source-project ownership is asserted through SourceAnalyzer.
    /// </remarks>
    private static void ValidateSource(string root, bool expectErrors)
    {
        var token = TestContext.Current.CancellationToken;
        var trees = Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories).Order(StringComparer.Ordinal)
            .Select(path => CSharpSyntaxTree.ParseText(File.ReadAllText(path),
                new CSharpParseOptions(LanguageVersion.Preview), path, cancellationToken: token)).ToArray();
        var runtime = Path.GetDirectoryName(typeof(object).Assembly.Location);
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Where(path => Path.GetDirectoryName(path) == runtime)
            .Select(path => MetadataReference.CreateFromFile(path)).ToArray();
        var executable = trees.Any(tree =>
            tree.GetCompilationUnitRoot(token).Members.OfType<GlobalStatementSyntax>().Any());
        var compilation = CSharpCompilation.Create("OperatorFixture", trees, references,
            new CSharpCompilationOptions(executable
                ? OutputKind.ConsoleApplication
                : OutputKind.DynamicallyLinkedLibrary));
        var errors = compilation.GetDiagnostics(token)
            .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ToArray();
        if (expectErrors)
        {
            Assert.NotEmpty(errors);
        }
        else
        {
            Assert.True(errors.Length == 0, string.Join("\n", errors.Select(error => error.ToString())));
        }
    }

    /// <summary>Finds only the authored consumer entry method, without matching unrelated operator names.</summary>
    /// <param name="inventory">The captured fixture inventory.</param>
    /// <returns>The exact Read callable.</returns>
    private static MethodRecord Caller(SourceInventory inventory)
    {
        return Assert.Single(inventory.Methods,
            method => method.Symbol.Contains("Consumer.Read", StringComparison.Ordinal));
    }

    /// <summary>Finds the independently declared source operator by its exact metadata-name component.</summary>
    /// <param name="inventory">The captured fixture inventory.</param>
    /// <param name="metadataName">The expected selected method.</param>
    /// <returns>The actual source callable whose full project/framework ID must be used by the graph.</returns>
    private static MethodRecord Target(SourceInventory inventory, string metadataName)
    {
        return Assert.Single(inventory.Methods,
            method => method.Id.Contains("::M:Fixture.Number." + metadataName + "(", StringComparison.Ordinal));
    }

    /// <summary>Creates evaluation-only project XML with no inherited repository settings.</summary>
    /// <param name="references">Already authored project-reference items for this fixture.</param>
    /// <param name="executable">Whether the source contains an authored top-level entry point.</param>
    /// <returns>Fixture project text.</returns>
    private static string Project(string references = "", bool executable = false)
    {
        return $$"""
                 <Project Sdk="Microsoft.NET.Sdk">
                   <PropertyGroup><TargetFramework>net10.0</TargetFramework><OutputType>{{(executable ? "Exe" : "Library")}}</OutputType></PropertyGroup>
                   <ItemGroup>{{references}}</ItemGroup>
                   <Target Name="RejectInventoryBuild" BeforeTargets="Build;Restore"><Error Text="Inventory invoked Build or Restore." /></Target>
                 </Project>
                 """;
    }

    /// <summary>Captures exact bytes so graph extraction cannot silently write source or generated outputs.</summary>
    /// <param name="root">The owned fixture directory.</param>
    /// <returns>Ordered relative paths and SHA-256 values.</returns>
    private static string[] Files(string root)
    {
        return Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
            .Order(StringComparer.Ordinal)
            .Select(path => Path.GetRelativePath(root, path) + ":" + ReportJson.HashFile(path)).ToArray();
    }
}
