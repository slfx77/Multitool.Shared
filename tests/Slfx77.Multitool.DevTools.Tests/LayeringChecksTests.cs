using Xunit;

namespace Slfx77.Multitool.DevTools.Tests;

/// <summary>Tests the layering rule against one really analyzed repository rather than a hand-built graph.</summary>
/// <remarks>
///     <para>
///         The fixture is a small but real project whose dependencies deliberately run both ways: a format reader
///         depends on a media primitive and a game adapter depends on a format reader, which the layering permits,
///         while two files under the media directory reach upward, which it must reject. Judging both directions
///         from one inventory is what makes a clean result meaningful — a rule that found nothing because it
///         looked at nothing would pass a fixture containing only legal dependencies.
///     </para>
///     <para>
///         The strongest case here re-runs the same inventory against a policy whose layers are declared in the
///         opposite order. The violations then swap: every dependency previously accepted is rejected and every
///         one previously rejected is accepted. That is the evidence that the rule reads the declared order
///         rather than something incidental about these paths.
///     </para>
/// </remarks>
public sealed class LayeringChecksTests
{
    private const string MediaPixels = "src/Fixture/Media/Pixels.cs";
    private const string MediaInverted = "src/Fixture/Media/Inverted.cs";
    private const string MediaHolder = "src/Fixture/Media/Holder.cs";
    private const string FormatNif = "src/Fixture/Formats/Nif/NifReader.cs";
    private const string FormatDds = "src/Fixture/Formats/Dds/DdsReader.cs";
    private const string GameFallout = "src/Fixture/Games/Fallout/FalloutAdapter.cs";
    private const string GameOblivion = "src/Fixture/Games/Oblivion/OblivionAdapter.cs";
    private const string MediaPartialHolder = "src/Fixture/Media/PartialHolder.cs";
    private const string FormatHeaderPart1 = "src/Fixture/Formats/Dds/DdsHeader.cs";
    private const string FormatHeaderPart2 = "src/Fixture/Formats/Dds/DdsHeader.Extra.cs";
    private const string Loose = "src/Fixture/Unsorted/Loose.cs";
    private static readonly Lazy<Task<SourceInventory>> Analyzed = new(AnalyzeFixtureAsync);

