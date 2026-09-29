using Xunit;

namespace Slfx77.Multitool.DevTools.Tests;

/// <summary>Separates semantic language operators/constraints from real user symbols and unresolved metadata.</summary>
public sealed class LanguageConstructTests
{
    private const string Owner = "project:src/Consumer/Consumer.csproj@net10.0";
    private const string ConsumerType = Owner + "::type:Fixture.Consumer";
    private const string ConsumerRead = Owner + "::M:Fixture.Consumer.Read";

    /// <summary>Removes the nameof operator pseudo-call/type while retaining a type referenced only by its argument.</summary>
    [Fact]
    public async Task NameOfRetainsArgumentTypeWithoutInventingRuntimeCall()
    {
        using var fixture = Fixture("""
                                    namespace Fixture;
                                    public static class Consumer
                                    {
                                        public static string Read() => nameof(Library.ArgumentOnly) + nameof(Library.ArgumentOnly.Value);
                                    }
                                    """, "../Library/Library.csproj");
        fixture.Write("src/Library/Library.csproj", Project());
        fixture.Write("src/Library/Library.cs",
            "namespace Library; public sealed class ArgumentOnly { public int Value; }");
        var before = Files(fixture.Root);
        var inventory = await Analyze(fixture);
        var method = Assert.Single(inventory.Methods);
        Assert.DoesNotContain(inventory.Edges, edge => edge.From == method.Id && edge.Kind == "call");
        Assert.DoesNotContain(inventory.Edges, edge => edge.From == ConsumerType && edge.Resolution == "unresolved");
        Assert.Contains(inventory.Edges, edge => edge.From == ConsumerType && edge.Kind == "type-signature"
                                                                           && edge.To ==
                                                                           "project:src/Library/Library.csproj@net10.0::type:Library.ArgumentOnly" &&
                                                                           edge.Resolution == "resolved");
        Assert.Equal(before, Files(fixture.Root));
    }

    /// <summary>Retains a real method named nameof whether its call is escaped, unescaped or qualified.</summary>
    /// <param name="call">An invocation that semantically binds to the authored method.</param>
    [Theory]
    [InlineData("@nameof(1)")]
    [InlineData("nameof(1)")]
    [InlineData("Consumer.@nameof(1)")]
    public async Task NamedMethodIsAnActualCall(string call)
    {
        using var fixture = Fixture($$"""
                                      namespace Fixture;
                                      public static class Consumer
                                      {
                                          public static int @nameof(int value) => value;
                                          public static int Read() => {{call}};
                                      }
                                      """);
        var inventory = await Analyze(fixture);
        Assert.Contains(inventory.Edges, edge => edge.From == ConsumerRead && edge.Kind == "call"
                                                                           && edge.To ==
                                                                           Owner +
                                                                           "::M:Fixture.Consumer.nameof(System.Int32)" &&
                                                                           edge.Resolution == "resolved");
        Assert.DoesNotContain(inventory.Edges, edge => edge.From == ConsumerRead && edge.Resolution == "unresolved");
    }

    /// <summary>Recognizes true notnull constraints on each supported declaration shape without inventing missing types.</summary>
    /// <param name="declaration">A class, method, local function or nested delegate constraint.</param>
    [Theory]
    [InlineData("public class Consumer<T> where T : notnull { }")]
    [InlineData("public class Consumer { public object Read<T>() where T : notnull => typeof(T); }")]
    [InlineData(
        "public class Consumer { public object Read() { object Local<T>() where T : notnull => typeof(T); return Local<string>(); } }")]
    [InlineData("public class Consumer { public delegate void Handler<T>(T value) where T : notnull; }")]
    public async Task NotNullConstraintIsNotATypeReference(string declaration)
    {
        using var fixture = Fixture("#nullable enable\nnamespace Fixture;\n" + declaration);
        var inventory = await Analyze(fixture);
        Assert.DoesNotContain(inventory.Edges,
            edge => edge.Kind == "type-signature" && edge.Resolution == "unresolved");
        Assert.DoesNotContain(inventory.Nodes, node => node.Kind == "type" && node.Label is "notnull" or "?");
    }

    /// <summary>Preserves escaped contextual type names, including a real class constraint spelled @notnull.</summary>
    /// <param name="name">The authored contextual type name.</param>
    /// <param name="constraint">The syntax that must bind to that actual class.</param>
    [Theory]
    [InlineData("nameof", "@nameof")]
    [InlineData("notnull", "@notnull")]
    [InlineData("notnull", "Fixture.@notnull")]
    public async Task ContextualTypeNamesRemainDependencyTargets(string name, string constraint)
    {
        using var fixture = Fixture($$"""
                                      namespace Fixture;
                                      public class @{{name}} { }
                                      public class Consumer<T> where T : {{constraint}} { }
                                      """);
        var inventory = await Analyze(fixture);
        Assert.Contains(inventory.Edges, edge => edge.From == Owner + "::type:Fixture.Consumer<T>"
                                                 && edge.To == Owner + "::type:Fixture." + name &&
                                                 edge.Kind == "type-signature" && edge.Resolution == "resolved");
    }

