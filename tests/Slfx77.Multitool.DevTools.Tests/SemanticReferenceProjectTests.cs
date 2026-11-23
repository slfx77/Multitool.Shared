using Xunit;

namespace Slfx77.Multitool.DevTools.Tests;

/// <summary>
///     Requires explicit imported source binding without importing ownership, generated outputs or a second project
///     discovery tree.
/// </summary>
public sealed class SemanticReferenceProjectTests
{
    private const string ImportedProject = """
                                           <Project Sdk="Microsoft.NET.Sdk">
                                             <PropertyGroup><TargetFramework>net10.0</TargetFramework><EnableDefaultCompileItems>false</EnableDefaultCompileItems><DefineConstants>IMPORTED_SIGNATURE</DefineConstants></PropertyGroup>
                                             <ItemGroup><Compile Include="../Shared/ModelRoot.cs" /></ItemGroup>
                                             <Target Name="RejectInventoryBuild" BeforeTargets="Build;Restore"><Error Text="Inventory invoked Build or Restore." /></Target>
                                           </Project>
                                           """;

    private const string ImportedSource = """
                                          #if IMPORTED_SIGNATURE
                                          namespace Fixture.Imported;
                                          public partial class ModelRoot
                                          {
                                              public ModelRoot() { }
                                              public int Read() => 7;
                                              public int Value => Read();
                                          }
                                          #endif
                                          """;

    /// <summary>
    ///     Resolves the captured imported signature/call and hashes its bytes while excluding every imported callable and
    ///     audit body.
    /// </summary>
    /// <param name="trailingSeparator">Whether the supplied repository root retains a directory separator.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ImportedTypesResolveWithoutAuthoredBodyCoverageOrBuildOutputs(bool trailingSeparator)
    {
        using var fixture = Fixture();
        // A nearby project is deliberately not valid: the allowlist must not walk its directory.
        fixture.Write("third_party/Dependency/upstream/Unselected.csproj", "not project XML");
        var root = fixture.Root + (trailingSeparator ? Path.DirectorySeparatorChar.ToString() : "");
        var before = Files(fixture.Root);
        var ordinary =
            await SourceAnalyzer.AnalyzeAsync(fixture.Root, new SourcePolicy(), TestContext.Current.CancellationToken);
        Assert.Contains(ordinary.Edges, edge => edge.Kind == "project-reference" && edge.Resolution == "unresolved");
        Assert.DoesNotContain(ordinary.Exclusions, excluded => excluded.Kind == "semantic-reference-source");

        var inventory = await SourceAnalyzer.AnalyzeAsync(root, Policy(), TestContext.Current.CancellationToken);
        Assert.True(inventory.Complete, string.Join("\n", inventory.Diagnostics));
        var caller = Assert.Single(inventory.Methods);
        Assert.Equal("project:src/Consumer/Consumer.csproj@net10.0::M:Consumer.Read(Fixture.Imported.ModelRoot)",
            caller.Id);
        Assert.Contains(inventory.Edges, edge =>
            edge.From == caller.Id && edge.Kind == "call" && edge.Resolution == "resolved"
            && edge.To ==
            "project:third_party/Dependency/Dependency.csproj@net10.0::M:Fixture.Imported.ModelRoot.Read");
        Assert.Contains(inventory.Nodes, node => node.Id == "project:third_party/Dependency/Dependency.csproj@net10.0"
                                                 && node.Kind == "semantic-project");
        Assert.DoesNotContain(inventory.Edges, edge =>
            edge.From.StartsWith("project:third_party/", StringComparison.Ordinal)
            && edge.Kind is "contains-method" or "call");
        Assert.DoesNotContain(inventory.AuditIssues,
            issue => issue.File.StartsWith("third_party/", StringComparison.Ordinal));
        Assert.Equal(0,
            Assert.Single(inventory.Projects,
                project => project.Path.StartsWith("third_party/", StringComparison.Ordinal)).SourceFiles);
        var source = Assert.Single(inventory.Exclusions, excluded => excluded.Kind == "semantic-reference-source");
        Assert.Equal("third_party/Shared/ModelRoot.cs", source.Path);
        Assert.Equal(ReportJson.HashFile(Path.Combine(fixture.Root, source.Path)), source.SourceHash);
        var projectInput =
            Assert.Single(inventory.Exclusions, excluded => excluded.Kind == "semantic-reference-project");
        Assert.Equal(ReportJson.HashFile(Path.Combine(fixture.Root, projectInput.Path)), projectInput.SourceHash);
        Assert.Equal(before, Files(fixture.Root));
        Assert.DoesNotContain(Directory.EnumerateDirectories(fixture.Root, "*", SearchOption.AllDirectories),
            directory => Path.GetFileName(directory) is "bin" or "obj");

        fixture.Write(source.Path, ImportedSource.Replace("=> 7", "=> 9", StringComparison.Ordinal));
        var changed = await SourceAnalyzer.AnalyzeAsync(fixture.Root, Policy(), TestContext.Current.CancellationToken);
        Assert.True(changed.Complete, string.Join("\n", changed.Diagnostics));
        Assert.Equal(caller.Id, Assert.Single(changed.Methods).Id);
        Assert.Equal(caller.SourceHash, Assert.Single(changed.Methods).SourceHash);
        Assert.NotEqual(source.SourceHash, Assert.Single(changed.Exclusions,
            excluded => excluded.Kind == "semantic-reference-source").SourceHash);
    }

