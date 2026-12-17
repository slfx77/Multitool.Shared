// SPDX-License-Identifier: 0BSD

using Xunit;

namespace Slfx77.Multitool.DevTools.Tests;

/// <summary>Requires complete single-target reuse while preserving framework-specific evaluation-only inputs.</summary>
public sealed class MsBuildReaderTests
{
    /// <summary>The initial single-target result owns all conditional inputs without a redundant global framework pin.</summary>
    /// <returns>Completion after the real evaluation pipeline preserves inputs and produces no build outputs.</returns>
    [Fact]
    public async Task SingleTargetReusesItsCompleteInitialEvaluation()
    {
        using var fixture = new TemporaryRepository();
        fixture.Write("src/Consumer/Consumer.csproj", """
                                                      <Project Sdk="Microsoft.NET.Sdk">
                                                        <!-- The first query declares its own exact target below; a second globally pinned query is a regression. -->
                                                        <Import Project="UnexpectedFrameworkPin.props" Condition="'$(TargetFramework)' != ''" />
                                                        <PropertyGroup>
                                                          <TargetFramework>net10.0</TargetFramework>
                                                          <EnableDefaultCompileItems>false</EnableDefaultCompileItems>
                                                        </PropertyGroup>
                                                        <PropertyGroup Condition="'$(TargetFramework)' == 'net10.0'">
                                                          <DefineConstants>SELECTED_SINGLE_TARGET</DefineConstants>
                                                        </PropertyGroup>
                                                        <ItemGroup Condition="'$(TargetFramework)' == 'net10.0'">
                                                          <Compile Include="Selected.cs" />
                                                          <ProjectReference Include="../Selected/Selected.csproj" ReferenceOutputAssembly="false" />
                                                          <PackageVersion Include="Fixture.Selected" Version="1.2.3" />
                                                          <PackageReference Include="Fixture.Selected" />
                                                        </ItemGroup>
                                                        <ItemGroup Condition="'$(TargetFramework)' != 'net10.0'">
                                                          <Compile Include="Unselected.cs" />
                                                          <ProjectReference Include="../Unselected/Unselected.csproj" ReferenceOutputAssembly="false" />
                                                        </ItemGroup>
                                                        <Target Name="RejectBuildAndRestore" BeforeTargets="Build;Restore">
                                                          <Error Text="Evaluation fixtures must not build or restore." />
                                                        </Target>
                                                      </Project>
                                                      """);
        fixture.Write("src/Consumer/Selected.cs", """
                                                  namespace Fixture;
                                                  public static class Selected
                                                  {
                                                  #if SELECTED_SINGLE_TARGET
                                                      public static int Read() => 10;
                                                  #else
                                                      public static int WrongConstants() => 0;
                                                  #endif
                                                  }
                                                  """);
        fixture.Write("src/Consumer/Unselected.cs",
            "namespace Fixture; public static class Unselected { public static int Read() => 0; }");
        var before = Files(fixture.Root);

        var inventory = await SourceAnalyzer.AnalyzeAsync(fixture.Root, new SourcePolicy(),
            TestContext.Current.CancellationToken);

        Assert.True(inventory.Complete, string.Join("\n", inventory.Diagnostics));
        var project = Assert.Single(inventory.Projects);
        Assert.Equal("net10.0", project.Framework);
        Assert.Equal(1, project.SourceFiles);
        var method = Assert.Single(inventory.Methods);
        Assert.Equal("src/Consumer/Selected.cs", method.File);
        Assert.Equal(project.Id + "::M:Fixture.Selected.Read", method.Id);
        Assert.Contains(inventory.Edges, edge => edge.From == project.Id && edge.Kind == "project-reference"
                                                                         && edge.To ==
                                                                         "project-file:src/Selected/Selected.csproj");
        Assert.DoesNotContain(inventory.Edges, edge => edge.From == project.Id && edge.Kind == "project-reference"
                                                                               && edge.To ==
                                                                               "project-file:src/Unselected/Unselected.csproj");
        Assert.Contains(inventory.Edges, edge => edge.From == project.Id && edge.Kind == "package-reference"
                                                                         && edge.To ==
                                                                         "package-declaration:Fixture.Selected/1.2.3");
        Assert.Equal(before, Files(fixture.Root));
    }

