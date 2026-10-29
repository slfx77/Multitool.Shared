using Xunit;

namespace Slfx77.Multitool.DevTools.Tests;

/// <summary>Checks bounded same-runtime Windows source binding through actual read-only project evaluation.</summary>
public sealed class WindowsProjectReferenceTests
{
    private const string Caller = "net10.0-windows10.0.26100.0";

    /// <summary>A higher Windows API caller selects its closest compatible current Windows source before portable source.</summary>
    /// <param name="frameworks">The library's actual declared target frameworks.</param>
    /// <param name="expected">The unique highest compatible Windows API framework.</param>
    [Theory]
    [InlineData("net10.0-windows10.0.19041.0", "net10.0-windows10.0.19041.0")]
    [InlineData("net10.0;net10.0-windows10.0.19041.0;net10.0-windows10.0.22621.0", "net10.0-windows10.0.22621.0")]
    public async Task HigherWindowsCallerSelectsHighestCompatibleSource(string frameworks, string expected)
    {
        var inventory = await AnalyzeAsync(Caller, frameworks);
        AssertResolved(inventory, Caller, expected);
    }

    /// <summary>An explicit portable target remains exact even when compatible Windows source is available.</summary>
    [Fact]
    public async Task ExplicitFrameworkOverrideStillWins()
    {
        var inventory = await AnalyzeAsync(Caller,
            "net10.0;net10.0-windows10.0.22621.0", "SetTargetFramework=\"TargetFramework=net10.0\"");
        AssertResolved(inventory, Caller, "net10.0");
    }

    /// <summary>A known incompatible Windows API or CsWinRT revision permits the unchanged same-runtime portable fallback.</summary>
    /// <param name="caller">The actual Windows target, including its projection revision.</param>
    /// <param name="library">The known incompatible Windows target supplied beside portable source.</param>
    [Theory]
    [InlineData("net10.0-windows10.0.19041.0", "net10.0-windows10.0.26100.0")]
    [InlineData("net10.0-windows10.0.26100.0", "net10.0-windows10.0.19041.1")]
    [InlineData("net10.0-windows10.0.26100.1", "net10.0-windows10.0.19041.0")]
    public async Task IncompatibleWindowsTargetFallsBackToPortable(string caller, string library)
    {
        var inventory = await AnalyzeAsync(caller, "net10.0;" + library);
        AssertResolved(inventory, caller, "net10.0");
    }

    /// <summary>Windows negotiation does not infer lower runtime versions or bind a Windows library across platform families.</summary>
    /// <param name="caller">The calling framework.</param>
    /// <param name="library">The unsupported source framework.</param>
    [Theory]
    [InlineData(Caller, "net9.0-windows10.0.19041.0")]
    [InlineData("net10.0", "net10.0-windows10.0.19041.0")]
    [InlineData("net10.0-browser", "net10.0-windows10.0.19041.0")]
    public async Task UnsupportedRuntimeOrPlatformRemainsUnresolved(string caller, string library)
    {
        var inventory = await AnalyzeAsync(caller, library);
        AssertUnresolved(inventory, caller);
    }

    /// <summary>
    ///     Missing caller and malformed candidate metadata cannot hide a potentially preferred Windows target behind
    ///     portable source.
    /// </summary>
    /// <param name="missingCaller">Clears the caller's evaluated API version instead of corrupting one library candidate.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UnknownPlatformMetadataDoesNotChoosePortableSource(bool missingCaller)
    {
        // Plain MSBuild projects return raw metadata without SDK numeric conditions rejecting it
        // first. The public analyzer still performs actual evaluation and source-reference linking.
        var candidateProperties = missingCaller
            ? ""
            : """
              <PropertyGroup Condition="'$(TargetFramework)' == 'net10.0-windows10.0.22621.0'">
                <TargetPlatformVersion>not-a-version</TargetPlatformVersion>
              </PropertyGroup>
              """;
        var callerProperties = missingCaller
            ? "<PropertyGroup><TargetPlatformVersion></TargetPlatformVersion></PropertyGroup>"
            : "";
        var inventory = await AnalyzeAsync(Caller,
            "net10.0;net10.0-windows10.0.19041.0;net10.0-windows10.0.22621.0",
            libraryProperties: candidateProperties, callerProperties: callerProperties, rawMetadata: true);
        AssertUnresolved(inventory, Caller);
    }

    /// <summary>Equivalent implicit and explicit Windows API targets are ambiguous rather than resolved by enumeration order.</summary>
    [Fact]
    public async Task TiedWindowsTargetsDoNotFallBackToPortableSource()
    {
        var inventory = await AnalyzeAsync(Caller, "net10.0;net10.0-windows;net10.0-windows7.0");
        AssertUnresolved(inventory, Caller);
    }