    /// <summary>Analyzes the shared fixture repository once for every case in this class.</summary>
    private static async Task<SourceInventory> AnalyzeFixtureAsync()
    {
        using var repository = new TemporaryRepository();
        repository.Write("src/Fixture/Fixture.csproj", """
                                                       <Project Sdk="Microsoft.NET.Sdk">
                                                         <PropertyGroup><TargetFramework>net10.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings></PropertyGroup>
                                                       </Project>
                                                       """);
        repository.Write("src/Fixture/obj/project.assets.json",
            """{ "packageFolders": {}, "targets": { "net10.0": {} }, "libraries": {} }""");

        repository.Write(MediaPixels, """
                                      namespace Fixture;
                                      /// <summary>The most general layer; it depends on nothing above itself.</summary>
                                      public static class Pixels
                                      {
                                          /// <summary>Returns a pixel count through a call the layering does not own.</summary>
                                          public static int Count() => System.Math.Abs(-1);
                                      }

                                      /// <summary>A second type in the same file, so one dependency stays inside one file.</summary>
                                      public static class PixelPair
                                      {
                                          /// <summary>Doubles a count declared beside it.</summary>
                                          public static int Twice() => Pixels.Count() * 2;
                                      }
                                      """);
        repository.Write(FormatNif, """
                                    namespace Fixture;
                                    /// <summary>A format reader, which the layering lets depend on a media primitive.</summary>
                                    public sealed class NifReader
                                    {
                                        /// <summary>Reads through the media layer.</summary>
                                        public static int Read() => Pixels.Count();
                                    }
                                    """);
        repository.Write(FormatDds, """
                                    namespace Fixture;
                                    /// <summary>A second format reader, so a peer crossing has somewhere legal to go.</summary>
                                    public sealed class DdsReader
                                    {
                                        /// <summary>Reads through the media layer.</summary>
                                        public static int Read() => Pixels.Count();
                                    }
                                    """);
        repository.Write(GameFallout, """
                                      namespace Fixture;
                                      /// <summary>A game adapter, which the layering lets depend on a format reader.</summary>
                                      public sealed class FalloutAdapter
                                      {
                                          /// <summary>Loads through the format layer.</summary>
                                          public static int Load() => NifReader.Read();
                                      }
                                      """);
        repository.Write(GameOblivion, """
                                       namespace Fixture;
                                       /// <summary>A second game adapter that reaches sideways into the first one.</summary>
                                       public sealed class OblivionAdapter
                                       {
                                           /// <summary>Loads through a format reader and through a peer adapter.</summary>
                                           public static int Load() => DdsReader.Read() + FalloutAdapter.Load();
                                       }
                                       """);
        repository.Write(MediaInverted, """
                                        namespace Fixture;
                                        /// <summary>A media-layer file that calls a game adapter, inverting the layering.</summary>
                                        public sealed class Inverted
                                        {
                                            /// <summary>Reaches two layers upward through a call.</summary>
                                            public static int Reach() => FalloutAdapter.Load();
                                        }
                                        """);
        repository.Write(MediaHolder, """
                                      namespace Fixture;
                                      /// <summary>A media-layer file that names a format type without ever calling it.</summary>
                                      public sealed class Holder
                                      {
                                          /// <summary>Holds a format reader, which is a dependency with no call site.</summary>
                                          public NifReader? Reader { get; set; }
                                      }
                                      """);
        repository.Write(FormatHeaderPart1, """
                                            namespace Fixture;
                                            /// <summary>Half of a type declared across two files in one layer.</summary>
                                            public sealed partial class DdsHeader
                                            {
                                                /// <summary>The width this half declares.</summary>
                                                public int Width { get; set; }
                                            }
                                            """);
        repository.Write(FormatHeaderPart2, """
                                            namespace Fixture;
                                            /// <summary>The other half, so one type has two declaring files.</summary>
                                            public sealed partial class DdsHeader
                                            {
                                                /// <summary>The height this half declares.</summary>
                                                public int Height { get; set; }
                                            }
                                            """);
        repository.Write(MediaPartialHolder, """
                                             namespace Fixture;
                                             /// <summary>A media-layer file naming a type that two files declare.</summary>
                                             public sealed class PartialHolder
                                             {
                                                 /// <summary>Holds the partial format type.</summary>
                                                 public DdsHeader? Header { get; set; }
                                             }
                                             """);
        repository.Write(Loose, """
                                namespace Fixture;
                                /// <summary>A file no layer claims.</summary>
                                public sealed class Loose
                                {
                                    /// <summary>Returns a fixed value.</summary>
                                    public static int Read() => 7;
                                }
                                """);

        var inventory = await SourceAnalyzer.AnalyzeAsync(repository.Root, new SourcePolicy(), CancellationToken.None);
        Assert.True(inventory.Complete, string.Join("\n", inventory.Diagnostics));
        return inventory;
    }

    /// <summary>Builds the media to format to game-adapter layering this fixture is written against.</summary>
    private static LayeringPolicy Policy(bool isolatePeers = false, LayerAllowance[]? allowances = null)
    {
        return new LayeringPolicy
        {
            Scope = ["src/**"],
            Layers =
            [
                new LayerRule("media", ["src/Fixture/Media/"]),
                new LayerRule("format", ["src/Fixture/Formats/Nif/", "src/Fixture/Formats/Dds/"]),
                new LayerRule("game-adapter",
                    ["src/Fixture/Games/Fallout/", "src/Fixture/Games/Oblivion/"], isolatePeers)
            ],
            Allowances = allowances ?? []
        };
    }

    /// <summary>Reduces a report to the file-to-file crossings it named, which is the claim under test.</summary>
    private static string[] Crossings(LayeringReport report)
    {
        return report.Violations
            .Select(violation => $"{violation.Rule} {violation.FromFile} -> {violation.ToFile}")
            .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
    }

    /// <summary>Reports every upward type or call dependency while accepting the fixture's downward dependencies.</summary>
    [Fact]
    public async Task TheLayeringNamesEveryUpwardDependencyAndNoDownwardOne()
    {
        var report = LayeringChecks.Check(await Analyzed.Value, Policy());

        // Both directions are present in this one inventory. A rule that rejected the first pair but also the
        // legal ones would be rejecting paths, not order, so the absence of the legal pairs is half the claim.
        Assert.Equal([
            $"layer-order {MediaHolder} -> {FormatNif}",
            $"layer-order {MediaInverted} -> {GameFallout}",
            $"layer-order {MediaPartialHolder} -> {FormatHeaderPart2}",
            $"layer-order {MediaPartialHolder} -> {FormatHeaderPart1}"
        ], Crossings(report));
        Assert.Empty(report.Issues);
    }