    /// <summary>
    ///     Links imported declarations through a normal source project instead of injecting them globally into all
    ///     projects.
    /// </summary>
    [Fact]
    public async Task ImportedReferenceUsesExistingTransitiveProjectRules()
    {
        using var fixture = Fixture();
        fixture.Write("src/Bridge/Bridge.csproj", Project("../../third_party/Dependency/Dependency.csproj"));
        fixture.Write("src/Bridge/Bridge.cs",
            "public sealed class Bridge { public Fixture.Imported.ModelRoot Model { get; } }");
        fixture.Write("src/Consumer/Consumer.csproj", Project("../Bridge/Bridge.csproj"));
        fixture.Write("src/Unrelated/Unrelated.csproj", Project());
        fixture.Write("src/Unrelated/Unrelated.cs",
            "public static class Unrelated { public static int Read() => new Fixture.Imported.ModelRoot().Read(); }");
        var inventory =
            await SourceAnalyzer.AnalyzeAsync(fixture.Root, Policy(), TestContext.Current.CancellationToken);
        Assert.True(inventory.Complete, string.Join("\n", inventory.Diagnostics));
        Assert.Contains(inventory.Methods,
            method => method.Id.EndsWith("::M:Consumer.Read(Fixture.Imported.ModelRoot)", StringComparison.Ordinal));
        Assert.Contains(inventory.Edges, edge =>
            edge.From.EndsWith("::M:Consumer.Read(Fixture.Imported.ModelRoot)", StringComparison.Ordinal)
            && edge.Kind == "call" && edge.Resolution == "resolved");
        Assert.Contains(inventory.Edges, edge => edge.From.EndsWith("::M:Unrelated.Read", StringComparison.Ordinal)
                                                 && edge.Kind == "call" && edge.Resolution == "unresolved");
        Assert.DoesNotContain(inventory.Methods,
            method => method.Project.StartsWith("third_party/", StringComparison.Ordinal));
    }

    /// <summary>Rejects malformed, missing, duplicate and conflicting declarations before evaluating any project.</summary>
    /// <param name="fault">The explicit invalid policy case.</param>
    [Theory]
    [InlineData("null-array")]
    [InlineData("null-entry")]
    [InlineData("empty")]
    [InlineData("missing")]
    [InlineData("directory")]
    [InlineData("not-project")]
    [InlineData("escape")]
    [InlineData("absolute")]
    [InlineData("drive-relative")]
    [InlineData("duplicate")]
    [InlineData("authored-conflict")]
    public async Task InvalidPolicyIsRejectedWithoutEvaluation(string fault)
    {
        using var fixture = Fixture();
        // Invalid authored XML would produce an inventory diagnostic if evaluation were reached.
        fixture.Write("src/Consumer/Consumer.csproj", "not project XML");
        string[] paths = fault switch
        {
            "null-array" => null!,
            "null-entry" => [null!],
            "empty" => [" "],
            "missing" => ["third_party/Missing.csproj"],
            "directory" => ["third_party/Dependency"],
            "not-project" => ["third_party/Shared/ModelRoot.cs"],
            "escape" => ["../outside.csproj"],
            "absolute" => [Path.Combine(fixture.Root, "third_party/Dependency/Dependency.csproj")],
            "drive-relative" => ["C:relative.csproj"],
            "duplicate" =>
                ["third_party/Dependency/Dependency.csproj", "third_party/Dependency/../Dependency/Dependency.csproj"],
            "authored-conflict" => ["src/Consumer/Consumer.csproj"],
            _ => throw new InvalidOperationException("Unexpected fixture case.")
        };
        var before = Files(fixture.Root);
        await Assert.ThrowsAsync<InvalidDataException>(() => SourceAnalyzer.AnalyzeAsync(fixture.Root,
            new SourcePolicy { SemanticReferenceProjects = paths }, TestContext.Current.CancellationToken));
        Assert.Equal(before, Files(fixture.Root));
    }

