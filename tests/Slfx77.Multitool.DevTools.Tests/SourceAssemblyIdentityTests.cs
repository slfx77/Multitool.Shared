using System.Text.Json.Nodes;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Emit;
using Xunit;

namespace Slfx77.Multitool.DevTools.Tests;

/// <summary>Exercises signed source identity against independently emitted external API metadata without project outputs.</summary>
public sealed class SourceAssemblyIdentityTests
{
    private const string ImportedOwner = "project:third_party/Dependency/Dependency.csproj@net10.0";

    private const string ImportedSource =
        "namespace Fixture.Imported; public sealed class ModelRoot { public int Read() => 7; }";

    /// <summary>Binds a package's signed dependency to current source and preserves imported ownership/key provenance.</summary>
    /// <param name="publicSign">The evaluated public-sign compiler option.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SignedSourceBindsPackagedApiWithoutDependencyOutput(bool publicSign)
    {
        using var fixture = Fixture(publicSign);
        var before = Files(fixture.Root);
        var inventory =
            await SourceAnalyzer.AnalyzeAsync(fixture.Root, Policy(), TestContext.Current.CancellationToken);
        Assert.True(inventory.Complete, string.Join("\n", inventory.Diagnostics));
        Assert.Equal(before, Files(fixture.Root));
        var method = Assert.Single(inventory.Methods);
        Assert.Contains("Consumer.Read(Fixture.Imported.ModelRoot)", method.Id, StringComparison.Ordinal);
        Assert.DoesNotContain(inventory.Edges, edge => edge.From == method.Id && edge.Resolution == "unresolved");
        Assert.Contains(inventory.Edges, edge => edge.From == method.Id && edge.Kind == "call"
                                                                        && edge.To == ImportedOwner +
                                                                        "::M:Fixture.Imported.ModelRoot.Read");
        Assert.Contains(inventory.Edges,
            edge => edge.From == method.Id && edge.To.StartsWith("assembly:Fixture.Api::", StringComparison.Ordinal));
        Assert.Equal("Fixture.Dependency, Version=1.2.3.4, Culture=neutral, PublicKeyToken=" + PublicKeyToken(),
            Assert.Single(inventory.Nodes, node => node.Id == "source-assembly:" + ImportedOwner).Label);
        Assert.Equal(ReportJson.HashFile(Path.Combine(fixture.Root, "third_party/Dependency/key.pub")),
            Assert.Single(inventory.Exclusions, excluded => excluded.Kind == "semantic-reference-signing-key")
                .SourceHash);
        Assert.Equal(ReportJson.HashFile(Path.Combine(fixture.Root, "third_party/Dependency/ModelRoot.cs")),
            Assert.Single(inventory.Exclusions, excluded => excluded.Kind == "semantic-reference-source").SourceHash);
        Assert.DoesNotContain(inventory.AuditIssues,
            issue => issue.File.StartsWith("third_party/", StringComparison.Ordinal));
        Assert.DoesNotContain(inventory.Edges,
            edge => edge.From.StartsWith(ImportedOwner + "::", StringComparison.Ordinal));
        Assert.DoesNotContain(Directory.EnumerateFiles(fixture.Root, "*.dll", SearchOption.AllDirectories),
            path => Path.GetFileName(path) != "Fixture.Api.dll");

        fixture.Write("third_party/Dependency/ModelRoot.cs",
            ImportedSource.Replace("=> 7", "=> 19", StringComparison.Ordinal));
        var updated = await SourceAnalyzer.AnalyzeAsync(fixture.Root, Policy(), TestContext.Current.CancellationToken);
        Assert.True(updated.Complete, string.Join("\n", updated.Diagnostics));
        Assert.Equal(method.Id, Assert.Single(updated.Methods).Id);
        Assert.NotEqual(
            Assert.Single(inventory.Exclusions, excluded => excluded.Kind == "semantic-reference-source").SourceHash,
            Assert.Single(updated.Exclusions, excluded => excluded.Kind == "semantic-reference-source").SourceHash);
        Assert.DoesNotContain(updated.Edges, edge => edge.From == method.Id && edge.Resolution == "unresolved");
    }