    /// <summary>The evaluated API version governs compatibility even when a TFM's written suffix suggests an older API.</summary>
    [Fact]
    public async Task EvaluatedPlatformVersionIsNotGuessedFromFrameworkText()
    {
        var inventory = await AnalyzeAsync("net10.0-windows10.0.22621.0",
            "net10.0;net10.0-windows10.0.19041.0", libraryProperties: """
                                                                      <PropertyGroup Condition="'$(TargetFramework)' == 'net10.0-windows10.0.19041.0'">
                                                                        <TargetPlatformVersion>10.0.26100.0</TargetPlatformVersion>
                                                                      </PropertyGroup>
                                                                      """);
        AssertResolved(inventory, "net10.0-windows10.0.22621.0", "net10.0");
    }

    /// <summary>Exact framework text still obeys evaluated API and projection revision compatibility before fallback.</summary>
    /// <param name="caller">The written target shared by the caller and the overridden exact library candidate.</param>
    /// <param name="evaluatedPlatform">The exact candidate's known incompatible evaluated API version.</param>
    /// <param name="otherWindows">Optional additional compatible Windows source beside portable source.</param>
    /// <param name="expected">The compatible current source selected instead of the exact-text candidate.</param>
    [Theory]
    [InlineData("net10.0-windows10.0.19041.0", "10.0.26100.0", "", "net10.0")]
    [InlineData(Caller, "10.0.19041.1", "", "net10.0")]
    [InlineData("net10.0-windows10.0.22621.0", "10.0.26100.0", ";net10.0-windows10.0.19041.0",
        "net10.0-windows10.0.19041.0")]
    public async Task IncompatibleEvaluatedExactWindowsTargetUsesCompatibleFallback(string caller,
        string evaluatedPlatform, string otherWindows, string expected)
    {
        var inventory = await AnalyzeAsync(caller, "net10.0;" + caller + otherWindows, libraryProperties: $"""
             <PropertyGroup Condition="'$(TargetFramework)' == '{caller}'">
               <TargetPlatformVersion>{evaluatedPlatform}</TargetPlatformVersion>
             </PropertyGroup>
             """);
        AssertResolved(inventory, caller, expected);
    }

    /// <summary>Exact Windows text cannot replace missing or malformed evaluated metadata with a guessed API.</summary>
    /// <param name="platform">The missing or malformed evaluated platform version.</param>
    /// <param name="callerMetadata">Overrides the caller instead of the exact library candidate.</param>
    [Theory]
    [InlineData("", false)]
    [InlineData("not-a-version", false)]
    [InlineData("", true)]
    public async Task UnknownEvaluatedExactWindowsMetadataRemainsUnresolved(string platform, bool callerMetadata)
    {
        var properties = $"""
                          <PropertyGroup Condition="'$(TargetFramework)' == '{Caller}'">
                            <TargetPlatformVersion>{platform}</TargetPlatformVersion>
                          </PropertyGroup>
                          """;
        var inventory = await AnalyzeAsync(Caller, "net10.0;" + Caller,
            libraryProperties: callerMetadata ? "" : properties,
            callerProperties: callerMetadata ? properties : "", rawMetadata: true);
        AssertUnresolved(inventory, Caller);
    }

    /// <summary>An explicit Windows target cannot be replaced by portable source when its evaluated API is incompatible.</summary>
    [Fact]
    public async Task ExplicitIncompatibleEvaluatedExactWindowsTargetRemainsUnresolved()
    {
        const string caller = "net10.0-windows10.0.19041.0";
        var inventory = await AnalyzeAsync(caller, "net10.0;" + caller,
            "SetTargetFramework=\"TargetFramework=net10.0-windows10.0.19041.0\"",
            """
            <PropertyGroup Condition="'$(TargetFramework)' == 'net10.0-windows10.0.19041.0'">
              <TargetPlatformVersion>10.0.26100.0</TargetPlatformVersion>
            </PropertyGroup>
            """);
        AssertUnresolved(inventory, caller);
    }

    /// <summary>Missing evaluated platform identity cannot turn the Windows caller's exact target into portable source.</summary>
    [Fact]
    public async Task MissingExactWindowsPlatformIdentifierRemainsUnresolved()
    {
        var inventory = await AnalyzeAsync(Caller, "net10.0;" + Caller, libraryProperties: $"""
             <PropertyGroup Condition="'$(TargetFramework)' == '{Caller}'">
               <TargetPlatformIdentifier></TargetPlatformIdentifier>
             </PropertyGroup>
             """, rawMetadata: true);
        AssertUnresolved(inventory, Caller);
    }

