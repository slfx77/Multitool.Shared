// SPDX-License-Identifier: 0BSD

using Xunit;

namespace Slfx77.Multitool.DevTools.Tests;

/// <summary>
///     Requires authored delegates to own type dependencies without fabricating implementation methods or runtime
///     targets.
/// </summary>
public sealed class DelegateTypeGraphTests
{
    private const string Owner = "project:src/Fixture/Fixture.csproj@net10.0";

    private const string Project = """
                                   <Project Sdk="Microsoft.NET.Sdk">
                                     <PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup>
                                     <Target Name="RejectBuildAndRestore" BeforeTargets="Build;Restore">
                                       <Error Text="Delegate graph fixtures must not build or restore." />
                                     </Target>
                                   </Project>
                                   """;

    /// <summary>
    ///     A namespace delegate owns its exact source signature while invocation retains the existing runtime-dispatch
    ///     edge.
    /// </summary>
    /// <returns>Completion after source-owned identities, original bytes and generated-method absence are verified.</returns>
    [Fact]
    public async Task NamespaceDelegateOwnsSignatureAndPreservesRuntimeDispatch()
    {
        using var fixture = new TemporaryRepository();
        const string source = """
                              namespace Fixture;
                              public sealed class Input { }
                              public sealed class Output { }
                              public delegate Output Callback(Input value);
                              public static class Consumer
                              {
                                  /// <summary>Invokes the supplied callback without selecting a runtime implementation.</summary>
                                  public static Output Run(Callback callback, Input value) => callback(value);
                              }
                              """;
        WriteFixture(fixture, source);

        var inventory = await Analyze(fixture, source);

        const string callback = Owner + "::type:Fixture.Callback";
        Assert.Contains(inventory.Nodes,
            node => node.Id == callback && node.Kind == "type" && node.Label == "Fixture.Callback");
        Assert.Contains(inventory.Edges, edge => edge.From == Owner && edge.To == callback
                                                                    && edge.Kind == "contains-type" &&
                                                                    edge.Detail == "src/Fixture/Source.cs");
        Assert.Contains(inventory.Edges, edge => edge.From == callback && edge.To == Owner + "::type:Fixture.Input"
                                                                       && edge.Kind == "type-signature" &&
                                                                       edge.Resolution == "resolved");
        Assert.Contains(inventory.Edges, edge => edge.From == callback && edge.To == Owner + "::type:Fixture.Output"
                                                                       && edge.Kind == "type-signature" &&
                                                                       edge.Resolution == "resolved");
        var caller = Assert.Single(inventory.Methods);
        Assert.Contains(inventory.Edges, edge => edge.From == caller.Id && edge.Kind == "call"
                                                                        && edge.Resolution ==
                                                                        "delegate-runtime-dispatch"
                                                                        && edge.To.Contains("Fixture.Callback.Invoke",
                                                                            StringComparison.Ordinal));
        Assert.DoesNotContain(inventory.Methods,
            method => method.Id.Contains("Fixture.Callback.", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Generic nested delegate return, argument and constraint types belong to the delegate rather than its
    ///     containing class.
    /// </summary>
    /// <returns>Completion after declared dependency ownership is verified without generated authored callables.</returns>
    [Fact]
    public async Task NestedGenericDelegateOwnsConstraintsWithoutContaminatingParent()
    {
        using var fixture = new TemporaryRepository();
        const string source = """
                              namespace Fixture.Signatures
                              {
                                  public sealed class Input { }
                                  public sealed class Output { }
                                  public class Constraint { }
                              }
                              namespace Fixture
                              {
                                  public class Host
                                  {
                                      public delegate Signatures.Output Nested<T>(
                                          System.Collections.Generic.List<Signatures.Input> values, T value)
                                          where T : Signatures.Constraint;
                                  }
                              }
                              """;
        WriteFixture(fixture, source);

        var inventory = await Analyze(fixture, source);

        const string nested = Owner + "::type:Fixture.Host.Nested<T>";
        const string host = Owner + "::type:Fixture.Host";
        Assert.Contains(inventory.Nodes, node => node.Id == nested && node.Kind == "type");
        Assert.Contains(inventory.Edges, edge => edge.From == Owner && edge.To == nested
                                                                    && edge.Kind == "contains-type" &&
                                                                    edge.Detail == "src/Fixture/Source.cs");
        foreach (var type in new[] { "Input", "Output", "Constraint" })
        {
            var target = Owner + "::type:Fixture.Signatures." + type;
            Assert.Contains(inventory.Edges, edge => edge.From == nested && edge.To == target
                                                                         && edge.Kind == "type-signature" &&
                                                                         edge.Resolution == "resolved");
            Assert.DoesNotContain(inventory.Edges, edge => edge.From == host && edge.To == target
                                                                             && edge.Kind == "type-signature");
        }

        Assert.DoesNotContain(inventory.Edges, edge => edge.From == nested && edge.Resolution == "unresolved");
        Assert.Empty(inventory.Methods);
    }

    /// <summary>
    ///     Missing delegate signature types remain explicit unresolved dependencies instead of vanishing with their
    ///     owner.
    /// </summary>
    /// <returns>Completion after both original unknown types and absence of invented implementation bodies are verified.</returns>
    [Fact]
    public async Task MissingDelegateSignatureTypesRemainUnresolved()
    {
        using var fixture = new TemporaryRepository();
        const string source = "namespace Fixture; public delegate MissingOutput Missing(MissingInput value);";
        WriteFixture(fixture, source);

        var inventory = await Analyze(fixture, source);

        const string missing = Owner + "::type:Fixture.Missing";
        Assert.Contains(inventory.Nodes, node => node.Id == missing && node.Kind == "type");
        foreach (var type in new[] { "MissingInput", "MissingOutput" })
        {
            Assert.Contains(inventory.Edges, edge => edge.From == missing && edge.Kind == "type-signature"
                                                                          && edge.Resolution == "unresolved" &&
                                                                          edge.To.EndsWith("::type:" + type,
                                                                              StringComparison.Ordinal));
        }

        Assert.Empty(inventory.Methods);
    }

    /// <summary>Writes only two bounded trusted fixture files whose targets reject accidental build or restore execution.</summary>
    /// <param name="fixture">The existing test-owned repository helper.</param>
    /// <param name="source">The exact authored declaration fixture.</param>
    private static void WriteFixture(TemporaryRepository fixture, string source)
    {
        fixture.Write("src/Fixture/Fixture.csproj", Project);
        fixture.Write("src/Fixture/Source.cs", source);
    }

    /// <summary>Runs the existing source analyzer and verifies it neither changes input bytes nor creates build outputs.</summary>
    /// <param name="fixture">The borrowed bounded temporary repository.</param>
    /// <param name="source">The exact original source text.</param>
    /// <returns>The source inventory with its existing dynamic, reflection and generated-code limits.</returns>
    private static async Task<SourceInventory> Analyze(TemporaryRepository fixture, string source)
    {
        var inventory =
            await SourceAnalyzer.AnalyzeAsync(fixture.Root, new SourcePolicy(), TestContext.Current.CancellationToken);
        Assert.True(inventory.Complete, string.Join("\n", inventory.Diagnostics));
        Assert.Equal(source,
            await File.ReadAllTextAsync(Path.Combine(fixture.Root, "src/Fixture/Source.cs"),
                TestContext.Current.CancellationToken));
        Assert.Equal(Project,
            await File.ReadAllTextAsync(Path.Combine(fixture.Root, "src/Fixture/Fixture.csproj"),
                TestContext.Current.CancellationToken));
        Assert.False(Directory.Exists(Path.Combine(fixture.Root, "src/Fixture/bin")));
        Assert.False(Directory.Exists(Path.Combine(fixture.Root, "src/Fixture/obj")));
        return inventory;
    }
}