    /// <summary>A different declared public key leaves the external API's expected dependency explicitly unresolved.</summary>
    [Fact]
    public async Task WrongKeyDoesNotInventSuccessfulPackageBinding()
    {
        using var fixture = Fixture(false);
        File.WriteAllBytes(Path.Combine(fixture.Root, "third_party/Dependency/key.pub"),
            typeof(object).Assembly.GetName().GetPublicKey()!);
        var inventory =
            await SourceAnalyzer.AnalyzeAsync(fixture.Root, Policy(), TestContext.Current.CancellationToken);
        Assert.True(inventory.Complete, string.Join("\n", inventory.Diagnostics));
        var method = Assert.Single(inventory.Methods);
        Assert.Contains(inventory.Edges,
            edge => edge.From == method.Id && edge.Kind == "call" && edge.Resolution == "unresolved");
        Assert.DoesNotContain(inventory.Nodes, node => node.Id == "source-assembly:" + ImportedOwner
                                                       && node.Label.EndsWith("PublicKeyToken=" + PublicKeyToken(),
                                                           StringComparison.Ordinal));
    }

    /// <summary>Honors SDK generation switches, evaluated numeric defaults, and source-declared assembly version.</summary>
    /// <param name="properties">Evaluated identity property fragment.</param>
    /// <param name="sourceVersion">Optional source version attribute.</param>
    /// <param name="expected">Expected actual CLR assembly version.</param>
    [Theory]
    [InlineData("<Version>1.2.3-beta.4+build.5</Version>", "", "1.2.3.0")]
    [InlineData("<Version>4.5</Version>", "", "4.5.0.0")]
    [InlineData("<AssemblyVersion>2.3.4.5</AssemblyVersion>", "", "2.3.4.5")]
    [InlineData("<GenerateAssemblyInfo>false</GenerateAssemblyInfo>", "3.4.5.6", "3.4.5.6")]
    [InlineData("<GenerateAssemblyVersionAttribute>false</GenerateAssemblyVersionAttribute>", "3.4.5.6", "3.4.5.6")]
    [InlineData("<GenerateAssemblyInfo>false</GenerateAssemblyInfo>", "", "0.0.0.0")]
    public async Task CapturesSupportedVersionOrigins(string properties, string sourceVersion, string expected)
    {
        using var fixture = new TemporaryRepository();
        fixture.Write("src/Consumer/Consumer.csproj", Project(properties));
        fixture.Write("src/Consumer/Consumer.cs",
            (sourceVersion.Length == 0
                ? ""
                : "[assembly: System.Reflection.AssemblyVersion(\"" + sourceVersion + "\")]\n") +
            "public static class Consumer { /// <summary>Fixture callable.</summary>\npublic static int Read() => 7; }");
        var inventory =
            await SourceAnalyzer.AnalyzeAsync(fixture.Root, new SourcePolicy(), TestContext.Current.CancellationToken);
        Assert.True(inventory.Complete, string.Join("\n", inventory.Diagnostics));
        Assert.Single(inventory.Methods);
        Assert.Contains(inventory.Nodes, node => node.Id.StartsWith("source-assembly:", StringComparison.Ordinal)
                                                 && node.Label == "Consumer, Version=" + expected +
                                                 ", Culture=neutral, PublicKeyToken=null");
    }

