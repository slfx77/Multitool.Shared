using Xunit;

namespace Slfx77.Multitool.DevTools.Tests;

/// <summary>Requires source-backed cross-project semantics and authored top-level coverage without builds or restores.</summary>
public sealed class SemanticProjectTests
{
    /// <summary>Resolves current referenced source signatures and calls without creating project outputs.</summary>
    [Fact]
    public async Task ProjectReferencesResolveCurrentSourcesWithoutBuildOrRestore()
    {
        using var fixture = new TemporaryRepository();
        fixture.Write("src/Assets/Assets.csproj", Project("net10.0"));
        fixture.Write("src/Assets/Assets.cs", """
                                              namespace Fixture.Assets;
                                              /// <summary>One asset identity.</summary>
                                              public sealed record AssetEntry(string Path);
                                              /// <summary>Counts supplied assets.</summary>
                                              public sealed class AssetSelection
                                              {
                                                  /// <summary>Returns the supplied entry count.</summary>
                                                  public int Resolve(AssetEntry[] entries) => entries.Length;
                                              }
                                              """);
        fixture.Write("src/Benchmark/Benchmark.csproj", Project("net10.0", "../Assets/Assets.csproj"));
        fixture.Write("src/Benchmark/Benchmark.cs", """
                                                    using Fixture.Assets;
                                                    namespace Fixture.Benchmark;
                                                    /// <summary>Exercises one source dependency.</summary>
                                                    public static class Runner
                                                    {
                                                        /// <summary>Delegates asset counting to the referenced project.</summary>
                                                        public static int Resolve(AssetEntry[] entries, AssetSelection selection) => selection.Resolve(entries);
                                                    }
                                                    """);
        var before = Files(fixture.Root);
        var inventory =
            await SourceAnalyzer.AnalyzeAsync(fixture.Root, new SourcePolicy(), TestContext.Current.CancellationToken);
        Assert.True(inventory.Complete, string.Join("\n", inventory.Diagnostics));
        const string callerId =
            "project:src/Benchmark/Benchmark.csproj@net10.0::M:Fixture.Benchmark.Runner.Resolve(Fixture.Assets.AssetEntry[],Fixture.Assets.AssetSelection)";
        const string targetId =
            "project:src/Assets/Assets.csproj@net10.0::M:Fixture.Assets.AssetSelection.Resolve(Fixture.Assets.AssetEntry[])";
        Assert.Contains(inventory.Methods, method => method.Id == callerId);
        Assert.Contains(inventory.Edges,
            edge => edge.From == callerId && edge.To == targetId && edge.Kind == "call" &&
                    edge.Resolution == "resolved");
        Assert.Equal(before, Files(fixture.Root));
        Assert.False(Directory.Exists(Path.Combine(fixture.Root, "src/Assets/bin")));
        Assert.False(Directory.Exists(Path.Combine(fixture.Root, "src/Assets/obj")));
    }