    /// <summary>Reversing the declared layer order reverses the dependency verdicts without changing the source inventory.</summary>
    [Fact]
    public async Task ReversingTheDeclaredOrderReversesEveryVerdict()
    {
        // The mutation that matters: the fixture is unchanged and only the policy's order is inverted. If the
        // rule were keying on anything but the declared order, this set could not be the exact complement.
        var forward = Policy();
        var reversed = forward with { Layers = forward.Layers.Reverse().ToArray() };

        Assert.Equal([
            $"layer-order {FormatDds} -> {MediaPixels}",
            $"layer-order {FormatNif} -> {MediaPixels}",
            $"layer-order {GameFallout} -> {FormatNif}",
            $"layer-order {GameOblivion} -> {FormatDds}"
        ], Crossings(LayeringChecks.Check(await Analyzed.Value, reversed)));
    }

    /// <summary>A dependency on a partial type reports both declaring files rather than collapsing their distinct crossings.</summary>
    [Fact]
    public async Task ACrossingIntoAPartialTypeNamesEveryDeclaringFile()
    {
        // Found by using the tool: the violation key was built from the node pair alone, so both judgements of
        // one crossing into a partial type collapsed into a single record naming only the ordinal-first file.
        // A ledger written from that report is incomplete, and the crossing it never named stays red.
        var report = LayeringChecks.Check(await Analyzed.Value, Policy());
        var named = report.Violations
            .Where(violation => violation.FromFile == MediaPartialHolder)
            .Select(violation => violation.ToFile).Order(StringComparer.Ordinal).ToArray();

        Assert.Equal([FormatHeaderPart2, FormatHeaderPart1], named);
    }

    /// <summary>An allowance for one partial declaration leaves the dependency on its other declaring file reported.</summary>
    [Fact]
    public async Task PermittingOneDeclaringFileLeavesTheOtherHalfOfAPartialTypeRed()
    {
        // The consequence that makes the key matter. Allowances are matched per file pair, so an allowance for
        // one half of a partial type must not quietly absolve the other - otherwise the gate reports clean
        // while a crossing it never listed is still there.
        var allowed = Policy(allowances:
        [
            new LayerAllowance(MediaPartialHolder, FormatHeaderPart1, "Only one half is dispositioned.")
        ]);
        var report = LayeringChecks.Check(await Analyzed.Value, allowed);

        Assert.Equal([$"layer-order {MediaPartialHolder} -> {FormatHeaderPart2}"],
            Crossings(report).Where(crossing => crossing.Contains("PartialHolder", StringComparison.Ordinal))
                .ToArray());
    }

    /// <summary>A property type dependency is evaluated even when its owner has no call to that type.</summary>
    [Fact]
    public async Task ADependencyWithNoCallSiteIsStillJudged()
    {
        // Holder only names NifReader as a property type. There is no call edge at all, so a rule built on
        // calls alone would report this file as clean while the layering is plainly crossed.
        var report = LayeringChecks.Check(await Analyzed.Value, Policy());
        var holder = report.Violations.Where(violation => violation.FromFile == MediaHolder).ToArray();

        Assert.NotEmpty(holder);
        Assert.All(holder, violation => Assert.Equal("type-signature", violation.EdgeKind));
        Assert.DoesNotContain(holder, violation => violation.EdgeKind == "call");
    }

    /// <summary>Type ownership edges retain their declaring source path for file-level dependency classification.</summary>
    [Fact]
    public async Task ATypeDeclarationCarriesItsOwnFile()
    {
        // The dependency above is only reachable because the ownership edge carries the declaring path; a type
        // node on its own has none. This pins the plumbing the previous case depends on.
        var edges = (await Analyzed.Value).Edges.Where(edge => edge.Kind == "contains-type").ToArray();

        Assert.NotEmpty(edges);
        Assert.All(edges, edge => Assert.False(string.IsNullOrEmpty(edge.Detail)));
        Assert.Contains(edges, edge => edge.Detail == MediaHolder && edge.To.EndsWith("Fixture.Holder",
            StringComparison.Ordinal));
    }

    /// <summary>A dependency between game-adapter partitions is rejected only when their layer enables peer isolation.</summary>
    [Fact]
    public async Task PeerAdaptersCrossOnlyWhenTheirLayerAsksForIt()
    {
        var inventory = await Analyzed.Value;

        Assert.DoesNotContain(Crossings(LayeringChecks.Check(inventory, Policy())),
            crossing => crossing.StartsWith("peer-isolation", StringComparison.Ordinal));
        Assert.Contains($"peer-isolation {GameOblivion} -> {GameFallout}",
            Crossings(LayeringChecks.Check(inventory, Policy(true))));
    }

