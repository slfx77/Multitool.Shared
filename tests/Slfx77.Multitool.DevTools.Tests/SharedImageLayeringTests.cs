using Xunit;

namespace Slfx77.Multitool.DevTools.Tests;

/// <summary>Checks the repository's image policy against a bounded set of actual current reader sources.</summary>
public sealed class SharedImageLayeringTests
{
    private const string ImageDirectory = "src/Slfx77.Multitool.Media/Images/";
    private const string HeaderPath = ImageDirectory + "DdsHeaderReader.cs";

    /// <summary>The extracted header retains its format tier; omitting that exact entry exposes its real upward dependency.</summary>
    [Fact]
    public async Task ActualDdsHeaderDependenciesKeepTheirFormatClassification()
    {
        var root = FindRepositoryRoot();
        var policy = ReportJson.Read<LayeringPolicy>(Path.Combine(root,
            "src/Slfx77.Multitool.DevTools/policies/shared-layering.json"));
        using var repository = new TemporaryRepository();
        string[] sources =
        [
            HeaderPath, ImageDirectory + "DdsImageInfo.cs", ImageDirectory + "DdsPixelLayout.cs",
            ImageDirectory + "DdsImageFormatIds.cs", ImageDirectory + "DdsStreamReader.cs",
            "src/Slfx77.Multitool.Core/Models/SceneAlphaMeaning.cs",
            "src/Slfx77.Multitool.Core/Models/SceneColorSpace.cs"
        ];
        foreach (var source in sources)
        {
            repository.Write(source, await File.ReadAllTextAsync(Path.Combine(root, source),
                TestContext.Current.CancellationToken));
        }

        repository.Write("src/Fixture/Fixture.csproj", """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net10.0</TargetFramework>
                <ImplicitUsings>enable</ImplicitUsings>
                <Nullable>enable</Nullable>
              </PropertyGroup>
              <ItemGroup>
                <Compile Include="../Slfx77.Multitool.Media/Images/*.cs" />
                <Compile Include="../Slfx77.Multitool.Core/Models/*.cs" />
              </ItemGroup>
            </Project>
            """);
        repository.Write("src/Fixture/obj/project.assets.json",
            """{ "packageFolders": {}, "targets": { "net10.0": {} }, "libraries": {} }""");
        var inventory = await SourceAnalyzer.AnalyzeAsync(repository.Root,
            new SourcePolicy { SourceRoots = ["src"] }, TestContext.Current.CancellationToken);
        Assert.True(inventory.Complete, string.Join("\n", inventory.Diagnostics));

        var report = LayeringChecks.Check(inventory, policy);
        Assert.Empty(report.Issues);
        Assert.Empty(report.UnclassifiedFiles);
        Assert.Empty(report.Violations);
        Assert.Empty(report.AllowancesApplied);
        Assert.Equal("format", Assert.Single(report.Files, file => file.File == HeaderPath).Layer);
        Assert.True(report.EdgeCensus["dependenciesJudged"] > 0);

        var missingHeaderPolicy = policy with
        {
            Layers = policy.Layers.Select(layer => layer with
            {
                Paths = layer.Paths.Where(path => path != HeaderPath).ToArray()
            }).ToArray()
        };
        var missingHeader = LayeringChecks.Check(inventory, missingHeaderPolicy);
        Assert.Contains(missingHeader.Violations, violation =>
            violation.FromFile == HeaderPath && violation.ToFile == ImageDirectory + "DdsPixelLayout.cs" &&
            violation.EdgeKind == "call" && violation.Rule == "layer-order");
    }

    private static string FindRepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null;
             directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName,
                    "src/Slfx77.Multitool.DevTools/policies/shared-layering.json")))
            {
                return directory.FullName;
            }
        }

        throw new DirectoryNotFoundException("This source-policy test requires the Shared checkout containing its test output.");
    }
}