    /// <summary>Inventories top-level calls separately from local functions and invalidates edited entry-point reviews.</summary>
    [Fact]
    public async Task TopLevelStatementsHaveAnAuthoredCallRootAndStableReviewIdentity()
    {
        using var fixture = new TemporaryRepository();
        fixture.Write("src/Consumer/Consumer.csproj", Project("net10.0", executable: true));
        const string source = """
                              using System;
                              Console.WriteLine(Count(2));
                              static int Count(int value) => Later.Read(value);
                              public class Unrelated
                              {
                                  public object Value = new object();
                              }
                              """;
        fixture.Write("src/Consumer/Program.cs", source);
        fixture.Write("src/Consumer/ZLater.cs",
            "public static class Later { public static int Read(int value) => System.Math.Abs(value); }");
        var before = Files(fixture.Root);
        var inventory =
            await SourceAnalyzer.AnalyzeAsync(fixture.Root, new SourcePolicy(), TestContext.Current.CancellationToken);
        Assert.True(inventory.Complete, string.Join("\n", inventory.Diagnostics));
        var entry = Assert.Single(inventory.Methods, method => method.Kind == "TopLevelStatements");
        var local = Assert.Single(inventory.Methods, method => method.Kind == "LocalFunctionStatement");
        const string laterId = "project:src/Consumer/Consumer.csproj@net10.0::M:Later.Read(System.Int32)";
        Assert.Contains(inventory.Edges,
            edge => edge.From == local.Id && edge.To == laterId && edge.Resolution == "resolved");
        Assert.Contains(inventory.Edges,
            edge => edge.From == laterId && edge.To.Contains("System.Math.Abs", StringComparison.Ordinal)
                                         && edge.Resolution == "resolved");
        Assert.DoesNotContain(inventory.Edges, edge => edge.From == entry.Id && edge.To == laterId);
        Assert.Contains(inventory.Edges,
            edge => edge.From == entry.Id && edge.To == local.Id && edge.Resolution == "resolved");
        Assert.DoesNotContain(inventory.Edges,
            edge => edge.From == entry.Id && edge.To.Contains("System.Math.Abs", StringComparison.Ordinal));
        Assert.DoesNotContain(inventory.Edges,
            edge => edge.From == entry.Id && edge.To.Contains("System.Object.#ctor", StringComparison.Ordinal));
        Assert.Equal(before, Files(fixture.Root));
        var previous = new ReviewLedger
        {
            Methods =
            [
                new MethodReview
                {
                    Id = entry.Id, SourceHash = entry.SourceHash, Status = "reviewed",
                    Evidence = "Retained prior evidence"
                }
            ]
        };
        fixture.Write("src/Consumer/Program.cs", source.Replace("Count(2)", "Count(3)", StringComparison.Ordinal));
        var changed =
            await SourceAnalyzer.AnalyzeAsync(fixture.Root, new SourcePolicy(), TestContext.Current.CancellationToken);
        var changedEntry = Assert.Single(changed.Methods, method => method.Kind == "TopLevelStatements");
        Assert.Equal(entry.Id, changedEntry.Id);
        Assert.NotEqual(entry.SourceHash, changedEntry.SourceHash);
        var review = Assert.Single(ReviewChecks.Merge(changed, previous).Methods, method => method.Id == entry.Id);
        Assert.Equal("stale", review.Status);
        Assert.Equal(entry.SourceHash, review.SourceHash);
        Assert.Equal("Retained prior evidence", review.Evidence);
    }

    /// <summary>Preserves forward/local/partial call identities and source hashes across tree order in both target frameworks.</summary>
    [Fact]
    public async Task TreeOrderPreservesForwardLocalAndPartialCallsAcrossFrameworks()
    {
        using var fixture = new TemporaryRepository();
        fixture.Write("src/Consumer/Consumer.csproj", Project("net10.0").Replace(
            "<TargetFramework>net10.0</TargetFramework>",
            "<TargetFrameworks>net10.0;net10.0-windows10.0.19041.0</TargetFrameworks>",
            StringComparison.Ordinal));
        const string declarations = """
                                    namespace Fixture;
                                    /// <summary>Calls declarations in this tree and a later tree.</summary>
                                    public static partial class Caller
                                    {
                                        /// <summary>Calls a local function before its declaration.</summary>
                                        public static int Run()
                                        {
                                            return Local();
                                            int Local() => Later.Read() + Hook();
                                        }
                                        /// <summary>Declares a method implemented in another tree.</summary>
                                        private static partial int Hook();
                                    }
                                    """;
        const string implementations = """
                                       namespace Fixture;
                                       /// <summary>Provides the partial method body.</summary>
                                       public static partial class Caller
                                       {
                                           /// <summary>Calls a method declared later in this tree.</summary>
                                           private static partial int Hook() => Later.Read();
                                       }
                                       /// <summary>Provides the forward call target.</summary>
                                       public static class Later
                                       {
                                           /// <summary>Returns the fixture value.</summary>
                                           public static int Read() => 7;
                                       }
                                       """;
        fixture.Write("src/Consumer/AFirst.cs", declarations);
        fixture.Write("src/Consumer/ZLast.cs", implementations);
        var before = Files(fixture.Root);
        var inventory = await SourceAnalyzer.AnalyzeAsync(fixture.Root, new SourcePolicy(),
            TestContext.Current.CancellationToken);
        Assert.True(inventory.Complete, string.Join("\n", inventory.Diagnostics));
        Assert.Equal(before, Files(fixture.Root));
        Assert.Equal(new[] { "net10.0", "net10.0-windows10.0.19041.0" },
            inventory.Projects.Select(project => project.Framework).Order(StringComparer.Ordinal));
        Assert.Equal(10, inventory.Methods.Count);
        foreach (var framework in inventory.Projects.Select(project => project.Framework))
        {
            var prefix = "project:src/Consumer/Consumer.csproj@" + framework + "::";
            var run = Assert.Single(inventory.Methods, method => method.Id == prefix + "M:Fixture.Caller.Run");
            var local = Assert.Single(inventory.Methods,
                method => method.Framework == framework && method.Kind == "LocalFunctionStatement");
            var declaration = Assert.Single(inventory.Methods,
                method => method.Id == prefix + "M:Fixture.Caller.Hook::partial-declaration");
            var implementation = Assert.Single(inventory.Methods,
                method => method.Id == prefix + "M:Fixture.Caller.Hook");
            var later = Assert.Single(inventory.Methods, method => method.Id == prefix + "M:Fixture.Later.Read");
            Assert.StartsWith(run.Id + "::local:", local.Id);
            Assert.Contains(inventory.Edges,
                edge => edge.From == run.Id && edge.To == local.Id && edge.Resolution == "resolved");
            Assert.Contains(inventory.Edges,
                edge => edge.From == local.Id && edge.To == later.Id && edge.Resolution == "resolved");
            Assert.Contains(inventory.Edges,
                edge => edge.From == local.Id && edge.To == declaration.Id && edge.Resolution == "resolved");
            Assert.Contains(inventory.Edges,
                edge => edge.From == implementation.Id && edge.To == later.Id && edge.Resolution == "resolved");
            Assert.DoesNotContain(inventory.Edges,
                edge => edge.From == run.Id && (edge.To == later.Id || edge.To == declaration.Id));
        }

        // Swap the unchanged source texts, so a one-pass caller cannot rely on the callee being visited first.
        fixture.Write("src/Consumer/AFirst.cs", implementations);
        fixture.Write("src/Consumer/ZLast.cs", declarations);
        var reorderedFiles = Files(fixture.Root);
        var reordered = await SourceAnalyzer.AnalyzeAsync(fixture.Root, new SourcePolicy(),
            TestContext.Current.CancellationToken);
        Assert.True(reordered.Complete, string.Join("\n", reordered.Diagnostics));
        Assert.Equal(reorderedFiles, Files(fixture.Root));
        Assert.Equal(
            inventory.Methods.Select(method => (method.Id, method.SourceHash, method.Kind, method.BranchPoints)),
            reordered.Methods.Select(method => (method.Id, method.SourceHash, method.Kind, method.BranchPoints)));
        Assert.Equal(inventory.Edges.Where(edge => edge.Kind == "call")
                .Select(edge => (edge.From, edge.To, edge.Resolution, edge.Detail)),
            reordered.Edges.Where(edge => edge.Kind == "call")
                .Select(edge => (edge.From, edge.To, edge.Resolution, edge.Detail)));
        Assert.All(reordered.Methods, method =>
            Assert.Equal(ReportJson.HashFile(Path.Combine(fixture.Root, method.File)), method.FileHash));
    }