    /// <summary>Rejects identity inputs that cannot be captured faithfully without custom build or machine state.</summary>
    /// <param name="properties">Unsupported evaluated property fragment.</param>
    /// <param name="attribute">Optional conflicting/source signing declaration.</param>
    [Theory]
    [InlineData("<AssemblyVersion>1.2.*</AssemblyVersion>", "")]
    [InlineData("<AssemblyVersion>1.2.65535.0</AssemblyVersion>", "")]
    [InlineData("<Version>1.2.3++build</Version>", "")]
    [InlineData("<GenerateAssemblyInfo>maybe</GenerateAssemblyInfo>", "")]
    [InlineData("<SignAssembly>true</SignAssembly>", "")]
    [InlineData("<KeyContainerName>MachineOnly</KeyContainerName>", "")]
    [InlineData("<SignAssembly>true</SignAssembly><AssemblyOriginatorKeyFile>missing.snk</AssemblyOriginatorKeyFile>",
        "")]
    [InlineData("<SignAssembly>true</SignAssembly><AssemblyOriginatorKeyFile>key.pfx</AssemblyOriginatorKeyFile>", "")]
    [InlineData(
        "<SignAssembly>true</SignAssembly><AssemblyOriginatorKeyFile>key.pub</AssemblyOriginatorKeyFile><KeyOriginatorFile>other.pub</KeyOriginatorFile>",
        "")]
    [InlineData("", "[assembly: System.Reflection.AssemblyVersion(\"2.3.4.5\")]")]
    [InlineData("<GenerateAssemblyInfo>false</GenerateAssemblyInfo>",
        "[assembly: System.Reflection.AssemblyVersion(\"1.2.*\")]")]
    [InlineData("", "[assembly: System.Reflection.AssemblyKeyFile(\"key.pub\")]")]
    public async Task UnsupportedIdentityMarksInventoryIncomplete(string properties, string attribute)
    {
        using var fixture = new TemporaryRepository();
        fixture.Write("src/Consumer/Consumer.csproj", Project(properties));
        fixture.Write("src/Consumer/Consumer.cs", attribute + "\npublic class Consumer { public void Read() { } }");
        fixture.Write("src/Consumer/key.pfx", "Not a certificate; must be rejected before key interpretation.");
        var inventory =
            await SourceAnalyzer.AnalyzeAsync(fixture.Root, new SourcePolicy(), TestContext.Current.CancellationToken);
        Assert.False(inventory.Complete);
        Assert.Contains(inventory.Diagnostics, message => message.StartsWith("error:", StringComparison.Ordinal));
        Assert.DoesNotContain(inventory.Nodes,
            node => node.Id.StartsWith("source-assembly:", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Creates package metadata against an in-memory signed dependency while the inventory receives only dependency
    ///     source.
    /// </summary>
    /// <param name="publicSign">The source project's public-sign option.</param>
    /// <returns>The uniquely owned fixture with no dependency output assembly.</returns>
    private static TemporaryRepository Fixture(bool publicSign)
    {
        var fixture = new TemporaryRepository();
        fixture.Write("src/Consumer/Consumer.csproj", Project("", "../../third_party/Dependency/Dependency.csproj"));
        fixture.Write("src/Consumer/Consumer.cs",
            "public static class Consumer { /// <summary>Uses the package-returned source type.</summary>\npublic static int Read(Fixture.Imported.ModelRoot model) => Fixture.Api.Echo(model).Read(); }");
        fixture.Write("third_party/Dependency/Dependency.csproj", Project(
            "<AssemblyName>Fixture.Dependency</AssemblyName><AssemblyVersion>1.2.3.4</AssemblyVersion><SignAssembly>true</SignAssembly>" +
            "<PublicSign>" + publicSign.ToString().ToLowerInvariant() +
            "</PublicSign><AssemblyOriginatorKeyFile>key.pub</AssemblyOriginatorKeyFile>"));
        fixture.Write("third_party/Dependency/ModelRoot.cs", ImportedSource);
        var key = typeof(CSharpCompilation).Assembly.GetName().GetPublicKey()!;
        File.WriteAllBytes(Path.Combine(fixture.Root, "third_party/Dependency/key.pub"), key);
        var references = RuntimeReferences();
        var dependency = CSharpCompilation.Create("Fixture.Dependency",
            [
                CSharpSyntaxTree.ParseText("[assembly: System.Reflection.AssemblyVersion(\"1.2.3.4\")]\n" +
                                           ImportedSource)
            ], references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary).WithCryptoPublicKey([.. key])
                .WithPublicSign(true));
        var api = CSharpCompilation.Create("Fixture.Api",
            [
                CSharpSyntaxTree.ParseText(
                    "namespace Fixture; public static class Api { public static Imported.ModelRoot Echo(Imported.ModelRoot value) => value; }")
            ],
            [.. references, dependency.ToMetadataReference()],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var apiPath = Path.Combine(fixture.Root, "packages/api/1.0.0/lib/net10.0/Fixture.Api.dll");
        Directory.CreateDirectory(Path.GetDirectoryName(apiPath)!);
        using (var output = File.Create(apiPath))
        {
            var result = api.Emit(output, options: new EmitOptions(true));
            Assert.True(result.Success, string.Join("\n", result.Diagnostics));
        }

        var assets = new JsonObject
        {
            ["packageFolders"] = new JsonObject { [Path.Combine(fixture.Root, "packages")] = new JsonObject() },
            ["targets"] = new JsonObject
            {
                ["net10.0"] = new JsonObject
                {
                    ["Fixture.Api/1.0.0"] = new JsonObject
                    {
                        ["type"] = "package",
                        ["compile"] = new JsonObject { ["lib/net10.0/Fixture.Api.dll"] = new JsonObject() }
                    },
                    ["Fixture.Dependency/1.0.0"] = new JsonObject { ["type"] = "project" }
                }
            },
            ["libraries"] = new JsonObject { ["Fixture.Api/1.0.0"] = new JsonObject { ["path"] = "api/1.0.0" } }
        };
        fixture.Write("src/Consumer/obj/project.assets.json", assets.ToJsonString());
        return fixture;
    }

    /// <summary>Loads only the executing framework for independent fixture API compilation.</summary>
    /// <returns>Framework metadata references, excluding the test/tool application closure.</returns>
    private static MetadataReference[] RuntimeReferences()
    {
        var runtime = Path.GetDirectoryName(typeof(object).Assembly.Location);
        return ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Where(path => Path.GetDirectoryName(path) == runtime)
            .Select(path => MetadataReference.CreateFromFile(path)).ToArray();
    }

    /// <summary>Reads the independent public key's stable assembly token.</summary>
    /// <returns>A lowercase CLR public-key token.</returns>
    private static string PublicKeyToken()
    {
        return Convert.ToHexStringLower(typeof(CSharpCompilation).Assembly.GetName().GetPublicKeyToken()!);
    }

    /// <summary>Names the sole imported source project without widening authored discovery.</summary>
    /// <returns>The explicit source-binding ownership policy.</returns>
    private static SourcePolicy Policy()
    {
        return new SourcePolicy { SemanticReferenceProjects = ["third_party/Dependency/Dependency.csproj"] };
    }

    /// <summary>Creates evaluation-only SDK project XML with optional identity and source dependency.</summary>
    /// <param name="properties">Fixture identity declarations.</param>
    /// <param name="reference">Optional repository-contained project reference.</param>
    /// <returns>Project XML that rejects build and restore targets.</returns>
    private static string Project(string properties, string? reference = null)
    {
        return $"""
                <Project Sdk="Microsoft.NET.Sdk">
                  <PropertyGroup><TargetFramework>net10.0</TargetFramework>{properties}</PropertyGroup>
                  <ItemGroup>{(reference is null ? "" : $"<ProjectReference Include=\"{reference}\" />")}</ItemGroup>
                  <Target Name="RejectInventoryBuild" BeforeTargets="Build;Restore"><Error Text="Inventory invoked Build or Restore." /></Target>
                </Project>
                """;
    }

    /// <summary>Captures every owned path/hash before inventory to reject hidden output generation.</summary>
    /// <param name="root">The uniquely owned fixture directory.</param>
    /// <returns>Deterministically ordered source and external metadata hashes.</returns>
    private static string[] Files(string root)
    {
        return Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
            .Order(StringComparer.Ordinal)
            .Select(path => Path.GetRelativePath(root, path) + ":" + ReportJson.HashFile(path)).ToArray();
    }
}