    /// <summary>Missing and syntactically invalid imported Compile inputs cannot silently earn a complete inventory.</summary>
    /// <param name="missing">Whether the evaluated source item is absent rather than malformed.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InvalidImportedCompileInputMakesInventoryIncomplete(bool missing)
    {
        using var fixture = Fixture();
        if (missing)
        {
            fixture.Write("third_party/Dependency/Dependency.csproj",
                ImportedProject.Replace("ModelRoot.cs", "Missing.cs", StringComparison.Ordinal));
        }
        else
        {
            fixture.Write("third_party/Shared/ModelRoot.cs", "namespace Broken { public class");
        }

        var inventory =
            await SourceAnalyzer.AnalyzeAsync(fixture.Root, Policy(), TestContext.Current.CancellationToken);
        Assert.False(inventory.Complete);
        Assert.Contains(inventory.Diagnostics, message => message.StartsWith("error:", StringComparison.Ordinal)
                                                          && message.Contains(missing ? "missing" : "syntax",
                                                              StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(inventory.Methods,
            method => method.Project.StartsWith("third_party/", StringComparison.Ordinal));
    }

    /// <summary>Restored project outputs cannot substitute for an imported source tree outside the selected repository.</summary>
    [Fact]
    public async Task ExternalImportedCompileInputIsRejected()
    {
        using var fixture = Fixture();
        using var external = new TemporaryRepository();
        external.Write("ModelRoot.cs", ImportedSource);
        fixture.Write("third_party/Dependency/Dependency.csproj", ImportedProject.Replace("../Shared/ModelRoot.cs",
            Path.Combine(external.Root, "ModelRoot.cs"), StringComparison.Ordinal));
        var inventory =
            await SourceAnalyzer.AnalyzeAsync(fixture.Root, Policy(), TestContext.Current.CancellationToken);
        Assert.False(inventory.Complete);
        Assert.Contains(inventory.Diagnostics, message => message.StartsWith("error:", StringComparison.Ordinal)
                                                          && message.Contains("escapes repository",
                                                              StringComparison.Ordinal));
        Assert.DoesNotContain(inventory.Exclusions, excluded => excluded.Kind == "semantic-reference-source");
    }

    /// <summary>Serializes additive semantic source hashes while leaving ordinary exclusion JSON unchanged.</summary>
    [Fact]
    public void OptionalSourceHashDoesNotChangeOrdinaryExclusionShape()
    {
        using var fixture = new TemporaryRepository();
        var path = Path.Combine(fixture.Root, "exclusions.json");
        var ordinary = new ExcludedSource("old", "vendor", "Ownership boundary.");
        var (oldPath, oldKind, oldReason) = ordinary;
        Assert.Equal(("old", "vendor", "Ownership boundary."), (oldPath, oldKind, oldReason));
        ReportJson.Write(path, ordinary);
        Assert.DoesNotContain("sourceHash", File.ReadAllText(path), StringComparison.Ordinal);
        ReportJson.Write(path,
            new ExcludedSource("imported.cs", "semantic-reference-source", "Binding only.") { SourceHash = "EXACT" });
        Assert.Equal("EXACT", ReportJson.Read<ExcludedSource>(path).SourceHash);
        fixture.Write("policy.json", "{\"semanticReferenceProjects\":[\"third_party/Dependency/Dependency.csproj\"]}");
        Assert.Equal(Policy().SemanticReferenceProjects,
            ReportJson.Read<SourcePolicy>(Path.Combine(fixture.Root, "policy.json")).SemanticReferenceProjects);
    }

    /// <summary>Creates a fresh ordinary/imported source boundary without any restore or build output.</summary>
    /// <returns>The uniquely owned fixture whose caller must dispose it.</returns>
    private static TemporaryRepository Fixture()
    {
        var fixture = new TemporaryRepository();
        fixture.Write("src/Consumer/Consumer.csproj", Project("../../third_party/Dependency/Dependency.csproj"));
        fixture.Write("src/Consumer/Consumer.cs",
            "using Fixture.Imported; public static class Consumer { /// <summary>Calls the external source.</summary>\npublic static int Read(ModelRoot model) => model.Read(); }");
        fixture.Write("third_party/Dependency/Dependency.csproj", ImportedProject);
        fixture.Write("third_party/Shared/ModelRoot.cs", ImportedSource);
        return fixture;
    }

    /// <summary>Names only the wrapper project, not its adjacent upstream tree.</summary>
    /// <returns>A fresh explicit ownership policy.</returns>
    private static SourcePolicy Policy()
    {
        return new SourcePolicy { SemanticReferenceProjects = ["third_party/Dependency/Dependency.csproj"] };
    }

    /// <summary>Returns an SDK project that rejects any attempted build or restore.</summary>
    /// <param name="reference">Optional exact project dependency relative to the project directory.</param>
    /// <returns>Evaluation-only fixture XML.</returns>
    private static string Project(string? reference = null)
    {
        return $"""
                <Project Sdk="Microsoft.NET.Sdk">
                  <PropertyGroup><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings></PropertyGroup>
                  <ItemGroup>{(reference is null ? "" : $"<ProjectReference Include=\"{reference}\" />")}</ItemGroup>
                  <Target Name="RejectInventoryBuild" BeforeTargets="Build;Restore"><Error Text="Inventory invoked Build or Restore." /></Target>
                </Project>
                """;
    }

    /// <summary>Captures all fixture paths and exact bytes to detect accidental output generation.</summary>
    /// <param name="root">Owned temporary fixture directory.</param>
    /// <returns>Deterministically ordered path/hash strings.</returns>
    private static string[] Files(string root)
    {
        return Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
            .Order(StringComparer.Ordinal)
            .Select(path => Path.GetRelativePath(root, path) + ":" + ReportJson.HashFile(path)).ToArray();
    }
}