    /// <summary>Preserves old evidence while corrected semantic IDs enter the review queue without inherited approval.</summary>
    [Fact]
    public void CorrectedSemanticIdentityRequiresANewReview()
    {
        var old = new MethodReview
        {
            Id = "unresolved-signature", SourceHash = "same-text", Status = "reviewed", Evidence = "Earlier assumptions"
        };
        var inventory = new SourceInventory
        {
            Complete = true,
            Methods =
            [
                new MethodRecord("qualified-signature", "p", "net10.0", "M()", "p.cs", 1, "MethodDeclaration",
                    "same-text", "file", true, 0)
            ]
        };
        var merged = ReviewChecks.Merge(inventory, new ReviewLedger { Methods = [old] });
        var retained = Assert.Single(merged.Methods, review => review.Id == old.Id);
        Assert.Equal("removed", retained.Status);
        Assert.Equal(old.Evidence, retained.Evidence);
        Assert.Equal(old.SourceHash, retained.SourceHash);
        Assert.Equal("unreviewed", Assert.Single(merged.Methods, review => review.Id == "qualified-signature").Status);
    }

    /// <summary>
    ///     Resolves the shared WinUI platform target's same-version portable project without guessing lower framework
    ///     versions.
    /// </summary>
    [Fact]
    public async Task WindowsTargetReferencesSameRuntimePortableSource()
    {
        using var fixture = new TemporaryRepository();
        fixture.Write("src/Core/Core.csproj", Project("net10.0"));
        fixture.Write("src/Core/Core.cs",
            "namespace Fixture; public static class Core { public static int Read() => 42; }");
        fixture.Write("src/WinUI/WinUI.csproj", Project("net10.0-windows10.0.19041.0", "../Core/Core.csproj"));
        fixture.Write("src/WinUI/WinUI.cs",
            "namespace Fixture; public static class Gui { public static int Read() => Core.Read(); }");
        var before = Files(fixture.Root);
        var inventory =
            await SourceAnalyzer.AnalyzeAsync(fixture.Root, new SourcePolicy(), TestContext.Current.CancellationToken);
        Assert.True(inventory.Complete, string.Join("\n", inventory.Diagnostics));
        Assert.Contains(inventory.Edges, edge =>
            edge.From == "project:src/WinUI/WinUI.csproj@net10.0-windows10.0.19041.0::M:Fixture.Gui.Read"
            && edge.To == "project:src/Core/Core.csproj@net10.0::M:Fixture.Core.Read" && edge.Resolution == "resolved");
        Assert.Equal(before, Files(fixture.Root));
    }