    /// <summary>Peer isolation does not invent a crossing between independent format-reader partitions.</summary>
    [Fact]
    public async Task PeerIsolationDoesNotRejectALayerReachingItsOwnPartition()
    {
        // Both format readers sit in the format layer but under different patterns, and neither depends on the
        // other; enabling peer isolation must not invent a crossing where the source has none.
        var crossings = Crossings(LayeringChecks.Check(await Analyzed.Value, Policy(true)));

        Assert.DoesNotContain(crossings,
            crossing => crossing.Contains("Formats/Nif", StringComparison.Ordinal)
                        && crossing.Contains("Formats/Dds", StringComparison.Ordinal));
    }

    /// <summary>A reasoned path allowance removes only the intended violation and records its applied dependency count.</summary>
    [Fact]
    public async Task AnAllowancePermitsOneCrossingAndReportsHowMuchItPermitted()
    {
        var report = LayeringChecks.Check(await Analyzed.Value, Policy(allowances:
        [
            new LayerAllowance(MediaInverted, "src/Fixture/Games/**",
                "Recorded so the remaining crossing stays a decision rather than an oversight.")
        ]));

        Assert.Equal([
            $"layer-order {MediaHolder} -> {FormatNif}",
            $"layer-order {MediaPartialHolder} -> {FormatHeaderPart2}",
            $"layer-order {MediaPartialHolder} -> {FormatHeaderPart1}"
        ], Crossings(report));

        // A permitted crossing is counted, never silent: an allowance that quietly widens is a visible number.
        var applied = Assert.Single(report.AllowancesApplied);
        Assert.True(applied.Occurrences > 0, "A permitted crossing must be counted against its allowance.");
        Assert.True(report.EdgeCensus["dependenciesPermittedByAnAllowance"] > 0);
    }

    /// <summary>An unused allowance remains visible with an occurrence count of zero.</summary>
    [Fact]
    public async Task AnAllowanceThatNoLongerAppliesReportsZeroRatherThanDisappearing()
    {
        var report = LayeringChecks.Check(await Analyzed.Value, Policy(allowances:
        [
            new LayerAllowance("src/Fixture/Media/Retired.cs", "src/Fixture/Games/**", "Kept to prove it is dead.")
        ]));

        Assert.Equal(0, Assert.Single(report.AllowancesApplied).Occurrences);
    }

    /// <summary>The deeper literal path classifies a nested file without changing the declared layer ordering.</summary>
    [Fact]
    public async Task TheMoreSpecificPatternClaimsAFileWithoutReorderingAnyLayer()
    {
        // A catch-all for the whole fixture sits in the media layer while the format layer names one directory
        // inside it. The deeper literal path wins, so a nested layer needs no exclusion written into its parent.
        var report = LayeringChecks.Check(await Analyzed.Value, new LayeringPolicy
        {
            Scope = ["src/**"],
            Layers =
            [
                new LayerRule("media", ["src/Fixture/"]),
                new LayerRule("format", ["src/Fixture/Formats/Nif/"])
            ]
        });

        Assert.Equal("format", report.Files.Single(file => file.File == FormatNif).Layer);
        Assert.Equal("media", report.Files.Single(file => file.File == MediaPixels).Layer);
        Assert.Empty(report.Issues);
    }

    /// <summary>Equally specific layer matches emit an ambiguity issue while retaining the first declared classification.</summary>
    [Fact]
    public async Task EquallySpecificPatternsInTwoLayersAreReportedRatherThanSilentlyResolved()
    {
        var report = LayeringChecks.Check(await Analyzed.Value, new LayeringPolicy
        {
            Scope = [MediaPixels],
            Layers = [new LayerRule("first", ["src/Fixture/Media/"]), new LayerRule("second", ["src/Fixture/Media/"])]
        });

        Assert.Contains(report.Issues,
            issue => issue.StartsWith(MediaPixels, StringComparison.Ordinal)
                     && issue.Contains("more than one layer", StringComparison.Ordinal));
        Assert.Equal("first", report.Files.Single().Layer);
    }

    /// <summary>Unclassified scoped files are listed and become issues only when complete classification is required.</summary>
    [Fact]
    public async Task AFileNoLayerClaimsIsReportedAndOnlyGatesWhenThePolicyAsks()
    {
        var inventory = await Analyzed.Value;
        var reported = LayeringChecks.Check(inventory, Policy());

        Assert.Contains(Loose, reported.UnclassifiedFiles);
        Assert.Empty(reported.Issues);

        var required = LayeringChecks.Check(inventory, Policy() with { RequireEveryScopedFileClassified = true });
        Assert.Contains(required.Issues, issue => issue.StartsWith(Loose, StringComparison.Ordinal));
    }

