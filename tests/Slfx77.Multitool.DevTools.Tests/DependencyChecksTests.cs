using Xunit;

namespace Slfx77.Multitool.DevTools.Tests;

/// <summary>Exercises conditional central-management declarations and atomic dependency synchronization.</summary>
public sealed class DependencyChecksTests
{
    /// <summary>Rejects declarations whose value can depend on configuration or which MSBuild does not treat as properties.</summary>
    [Theory]
    [InlineData(
        "<PropertyGroup Condition=\"'$(Configuration)' == 'Release'\"><ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally></PropertyGroup>")]
    [InlineData(
        "<PropertyGroup><ManagePackageVersionsCentrally Condition=\"'$(Configuration)' == 'Release'\">true</ManagePackageVersionsCentrally></PropertyGroup>")]
    [InlineData(
        "<PropertyGroup><ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally><ManagePackageVersionsCentrally>false</ManagePackageVersionsCentrally></PropertyGroup>")]
    [InlineData("<ItemGroup><ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally></ItemGroup>")]
    [InlineData(
        "<Choose><When Condition=\"'$(Configuration)' == 'Release'\"><PropertyGroup><ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally></PropertyGroup></When></Choose>")]
    public void AmbiguousCentralDeclarationsRemainUnchanged(string declaration)
    {
        using var fixture = new TemporaryRepository();
        fixture.Write("Directory.Packages.props", "<Project>" + declaration +
                                                  "<ItemGroup><PackageVersion Include=\"Owned\" Version=\"2.0.0\" /></ItemGroup></Project>");
        var path = Path.Combine(fixture.Root, "Directory.Packages.props");
        var before = File.ReadAllBytes(path);
        var policy = Policy();
        Assert.Contains(DependencyChecks.Check(fixture.Root, policy),
            issue => issue.Contains("ManagePackageVersionsCentrally", StringComparison.Ordinal));
        Assert.Throws<InvalidDataException>(() => DependencyChecks.Sync(fixture.Root, policy));
        Assert.Equal(before, File.ReadAllBytes(path));
    }

    /// <summary>Refuses to add a missing policy entry inside a labeled conditional group without rewriting the file.</summary>
    [Fact]
    public void MissingPackageIsNotAddedInsideConditionalPolicyGroup()
    {
        using var fixture = new TemporaryRepository();
        fixture.Write("Directory.Packages.props", """
                                                  <Project>
                                                    <PropertyGroup><ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally></PropertyGroup>
                                                    <ItemGroup Label="Multitool dependency policy" Condition="'$(Configuration)' == 'Release'">
                                                      <PackageVersion Include="Other" Version="1.0.0" />
                                                    </ItemGroup>
                                                  </Project>
                                                  """);
        var path = Path.Combine(fixture.Root, "Directory.Packages.props");
        var before = File.ReadAllBytes(path);
        Assert.Throws<InvalidDataException>(() => DependencyChecks.Sync(fixture.Root, Policy()));
        Assert.Equal(before, File.ReadAllBytes(path));
    }

    /// <summary>Creates unconditional central management when the file has none and retains unrelated settings.</summary>
    [Fact]
    public void MissingCentralDeclarationCanBeCreated()
    {
        using var fixture = new TemporaryRepository();
        fixture.Write("Directory.Packages.props",
            "<Project><PropertyGroup><Unrelated>keep</Unrelated></PropertyGroup></Project>");
        var policy = Policy();
        DependencyChecks.Sync(fixture.Root, policy);
        Assert.Empty(DependencyChecks.Check(fixture.Root, policy));
        Assert.Contains("<Unrelated>keep</Unrelated>",
            File.ReadAllText(Path.Combine(fixture.Root, "Directory.Packages.props")), StringComparison.Ordinal);
    }

    /// <summary>Builds a fresh exact package policy so tests do not share mutable package dictionaries.</summary>
    private static DependencyPolicy Policy()
    {
        return new DependencyPolicy
        {
            Version = "2026.09.09", Packages = new Dictionary<string, string> { ["Owned"] = "2.0.0" }
        };
    }
}