    /// <summary>Preserves cyclic, unavailable-framework and out-of-scope references as explicit graph limitations.</summary>
    [Fact]
    public async Task UnsupportedReferencesRemainExplicitWithoutCachedAssemblyFallback()
    {
        using var fixture = new TemporaryRepository();
        fixture.Write("src/A/A.csproj", Project("net10.0", "../B/B.csproj"));
        fixture.Write("src/A/A.cs",
            "namespace Fixture; public static class A { public static int Read() => B.Read(); }");
        fixture.Write("src/B/B.csproj", Project("net10.0", "../A/A.csproj"));
        fixture.Write("src/B/B.cs",
            "namespace Fixture; public static class B { public static int Read() => A.Read(); }");
        fixture.Write("src/Newer/Newer.csproj", Project("net10.0"));
        fixture.Write("src/Newer/Newer.cs",
            "namespace Fixture; public static class Newer { public static int Read() => 1; }");
        fixture.Write("src/Older/Older.csproj", Project("net9.0", "../Newer/Newer.csproj"));
        fixture.Write("src/Older/Older.cs",
            "namespace Fixture; public static class Older { public static int Read() => Newer.Read(); }");
        fixture.Write("src/External/External.csproj", Project("net10.0", "../../../outside/Outside.csproj"));
        fixture.Write("src/External/External.cs", "public class External {}");
        // A misleading pre-existing output must never be selected as the missing reference.
        fixture.Write("src/Older/bin/Debug/net9.0/Newer.dll", "This is an intentionally invalid stale output.");
        var before = Files(fixture.Root);
        var inventory =
            await SourceAnalyzer.AnalyzeAsync(fixture.Root, new SourcePolicy(), TestContext.Current.CancellationToken);
        Assert.True(inventory.Complete, string.Join("\n", inventory.Diagnostics));
        Assert.Contains(inventory.Edges, edge => edge.Kind == "project-reference" && edge.Resolution == "unresolved"
            && edge.Detail != null && edge.Detail.Contains("cycle", StringComparison.Ordinal));
        Assert.Contains(inventory.Edges, edge => edge.Kind == "project-reference" && edge.Resolution == "unresolved"
            && edge.Detail != null && edge.Detail.Contains("framework negotiation", StringComparison.Ordinal));
        Assert.Contains(inventory.Edges, edge => edge.Kind == "project-reference" && edge.Resolution == "unresolved"
            && edge.Detail != null && edge.Detail.Contains("External project", StringComparison.Ordinal));
        Assert.Contains(inventory.Edges, edge => edge.Kind == "call" && edge.Resolution == "unresolved");
        Assert.Equal(before, Files(fixture.Root));
    }