    /// <summary>Files outside the configured scope are excluded from classification and both ends of dependency verdicts.</summary>
    [Fact]
    public async Task ScopeExcludesAFileFromJudgementInBothDirections()
    {
        var report = LayeringChecks.Check(await Analyzed.Value,
            Policy() with { Scope = ["src/Fixture/Formats/**", "src/Fixture/Games/**"] });

        Assert.DoesNotContain(report.Files, file => file.File == MediaInverted);
        Assert.DoesNotContain(Crossings(report),
            crossing => crossing.Contains("/Media/", StringComparison.Ordinal));
    }

    /// <summary>
    ///     The report exposes dependency counts, external-call exclusions, reflection limits and source-inventory
    ///     completeness.
    /// </summary>
    [Fact]
    public async Task TheReportStatesWhatItJudgedAndWhatItCouldNotSee()
    {
        var report = LayeringChecks.Check(await Analyzed.Value, Policy());

        // A judgement whose coverage is not a number is a judgement nobody can check.
        Assert.True(report.EdgeCensus["dependenciesJudged"] > 0);
        Assert.True(report.EdgeCensus["callEdges"] > 0);
        Assert.True(report.EdgeCensus["typeSignatureEdges"] > 0);
        Assert.True(report.EdgeCensus.ContainsKey("callEdgesLeavingAuthoredSource"),
            "Calls into the framework must be counted as set aside, not quietly dropped.");
        Assert.Contains(report.Limitations,
            limitation => limitation.Contains("Reflection", StringComparison.Ordinal));
        Assert.True(report.CompleteSourceInventory);
        Assert.Equal(["media", "format", "game-adapter"], report.Layers);
    }

    /// <summary>Dependencies within one file are counted separately and never reported as layer violations.</summary>
    [Fact]
    public async Task ADependencyInsideOneFileIsNotALayerQuestion()
    {
        var report = LayeringChecks.Check(await Analyzed.Value, Policy());

        Assert.True(report.EdgeCensus["dependenciesWithinOneFile"] > 0);
        Assert.DoesNotContain(report.Violations, violation => violation.FromFile == violation.ToFile);
    }

    /// <summary>Policies with fewer than two layers are rejected with the required layer-count diagnostic.</summary>
    /// <param name="layers">Number of layers in the deliberately invalid policy.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ALayeringThatCannotExpressAnOrderIsRejected(int layers)
    {
        var policy = new LayeringPolicy
        {
            Layers = Enumerable.Range(0, layers).Select(index => new LayerRule($"layer{index}", ["src/"])).ToArray()
        };

        Assert.Contains("at least two layers",
            Assert.Throws<InvalidDataException>(() => LayeringChecks.Check(new SourceInventory(), policy)).Message,
            StringComparison.Ordinal);
    }

    /// <summary>Duplicate layer names are rejected rather than assigning an ambiguous dependency rank.</summary>
    [Fact]
    public void ADuplicateLayerNameIsRejectedBecauseItsRankWouldBeAmbiguous()
    {
        var policy = new LayeringPolicy
        {
            Layers = [new LayerRule("same", ["src/a/"]), new LayerRule("same", ["src/b/"])]
        };

        Assert.Contains("unique nonempty layer name",
            Assert.Throws<InvalidDataException>(() => LayeringChecks.Check(new SourceInventory(), policy)).Message,
            StringComparison.Ordinal);
    }

    /// <summary>A layer without a source-path pattern is rejected before graph evaluation.</summary>
    [Fact]
    public void ALayerWithNoPatternIsRejected()
    {
        var policy = new LayeringPolicy
        {
            Layers = [new LayerRule("media", ["src/a/"]), new LayerRule("format", [])]
        };

        Assert.Contains("at least one nonempty path pattern",
            Assert.Throws<InvalidDataException>(() => LayeringChecks.Check(new SourceInventory(), policy)).Message,
            StringComparison.Ordinal);
    }

    /// <summary>An allowance without a substantive recorded reason is rejected before it can hide a dependency.</summary>
    [Fact]
    public void AnAllowanceWithoutAReasonIsRejectedRatherThanAccepted()
    {
        // An unreasoned allowance is exactly the thing this rule exists to prevent: a crossing that stopped
        // being reported without anyone recording why it was accepted.
        var policy = Policy(allowances: [new LayerAllowance("src/a/**", "src/b/**", "   ")]);

        Assert.Contains("recorded reason",
            Assert.Throws<InvalidDataException>(() => LayeringChecks.Check(new SourceInventory(), policy)).Message,
            StringComparison.Ordinal);
    }
}