    /// <summary>Creates two tiny source projects, analyzes their real evaluated metadata and requires unchanged fixture bytes.</summary>
    /// <param name="caller">The calling project's single target framework.</param>
    /// <param name="library">The referenced project's semicolon-delimited framework list.</param>
    /// <param name="referenceMetadata">Optional exact project-reference override.</param>
    /// <param name="libraryProperties">Optional adversarial final evaluated library metadata.</param>
    /// <param name="callerProperties">Optional adversarial final evaluated caller metadata.</param>
    /// <param name="rawMetadata">Uses plain MSBuild XML for unknown metadata that SDK evaluation would reject first.</param>
    /// <returns>The source graph after the owned temporary repository has been retired.</returns>
    private static async Task<SourceInventory> AnalyzeAsync(string caller, string library,
        string referenceMetadata = "", string libraryProperties = "", string callerProperties = "",
        bool rawMetadata = false)
    {
        using var fixture = new TemporaryRepository();
        fixture.Write("src/Library/Library.csproj", rawMetadata
            ? MetadataProject(library, finalProperties: libraryProperties)
            : Project(library, finalProperties: libraryProperties));
        fixture.Write("src/Library/Library.cs",
            "namespace Fixture; public static class LibraryApi { public static int Read() => 42; }");
        var reference = $"<ProjectReference Include=\"../Library/Library.csproj\" {referenceMetadata} />";
        fixture.Write("src/Consumer/Consumer.csproj", rawMetadata
            ? MetadataProject(caller, reference, callerProperties)
            : Project(caller, reference, callerProperties));
        fixture.Write("src/Consumer/Consumer.cs",
            "namespace Fixture; public static class Consumer { public static int Read() => LibraryApi.Read(); }");
        var before = Files(fixture.Root);
        var inventory = await SourceAnalyzer.AnalyzeAsync(fixture.Root, new SourcePolicy(),
            TestContext.Current.CancellationToken);
        Assert.True(inventory.Complete, string.Join("\n", inventory.Diagnostics));
        Assert.Equal(before, Files(fixture.Root));
        Assert.DoesNotContain(Directory.EnumerateDirectories(fixture.Root, "*", SearchOption.AllDirectories),
            directory => Path.GetFileName(directory) is "bin" or "obj");
        return inventory;
    }

    /// <summary>Requires the selected project edge and actual source-level call target to identify the same framework.</summary>
    /// <param name="inventory">The real evaluated source graph.</param>
    /// <param name="caller">The actual calling framework.</param>
    /// <param name="expected">The expected source target framework.</param>
    private static void AssertResolved(SourceInventory inventory, string caller, string expected)
    {
        var owner = "project:src/Consumer/Consumer.csproj@" + caller;
        var target = "project:src/Library/Library.csproj@" + expected;
        Assert.Contains(inventory.Edges, edge => edge.From == owner && edge.Kind == "project-reference"
                                                                    && edge.Resolution == "declared" &&
                                                                    edge.To ==
                                                                    "project-file:src/Library/Library.csproj");
        var reference = Assert.Single(inventory.Edges, edge => edge.From == owner && edge.Kind == "project-reference"
            && edge.Resolution != "declared");
        Assert.Equal("resolved-from-source", reference.Resolution);
        Assert.Equal(target, reference.To);
        Assert.Contains(inventory.Edges, edge => edge.From == owner + "::M:Fixture.Consumer.Read"
                                                 && edge.To == target + "::M:Fixture.LibraryApi.Read" &&
                                                 edge.Kind == "call" && edge.Resolution == "resolved");
    }

    /// <summary>Requires an explicit unresolved project edge and forbids a silently chosen source target.</summary>
    /// <param name="inventory">The real evaluated source graph.</param>
    /// <param name="caller">The calling framework whose metadata cannot establish one supported target.</param>
    private static void AssertUnresolved(SourceInventory inventory, string caller)
    {
        var owner = "project:src/Consumer/Consumer.csproj@" + caller;
        Assert.Contains(inventory.Edges, edge => edge.From == owner && edge.Kind == "project-reference"
                                                                    && edge.Resolution == "declared" &&
                                                                    edge.To ==
                                                                    "project-file:src/Library/Library.csproj");
        var reference = Assert.Single(inventory.Edges, edge => edge.From == owner && edge.Kind == "project-reference"
            && edge.Resolution != "declared");
        Assert.Equal("unresolved", reference.Resolution);
        Assert.NotNull(reference.Detail);
        Assert.Contains("Unknown or ambiguous framework negotiation", reference.Detail, StringComparison.Ordinal);
        Assert.DoesNotContain(inventory.Edges, edge => edge.From == owner + "::M:Fixture.Consumer.Read"
                                                       && edge.Kind == "call" && edge.Resolution == "resolved");
    }