    /// <summary>Preserves a direct extern alias while standard transitive references retain their source owner.</summary>
    [Fact]
    public async Task DirectAliasesAndDefaultTransitiveReferencesResolveWithoutAliasLeakage()
    {
        using var fixture = new TemporaryRepository();
        fixture.Write("src/Leaf/Leaf.csproj", Project("net10.0"));
        fixture.Write("src/Leaf/Leaf.cs",
            "namespace Fixture; public static class Leaf { public static int Read() => 7; }");
        fixture.Write("src/Middle/Middle.csproj", Project("net10.0", "../Leaf/Leaf.csproj"));
        fixture.Write("src/Middle/Middle.cs",
            "namespace Fixture; public static class Middle { public static int Read() => Leaf.Read(); }");
        fixture.Write("src/Consumer/Consumer.csproj", Project("net10.0", "../Middle/Middle.csproj")
            .Replace("Include=\"../Middle/Middle.csproj\"", "Include=\"../Middle/Middle.csproj\" Aliases=\"middle\"",
                StringComparison.Ordinal));
        fixture.Write("src/Consumer/Consumer.cs", """
                                                  extern alias middle;
                                                  public static class Consumer
                                                  {
                                                      public static int Read() => middle::Fixture.Middle.Read() + Fixture.Leaf.Read();
                                                      public static int MissingGlobalAlias() => Fixture.Middle.Read();
                                                  }
                                                  """);
        var before = Files(fixture.Root);
        var inventory =
            await SourceAnalyzer.AnalyzeAsync(fixture.Root, new SourcePolicy(), TestContext.Current.CancellationToken);
        Assert.True(inventory.Complete, string.Join("\n", inventory.Diagnostics));
        const string caller = "project:src/Consumer/Consumer.csproj@net10.0::M:Consumer.Read";
        Assert.Contains(inventory.Edges, edge => edge.From == caller
                                                 && edge.To ==
                                                 "project:src/Middle/Middle.csproj@net10.0::M:Fixture.Middle.Read" &&
                                                 edge.Resolution == "resolved");
        Assert.Contains(inventory.Edges, edge => edge.From == caller
                                                 && edge.To ==
                                                 "project:src/Leaf/Leaf.csproj@net10.0::M:Fixture.Leaf.Read" &&
                                                 edge.Resolution == "resolved");
        Assert.Contains(inventory.Edges, edge =>
            edge.From.EndsWith("::M:Consumer.MissingGlobalAlias", StringComparison.Ordinal)
            && edge.Kind == "call" && edge.Resolution == "unresolved");
        Assert.Equal(before, Files(fixture.Root));
    }

    /// <summary>Honors explicit source framework overrides and keeps excluded or disabled references out of compilation.</summary>
    [Fact]
    public async Task ExplicitFrameworkAndCompileParticipationArePreserved()
    {
        using var fixture = new TemporaryRepository();
        fixture.Write("src/Leaf/Leaf.csproj", Project("net10.0"));
        fixture.Write("src/Leaf/Leaf.cs",
            "namespace Fixture; public static class Leaf { public static int Read() => 7; }");
        fixture.Write("src/Middle/Middle.csproj", Project("net10.0", "../Leaf/Leaf.csproj"));
        fixture.Write("src/Middle/Middle.cs",
            "namespace Fixture; public static class Middle { public static int Read() => Leaf.Read(); }");
        fixture.Write("src/Consumer/Consumer.csproj", Project("net10.0-windows10.0.19041.0", "../Middle/Middle.csproj")
            .Replace("<ImplicitUsings>",
                "<DisableTransitiveProjectReferences>true</DisableTransitiveProjectReferences><ImplicitUsings>",
                StringComparison.Ordinal)
            .Replace("Include=\"../Middle/Middle.csproj\"",
                "Include=\"../Middle/Middle.csproj\" SetTargetFramework=\"TargetFramework=net10.0\"",
                StringComparison.Ordinal));
        fixture.Write("src/Consumer/Consumer.cs",
            "public static class Consumer { public static int Read() => Fixture.Middle.Read() + Fixture.Leaf.Read(); }");
        fixture.Write("src/Excluded/Excluded.csproj", Project("net10.0", "../Middle/Middle.csproj")
            .Replace("Include=\"../Middle/Middle.csproj\"",
                "Include=\"../Middle/Middle.csproj\" ReferenceOutputAssembly=\"false\"", StringComparison.Ordinal));
        fixture.Write("src/Excluded/Excluded.cs",
            "public static class Excluded { public static int Read() => Fixture.Middle.Read(); }");
        var before = Files(fixture.Root);
        var inventory =
            await SourceAnalyzer.AnalyzeAsync(fixture.Root, new SourcePolicy(), TestContext.Current.CancellationToken);
        Assert.True(inventory.Complete, string.Join("\n", inventory.Diagnostics));
        Assert.Contains(inventory.Edges, edge => edge.From.StartsWith("project:src/Consumer/", StringComparison.Ordinal)
                                                 && edge.To ==
                                                 "project:src/Middle/Middle.csproj@net10.0::M:Fixture.Middle.Read" &&
                                                 edge.Resolution == "resolved");
        Assert.Contains(inventory.Edges, edge => edge.From.StartsWith("project:src/Consumer/", StringComparison.Ordinal)
                                                 && edge.Kind == "call" && edge.Resolution == "unresolved");
        Assert.Contains(inventory.Edges, edge => edge.From.StartsWith("project:src/Excluded/", StringComparison.Ordinal)
                                                 && edge.Resolution == "excluded-from-compilation");
        Assert.DoesNotContain(inventory.Edges, edge =>
            edge.From.StartsWith("project:src/Excluded/", StringComparison.Ordinal)
            && edge.Kind == "call" && edge.Resolution == "resolved");
        Assert.Equal(before, Files(fixture.Root));
    }