    /// <summary>Retains genuine missing types inside a nameof argument and a neighboring real constraint.</summary>
    [Fact]
    public async Task MissingArgumentAndConstraintTypesRemainUnresolved()
    {
        using var fixture = Fixture("""
                                    #nullable enable
                                    namespace Fixture;
                                    public class Consumer<T> where T : notnull, MissingConstraint
                                    {
                                        public static string Read() => nameof(MissingNamespace.MissingType);
                                    }
                                    """);
        var inventory = await Analyze(fixture);
        var type = Owner + "::type:Fixture.Consumer<T>";
        var missing = inventory.Edges.Where(edge =>
                edge.From == type && edge.Kind == "type-signature" && edge.Resolution == "unresolved")
            .Select(edge => inventory.Nodes.Single(node => node.Id == edge.To).Label).ToArray();
        // Roslyn represents the invalid nameof argument as an error type with display "?".
        // Preserve that actual error symbol instead of assigning it a guessed qualified name.
        Assert.Equal(["?", "MissingConstraint"], missing.Order(StringComparer.Ordinal));
        Assert.DoesNotContain(inventory.Edges,
            edge => edge.From == Assert.Single(inventory.Methods).Id && edge.Kind == "call");
    }

    /// <summary>Preserves escaped unresolved calls and framework reflection limits instead of filtering identifier spelling.</summary>
    [Fact]
    public async Task MissingEscapedCallsAndReflectionRemainVisible()
    {
        using var fixture = Fixture("""
                                    namespace Fixture;
                                    public class Consumer
                                    {
                                        public object Read() { var value = @nameof(1); return typeof(string).GetMethod(value); }
                                    }
                                    """);
        var inventory = await Analyze(fixture);
        Assert.Contains(inventory.Edges, edge =>
            edge.From == ConsumerRead && edge.Kind == "call" && edge.Resolution == "unresolved"
            && inventory.Nodes.Single(node => node.Id == edge.To).Label == "@nameof(1)");
        // Give reflection a separately well-typed argument so unresolved overloads do not stand in for runtime-target evidence.
        fixture.Write("src/Consumer/Consumer.cs",
            "namespace Fixture; public class Consumer { public object Read() => typeof(string).GetMethod(\"Substring\"); }");
        var reflection = await Analyze(fixture);
        Assert.Contains(reflection.Edges, edge =>
            edge.From == ConsumerRead && edge.Kind == "call" && edge.Resolution == "unresolved"
            && reflection.Nodes.Single(node => node.Id == edge.To).Label == "Runtime reflection target");
    }

    /// <summary>Runs the actual source pipeline while requiring successful bounded project evaluation.</summary>
    /// <param name="fixture">The isolated source-only fixture.</param>
    /// <returns>A complete source capture whose legitimate semantic gaps remain explicit graph edges.</returns>
    private static async Task<SourceInventory> Analyze(TemporaryRepository fixture)
    {
        var inventory =
            await SourceAnalyzer.AnalyzeAsync(fixture.Root, new SourcePolicy(), TestContext.Current.CancellationToken);
        Assert.True(inventory.Complete, string.Join("\n", inventory.Diagnostics));
        return inventory;
    }

    /// <summary>Creates an ordinary source project without building, restoring or inheriting repository settings.</summary>
    /// <param name="source">The independently authored language fixture.</param>
    /// <param name="reference">An optional additional current-source dependency.</param>
    /// <returns>The uniquely owned temporary source tree.</returns>
    private static TemporaryRepository Fixture(string source, string? reference = null)
    {
        var fixture = new TemporaryRepository();
        fixture.Write("src/Consumer/Consumer.csproj", Project(reference));
        fixture.Write("src/Consumer/Consumer.cs", source);
        return fixture;
    }

    /// <summary>Creates evaluation-only SDK XML that rejects hidden build/restore execution.</summary>
    /// <param name="reference">An optional project path relative to the consumer.</param>
    /// <returns>Fixture project XML.</returns>
    private static string Project(string? reference = null)
    {
        return $$"""
                 <Project Sdk="Microsoft.NET.Sdk">
                   <PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup>
                   <ItemGroup>{{(reference is null ? "" : $"<ProjectReference Include=\"{reference}\" />")}}</ItemGroup>
                   <Target Name="RejectInventoryBuild" BeforeTargets="Build;Restore"><Error Text="Inventory invoked Build or Restore." /></Target>
                 </Project>
                 """;
    }

    /// <summary>Captures fixture bytes to detect output creation or source mutation by inventory.</summary>
    /// <param name="root">The owned fixture directory.</param>
    /// <returns>Ordered relative paths and SHA-256 values.</returns>
    private static string[] Files(string root)
    {
        return Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
            .Order(StringComparer.Ordinal)
            .Select(path => Path.GetRelativePath(root, path) + ":" + ReportJson.HashFile(path)).ToArray();
    }
}