    /// <summary>Authors evaluation-only SDK XML with optional final metadata overrides after all SDK imports.</summary>
    /// <param name="frameworks">One target or a semicolon-delimited target list.</param>
    /// <param name="reference">Optional source-reference item XML.</param>
    /// <param name="finalProperties">Synthetic properties returned verbatim by read-only evaluation.</param>
    /// <returns>Project text whose Build and Restore targets reject accidental invocation.</returns>
    private static string Project(string frameworks, string reference = "", string finalProperties = "")
    {
        var property = frameworks.Contains(';') ? "TargetFrameworks" : "TargetFramework";
        return $"""
                <Project>
                  <Import Project="Sdk.props" Sdk="Microsoft.NET.Sdk" />
                  <PropertyGroup>
                    <{property}>{frameworks}</{property}>
                    <ImplicitUsings>enable</ImplicitUsings>
                    <EnableWindowsTargeting>true</EnableWindowsTargeting>
                  </PropertyGroup>
                  <ItemGroup>{reference}</ItemGroup>
                  <Import Project="Sdk.targets" Sdk="Microsoft.NET.Sdk" />
                  {finalProperties}
                  <Target Name="RejectInventoryBuild" BeforeTargets="Build;Restore">
                    <Error Text="Inventory invoked Build or Restore." />
                  </Target>
                </Project>
                """;
    }

    /// <summary>Provides explicit synthetic .NET 10 metadata through real MSBuild without importing SDK validation.</summary>
    /// <param name="frameworks">The known fixture targets whose raw metadata will be evaluated.</param>
    /// <param name="reference">Optional source-reference item XML.</param>
    /// <param name="finalProperties">Overrides one raw platform value after the valid fixture defaults.</param>
    /// <returns>Evaluation-only XML with explicit source items and failing Build and Restore targets.</returns>
    private static string MetadataProject(string frameworks, string reference = "", string finalProperties = "")
    {
        var property = frameworks.Contains(';') ? "TargetFrameworks" : "TargetFramework";
        return $"""
                <Project>
                  <PropertyGroup>
                    <{property}>{frameworks}</{property}>
                    <TargetFrameworkIdentifier>.NETCoreApp</TargetFrameworkIdentifier>
                    <TargetFrameworkVersion>v10.0</TargetFrameworkVersion>
                    <AssemblyName>$(MSBuildProjectName)</AssemblyName>
                    <OutputType>Library</OutputType>
                  </PropertyGroup>
                  <PropertyGroup Condition="'$(TargetFramework)' == 'net10.0-windows10.0.19041.0'">
                    <TargetPlatformIdentifier>Windows</TargetPlatformIdentifier>
                    <TargetPlatformVersion>10.0.19041.0</TargetPlatformVersion>
                  </PropertyGroup>
                  <PropertyGroup Condition="'$(TargetFramework)' == 'net10.0-windows10.0.22621.0'">
                    <TargetPlatformIdentifier>Windows</TargetPlatformIdentifier>
                    <TargetPlatformVersion>10.0.22621.0</TargetPlatformVersion>
                  </PropertyGroup>
                  <PropertyGroup Condition="'$(TargetFramework)' == 'net10.0-windows10.0.26100.0'">
                    <TargetPlatformIdentifier>Windows</TargetPlatformIdentifier>
                    <TargetPlatformVersion>10.0.26100.0</TargetPlatformVersion>
                  </PropertyGroup>
                  {finalProperties}
                  <ItemGroup><Compile Include="*.cs" />{reference}</ItemGroup>
                  <Target Name="Build"><Error Text="Inventory invoked Build." /></Target>
                  <Target Name="Restore"><Error Text="Inventory invoked Restore." /></Target>
                </Project>
                """;
    }

    /// <summary>Captures every tiny fixture file's identity and content hash without invoking build tooling.</summary>
    /// <param name="root">The uniquely owned fixture directory.</param>
    /// <returns>Sorted path/hash pairs suitable for an unchanged-source assertion.</returns>
    private static string[] Files(string root)
    {
        return Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal)
            .Select(path => Path.GetRelativePath(root, path) + ":" + ReportJson.HashFile(path)).ToArray();
    }
}