    /// <summary>Does not label ambiguous source assemblies as resolved or fall back to either conflicting declaration.</summary>
    [Fact]
    public async Task DuplicateAssemblyNamesRemainUnresolved()
    {
        using var fixture = new TemporaryRepository();
        foreach (var name in new[] { "First", "Second" })
        {
            fixture.Write($"src/{name}/{name}.csproj", Project("net10.0")
                .Replace("<ImplicitUsings>", "<AssemblyName>Duplicate</AssemblyName><ImplicitUsings>",
                    StringComparison.Ordinal));
            fixture.Write($"src/{name}/{name}.cs",
                $"namespace Fixture; public static class {name} {{ public static int Read() => 1; }}");
        }

        fixture.Write("src/Caller/Caller.csproj", Project("net10.0", "../First/First.csproj")
            .Replace("</ItemGroup>", "<ProjectReference Include=\"../Second/Second.csproj\" /></ItemGroup>",
                StringComparison.Ordinal));
        fixture.Write("src/Caller/Caller.cs",
            "public static class Caller { public static int Read() => Fixture.First.Read() + Fixture.Second.Read(); }");
        var inventory =
            await SourceAnalyzer.AnalyzeAsync(fixture.Root, new SourcePolicy(), TestContext.Current.CancellationToken);
        Assert.True(inventory.Complete, string.Join("\n", inventory.Diagnostics));
        Assert.Contains(inventory.Edges, edge => edge.Kind == "project-reference" && edge.Resolution == "unresolved"
            && edge.Detail != null && edge.Detail.Contains("assembly name", StringComparison.Ordinal));
        Assert.DoesNotContain(inventory.Edges, edge => edge.From == "project:src/Caller/Caller.csproj@net10.0"
                                                       && edge.Resolution == "resolved-from-source");
        Assert.DoesNotContain(inventory.Edges, edge => edge.From.EndsWith("::M:Caller.Read", StringComparison.Ordinal)
                                                       && edge.Kind == "call" && edge.Resolution == "resolved");
    }

    /// <summary>Reports ambiguous multiple top-level files while still counting each authored statement body.</summary>
    [Fact]
    public async Task MultipleTopLevelFilesCannotClaimCompleteCoverage()
    {
        using var fixture = new TemporaryRepository();
        fixture.Write("src/Consumer/Consumer.csproj", Project("net10.0", executable: true));
        fixture.Write("src/Consumer/First.cs", "System.Console.WriteLine(1);");
        fixture.Write("src/Consumer/Second.cs", "System.Console.WriteLine(2);");
        var inventory =
            await SourceAnalyzer.AnalyzeAsync(fixture.Root, new SourcePolicy(), TestContext.Current.CancellationToken);
        Assert.False(inventory.Complete);
        Assert.Equal(2, inventory.Methods.Count(method => method.Kind == "TopLevelStatements"));
        Assert.Contains(inventory.Diagnostics, diagnostic => diagnostic.StartsWith("error:", StringComparison.Ordinal)
                                                             && diagnostic.Contains("Multiple top-level",
                                                                 StringComparison.Ordinal));
    }


    /// <summary>Invalidates an entry-point review when a using alias changes the call target without changing statements.</summary>
    [Fact]
    public async Task TopLevelUsingChangesInvalidateTheEntryPointHash()
    {
        using var fixture = new TemporaryRepository();
        fixture.Write("src/Consumer/Consumer.csproj", Project("net10.0", executable: true));
        const string source =
            "using Output = First; Output.Read(); public static class First { public static void Read() {} } public static class Second { public static void Read() {} }";
        fixture.Write("src/Consumer/Program.cs", source);
        var before =
            await SourceAnalyzer.AnalyzeAsync(fixture.Root, new SourcePolicy(), TestContext.Current.CancellationToken);
        fixture.Write("src/Consumer/Program.cs",
            source.Replace("Output = First", "Output = Second", StringComparison.Ordinal));
        var after = await SourceAnalyzer.AnalyzeAsync(fixture.Root, new SourcePolicy(),
            TestContext.Current.CancellationToken);
        var original = Assert.Single(before.Methods, method => method.Kind == "TopLevelStatements");
        var changed = Assert.Single(after.Methods, method => method.Kind == "TopLevelStatements");
        Assert.Equal(original.Id, changed.Id);
        Assert.NotEqual(original.SourceHash, changed.SourceHash);
        Assert.Contains(before.Edges,
            edge => edge.From == original.Id && edge.To.EndsWith("::M:First.Read", StringComparison.Ordinal));
        Assert.Contains(after.Edges,
            edge => edge.From == changed.Id && edge.To.EndsWith("::M:Second.Read", StringComparison.Ordinal));
    }