    /// <summary>An outer TargetFrameworks result must not stand in for any framework-specific Compile/reference set.</summary>
    /// <param name="frameworks">One-entry or multi-entry framework list requiring inner evaluation.</param>
    /// <returns>Completion after each declared target keeps only its own source and reference metadata.</returns>
    [Theory]
    [InlineData("net9.0;net10.0")]
    [InlineData("net10.0")]
    public async Task FrameworkListsRetainTheirConditionalInnerEvaluations(string frameworks)
    {
        using var fixture = new TemporaryRepository();
        fixture.Write("src/Consumer/Consumer.csproj", $$"""
                                                        <Project Sdk="Microsoft.NET.Sdk">
                                                          <PropertyGroup>
                                                            <TargetFrameworks>{{frameworks}}</TargetFrameworks>
                                                            <EnableDefaultCompileItems>false</EnableDefaultCompileItems>
                                                          </PropertyGroup>
                                                          <PropertyGroup Condition="'$(TargetFramework)' == 'net9.0'">
                                                            <DefineConstants>SELECTED_NET9</DefineConstants>
                                                          </PropertyGroup>
                                                          <PropertyGroup Condition="'$(TargetFramework)' == 'net10.0'">
                                                            <DefineConstants>SELECTED_NET10</DefineConstants>
                                                          </PropertyGroup>
                                                          <ItemGroup Condition="'$(TargetFramework)' == 'net9.0'">
                                                            <Compile Include="Net9.cs" />
                                                            <ProjectReference Include="../Net9/Net9.csproj" ReferenceOutputAssembly="false" />
                                                          </ItemGroup>
                                                          <ItemGroup Condition="'$(TargetFramework)' == 'net10.0'">
                                                            <Compile Include="Net10.cs" />
                                                            <ProjectReference Include="../Net10/Net10.csproj" ReferenceOutputAssembly="false" />
                                                          </ItemGroup>
                                                          <Target Name="RejectBuildAndRestore" BeforeTargets="Build;Restore">
                                                            <Error Text="Evaluation fixtures must not build or restore." />
                                                          </Target>
                                                        </Project>
                                                        """);
        fixture.Write("src/Consumer/Net9.cs", """
                                              namespace Fixture;
                                              public static class Net9
                                              {
                                              #if SELECTED_NET9
                                                  public static int Read() => 9;
                                              #else
                                                  public static int WrongConstants() => 0;
                                              #endif
                                              }
                                              """);
        fixture.Write("src/Consumer/Net10.cs", """
                                               namespace Fixture;
                                               public static class Net10
                                               {
                                               #if SELECTED_NET10
                                                   public static int Read() => 10;
                                               #else
                                                   public static int WrongConstants() => 0;
                                               #endif
                                               }
                                               """);
        var before = Files(fixture.Root);

        var inventory = await SourceAnalyzer.AnalyzeAsync(fixture.Root, new SourcePolicy(),
            TestContext.Current.CancellationToken);

        Assert.True(inventory.Complete, string.Join("\n", inventory.Diagnostics));
        var expected = frameworks.Split(';');
        Assert.Equal(expected.Length, inventory.Projects.Count);
        Assert.Equal(expected.Length, inventory.Methods.Count);
        foreach (var framework in expected)
        {
            var project = Assert.Single(inventory.Projects, candidate => candidate.Framework == framework);
            Assert.Equal(1, project.SourceFiles);
            var stem = framework == "net9.0" ? "Net9" : "Net10";
            var method = Assert.Single(inventory.Methods,
                candidate => candidate.Project == project.Path && candidate.Framework == project.Framework);
            Assert.Equal("src/Consumer/" + stem + ".cs", method.File);
            Assert.Equal(project.Id + "::M:Fixture." + stem + ".Read", method.Id);
            var references = inventory.Edges
                .Where(edge => edge.From == project.Id && edge.Kind == "project-reference").ToArray();
            Assert.Equal(2, references.Length);
            Assert.All(references,
                reference => Assert.Equal("project-file:src/" + stem + "/" + stem + ".csproj", reference.To));
            Assert.Single(references, reference => reference.Resolution == "declared");
            Assert.Single(references, reference => reference.Resolution == "excluded-from-compilation");
        }

        Assert.Equal(before, Files(fixture.Root));
    }

    /// <summary>Records exact fixture paths and bytes so read-only evaluation cannot silently create outputs.</summary>
    /// <param name="root">The existing test-owned temporary repository.</param>
    /// <returns>Sorted source file identities and SHA-256 values.</returns>
    private static string[] Files(string root)
    {
        return Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
            .Order(StringComparer.Ordinal)
            .Select(path => Path.GetRelativePath(root, path) + ":" + ReportJson.HashFile(path)).ToArray();
    }
}