    /// <summary>Reports output or asset-visibility overrides explicitly instead of guessing a source binding.</summary>
    /// <param name="metadata">One evaluated override requiring target execution or restore negotiation.</param>
    [Theory]
    [InlineData("Targets=\"CustomOutput\"")]
    [InlineData("PrivateAssets=\"all\"")]
    [InlineData("AdditionalProperties=\"Configuration=Custom\"")]
    public async Task UnsupportedReferenceMetadataStaysExplicit(string metadata)
    {
        using var fixture = new TemporaryRepository();
        fixture.Write("src/Target/Target.csproj", Project("net10.0"));
        fixture.Write("src/Target/Target.cs",
            "namespace Fixture; public static class Target { public static int Read() => 1; }");
        fixture.Write("src/Caller/Caller.csproj", Project("net10.0", "../Target/Target.csproj")
            .Replace("Include=\"../Target/Target.csproj\"", "Include=\"../Target/Target.csproj\" " + metadata,
                StringComparison.Ordinal));
        fixture.Write("src/Caller/Caller.cs",
            "public static class Caller { public static int Read() => Fixture.Target.Read(); }");
        var before = Files(fixture.Root);
        var inventory =
            await SourceAnalyzer.AnalyzeAsync(fixture.Root, new SourcePolicy(), TestContext.Current.CancellationToken);
        Assert.Contains(inventory.Edges, edge => edge.Kind == "project-reference" && edge.Resolution == "unresolved"
            && edge.Detail != null && edge.Detail.Contains("Unsupported reference metadata", StringComparison.Ordinal));
        Assert.DoesNotContain(inventory.Edges, edge => edge.From == "project:src/Caller/Caller.csproj@net10.0"
                                                       && edge.Resolution == "resolved-from-source");
        Assert.Equal(before, Files(fixture.Root));
    }

    /// <summary>
    ///     Binds a reference that only pins one target framework of a multi-targeted project.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This exact metadata shape is how every WinUI reference in this program is written, and
    ///         refusing it cost more than it protected: the ControlGallery's references to WinUI and
    ///         Direct3D12 both came back unresolved, which left <b>2,003 of its 3,639 call edges</b>
    ///         unresolvable and made the native gate impossible to audit from the graph.
    ///     </para>
    ///     <para>
    ///         Each accepted property decides how the referenced project is built or published, never
    ///         which source it compiles. Clearing <c>TargetFrameworks</c> only suppresses the
    ///         multi-targeting fan-out that the accompanying <c>TargetFramework</c> already resolves;
    ///         the runtime identifiers select publish assets; the last two are publish switches. The
    ///         companion <c>GlobalPropertiesToRemove</c> names the same properties so the pinned values
    ///         survive inheritance.
    ///     </para>
    /// </remarks>
    [Fact]
    public async Task AReferenceThatOnlyPinsOneFrameworkBindsToSource()
    {
        using var fixture = new TemporaryRepository();
        fixture.Write("src/Target/Target.csproj", Project("net10.0"));
        fixture.Write("src/Target/Target.cs",
            "namespace Fixture; public static class Target { public static int Read() => 1; }");
        fixture.Write("src/Caller/Caller.csproj", Project("net10.0", "../Target/Target.csproj")
            .Replace("Include=\"../Target/Target.csproj\"",
                "Include=\"../Target/Target.csproj\" "
                + "AdditionalProperties=\"TargetFramework=net10.0;TargetFrameworks=;RuntimeIdentifier=;"
                + "RuntimeIdentifiers=;SelfContained=false;PublishSingleFile=false\" "
                + "GlobalPropertiesToRemove=\"TargetFramework;TargetFrameworks;RuntimeIdentifier;"
                + "RuntimeIdentifiers;SelfContained;PublishSingleFile\"", StringComparison.Ordinal));
        fixture.Write("src/Caller/Caller.cs",
            "public static class Caller { public static int Read() => Fixture.Target.Read(); }");

        var inventory = await SourceAnalyzer.AnalyzeAsync(fixture.Root, new SourcePolicy(),
            TestContext.Current.CancellationToken);

        Assert.Contains(inventory.Edges, edge => edge.Kind == "project-reference"
                                                 && edge.Resolution == "resolved-from-source");
        Assert.DoesNotContain(inventory.Edges, edge => edge.Detail is not null
                                                       && edge.Detail.Contains("Unsupported reference metadata",
                                                           StringComparison.Ordinal));

        // The point of binding it: the call now has a real target instead of an unresolved node.
        Assert.Contains(inventory.Edges, edge => edge.Kind == "call" && edge.Resolution == "resolved"
                                                                     && edge.To.EndsWith("::M:Fixture.Target.Read",
                                                                         StringComparison.Ordinal));
    }

    /// <summary>Keeps refusing overrides that could change which source the reference compiles.</summary>
    /// <param name="metadata">One evaluated override outside the framework-pinning set.</param>
    /// <remarks>
    ///     <c>DefineConstants</c> is the case that matters most: it changes conditional compilation,
    ///     so binding a reference that sets it would analyse source the real build never sees. A
    ///     non-empty <c>TargetFrameworks</c> or runtime identifier selects a different framework or
    ///     asset set than the pinned one implies, and a <c>GlobalPropertiesToRemove</c> naming
    ///     anything outside the set removes a property this evaluator has not accounted for.
    /// </remarks>
    [Theory]
    [InlineData("AdditionalProperties=\"DefineConstants=EXTRA\"")]
    [InlineData("AdditionalProperties=\"TargetFramework=net10.0;TargetFrameworks=net9.0\"")]
    [InlineData("AdditionalProperties=\"TargetFramework=net10.0;RuntimeIdentifier=win-x64\"")]
    [InlineData("GlobalPropertiesToRemove=\"Configuration\"")]
    [InlineData("GlobalPropertiesToRemove=\"TargetFramework;DefineConstants\"")]
    public async Task AnOverrideBeyondFrameworkPinningStaysUnresolved(string metadata)
    {
        using var fixture = new TemporaryRepository();
        fixture.Write("src/Target/Target.csproj", Project("net10.0"));
        fixture.Write("src/Target/Target.cs",
            "namespace Fixture; public static class Target { public static int Read() => 1; }");
        fixture.Write("src/Caller/Caller.csproj", Project("net10.0", "../Target/Target.csproj")
            .Replace("Include=\"../Target/Target.csproj\"",
                "Include=\"../Target/Target.csproj\" " + metadata, StringComparison.Ordinal));
        fixture.Write("src/Caller/Caller.cs",
            "public static class Caller { public static int Read() => Fixture.Target.Read(); }");

        var inventory = await SourceAnalyzer.AnalyzeAsync(fixture.Root, new SourcePolicy(),
            TestContext.Current.CancellationToken);

        Assert.Contains(inventory.Edges, edge => edge.Kind == "project-reference"
                                                 && edge.Resolution == "unresolved" && edge.Detail is not null
                                                 && edge.Detail.Contains("Unsupported reference metadata",
                                                     StringComparison.Ordinal));
        Assert.DoesNotContain(inventory.Edges, edge => edge.From == "project:src/Caller/Caller.csproj@net10.0"
                                                       && edge.Resolution == "resolved-from-source");
    }

    /// <summary>Creates an SDK project whose build/restore targets must never be invoked by inventory.</summary>
    /// <param name="framework">The explicitly declared fixture target framework.</param>
    /// <param name="reference">Optional source project reference relative to this project.</param>
    /// <param name="executable">Whether the fixture contains an authored top-level entry point.</param>
    /// <returns>Project XML suitable for evaluation without restore.</returns>
    private static string Project(string framework, string? reference = null, bool executable = false)
    {
        return $"""
                <Project Sdk="Microsoft.NET.Sdk">
                  <PropertyGroup><TargetFramework>{framework}</TargetFramework><OutputType>{(executable ? "Exe" : "Library")}</OutputType><ImplicitUsings>enable</ImplicitUsings></PropertyGroup>
                  <ItemGroup>{(reference is null ? "" : $"<ProjectReference Include=\"{reference}\" />")}</ItemGroup>
                  <Target Name="RejectInventoryBuild" BeforeTargets="Build;Restore"><Error Text="Inventory invoked Build or Restore." /></Target>
                </Project>
                """;
    }

    /// <summary>Captures every fixture file and exact content hash so evaluation cannot silently write outputs.</summary>
    /// <param name="root">The uniquely owned temporary repository.</param>
    /// <returns>Sorted source identities and their raw-byte fingerprints.</returns>
    private static string[] Files(string root)
    {
        return Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
            .Order(StringComparer.Ordinal)
            .Select(path => Path.GetRelativePath(root, path) + ":" + ReportJson.HashFile(path)).ToArray();
    }
}
