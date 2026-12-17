// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Slfx77.Multitool.WinUI.Direct3D12.Shaders;
using Vortice.D3DCompiler;
using Vortice.Direct3D;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Proves which requests the in-memory bytecode cache answers from memory, using a stand-in compiler.</summary>
/// <remarks>
///     <see cref="ShaderBytecodeFakeCompiler" /> reads what the native compiler reads and spells it all out, so two
///     requests give equal bytes only when every input is equal.
/// </remarks>
public sealed class ShaderBytecodeCacheTests
{
    private const string RootName = ShaderBytecodeRequest.RootName;
    private const string OuterName = "virtual/renamed/outer.hlsli";

    /// <summary>Gets whether the native HLSL compiler can run.</summary>
    public static bool IsWindows => OperatingSystem.IsWindows();

    /// <summary>An identical request skips the compiler and receives exactly the bytes a fresh compilation gives.</summary>
    [Fact]
    public void IdenticalRequestIsAnsweredFromMemoryWithFreshCompilerBytes()
    {
        var token = TestContext.Current.CancellationToken;
        var compiler = new ShaderBytecodeFakeCompiler();
        var cache = new ShaderBytecodeCache(compiler.Compile);
        var request = ShaderBytecodeRequest.Baseline;
        using var provider = CreateProvider(Tree());
        var first = request.Run(cache, provider, token);
        var second = request.Run(cache, provider, token);
        Assert.Equal(1, compiler.Calls);
        Assert.Equal(first, second);
        Assert.NotSame(first, second);
        using var fresh = CreateProvider(Tree());
        Assert.Equal(request.Fresh(fresh), second);
        Assert.Equal(new ShaderBytecodeCacheStatistics(1, 1, 1, first.Length), cache.Statistics);
    }

    /// <summary>A change to any one input of the request compiles again, and both programs stay kept.</summary>
    /// <param name="change">The single input that differs from the baseline request.</param>
    [Theory]
    [InlineData("text")]
    [InlineData("text-same-length")]
    [InlineData("name")]
    [InlineData("entry")]
    [InlineData("profile")]
    [InlineData("flags")]
    [InlineData("macro-name")]
    [InlineData("macro-value")]
    [InlineData("macro-order")]
    [InlineData("macro-count")]
    [InlineData("macro-none")]
    public void EachRequestInputSelectsItsOwnBytecode(string change)
    {
        var token = TestContext.Current.CancellationToken;
        var compiler = new ShaderBytecodeFakeCompiler();
        var cache = new ShaderBytecodeCache(compiler.Compile);
        using var provider = CreateProvider(Tree());
        var baseline = ShaderBytecodeRequest.Baseline;
        var changed = Change(baseline, change);
        var first = baseline.Run(cache, provider, token);
        var second = changed.Run(cache, provider, token);
        Assert.Equal(2, compiler.Calls);
        Assert.False(first.AsSpan().SequenceEqual(second));
        using var fresh = CreateProvider(Tree());
        Assert.Equal(changed.Fresh(fresh), second);
        Assert.Equal(first, baseline.Run(cache, provider, token));
        Assert.Equal(second, changed.Run(cache, provider, token));
        Assert.Equal(2, compiler.Calls);
        Assert.Equal(2, cache.Statistics.Entries);
    }

    /// <summary>A nested include whose text or canonical name changes compiles again; each variant stays kept.</summary>
    [Fact]
    public void IncludeTextOrCanonicalNameChangeCompilesAgainAndKeepsEachVariant()
    {
        var token = TestContext.Current.CancellationToken;
        var compiler = new ShaderBytecodeFakeCompiler();
        var cache = new ShaderBytecodeCache(compiler.Compile);
        var request = ShaderBytecodeRequest.Baseline;
        Dictionary<string, ShaderSource>[] trees =
        [
            Tree(), Tree(LeafText(2)), Tree(leafName: "virtual/elsewhere/leaf.hlsli"),
            Tree(outerName: "virtual/elsewhere/outer.hlsli")
        ];
        var results = new byte[trees.Length][];
        for (var index = 0; index < trees.Length; index++)
        {
            using var provider = CreateProvider(trees[index]);
            results[index] = request.Run(cache, provider, token);
            using var fresh = CreateProvider(trees[index]);
            Assert.Equal(request.Fresh(fresh), results[index]);
            Assert.Equal(index + 1, compiler.Calls);
        }

        Assert.Equal(trees.Length,
            results.Select(result => Convert.ToHexString(result)).Distinct(StringComparer.Ordinal).Count());
        for (var index = 0; index < trees.Length; index++)
        {
            using var provider = CreateProvider(trees[index]);
            Assert.Equal(results[index], request.Run(cache, provider, token));
        }

        Assert.Equal(trees.Length, compiler.Calls);
        Assert.Equal(trees.Length, cache.Statistics.Entries);
    }

    /// <summary>An include that fails to load reaches the caller unchanged, before and after a success is kept.</summary>
    [Fact]
    public void IncludeLoadFailurePropagatesAndIsNotKept()
    {
        var token = TestContext.Current.CancellationToken;
        var compiler = new ShaderBytecodeFakeCompiler();
        var cache = new ShaderBytecodeCache(compiler.Compile);
        var request = ShaderBytecodeRequest.Baseline;
        var tree = Tree();
        var missing = new FileNotFoundException("Fixture include is unavailable.", "leaf.hlsli");

        ShaderCompilerSourceProvider Failing()
        {
            return new ShaderCompilerSourceProvider((name, _) => name == "leaf.hlsli" ? throw missing : tree[name]);
        }

        using (var failing = Failing())
        {
            Assert.Same(missing, Assert.Throws<FileNotFoundException>(() => request.Run(cache, failing, token)));
        }

        Assert.Equal(0, cache.Statistics.Entries);
        using var working = CreateProvider(tree);
        var kept = request.Run(cache, working, token);
        Assert.Equal(2, compiler.Calls);
        using (var failing = Failing())
        {
            Assert.Same(missing, Assert.Throws<FileNotFoundException>(() => request.Run(cache, failing, token)));
        }

        Assert.Equal(3, compiler.Calls);
        Assert.Equal(1, cache.Statistics.Entries);
        Assert.Equal(kept, request.Run(cache, working, token));
        Assert.Equal(3, compiler.Calls);
    }

    /// <summary>A failed compilation is never kept, so the same request runs the compiler again.</summary>
    [Fact]
    public void CompilationFailureIsNeverKept()
    {
        var token = TestContext.Current.CancellationToken;
        var compiler = new ShaderBytecodeFakeCompiler();
        var cache = new ShaderBytecodeCache(compiler.Compile);
        var failing = ShaderBytecodeRequest.Baseline with { Source = new ShaderSource(RootName, "FAIL") };
        Assert.Throws<InvalidOperationException>(() => failing.Run(cache, null, token));
        Assert.Throws<InvalidOperationException>(() => failing.Run(cache, null, token));
        Assert.Equal(2, compiler.Calls);
        Assert.Equal(new ShaderBytecodeCacheStatistics(0, 0, 0, 0), cache.Statistics);
    }

    /// <summary>No caller can change the kept bytes through an array it received, from a miss or from a hit.</summary>
    [Fact]
    public void ReturnedArraysCannotChangeKeptBytecode()
    {
        var token = TestContext.Current.CancellationToken;
        var compiler = new ShaderBytecodeFakeCompiler();
        var cache = new ShaderBytecodeCache(compiler.Compile);
        var request = ShaderBytecodeRequest.Baseline;
        using var provider = CreateProvider(Tree());
        var first = request.Run(cache, provider, token);
        var expected = (byte[])first.Clone();
        Array.Clear(first);
        var second = request.Run(cache, provider, token);
        Assert.Equal(expected, second);
        Array.Fill(second, (byte)0xFF);
        var third = request.Run(cache, provider, token);
        Assert.Equal(expected, third);
        Assert.NotSame(second, third);
        Assert.Equal(1, compiler.Calls);
    }

    /// <summary>A request without a provider matches an include-free program, never one that loaded includes.</summary>
    [Fact]
    public void RequestWithoutProviderMatchesOnlyIncludeFreeEntries()
    {
        var token = TestContext.Current.CancellationToken;
        var compiler = new ShaderBytecodeFakeCompiler();
        var cache = new ShaderBytecodeCache(compiler.Compile);
        using var provider = CreateProvider(Tree());
        var plain = ShaderBytecodeRequest.Baseline with
        {
            Source = new ShaderSource("virtual/plain.hlsl", "float4 main() { }")
        };
        var kept = plain.Run(cache, provider, token);
        Assert.Equal(kept, plain.Run(cache, null, token));
        Assert.Equal(1, compiler.Calls);
        ShaderBytecodeRequest.Baseline.Run(cache, provider, token);
        Assert.Throws<InvalidOperationException>(() => ShaderBytecodeRequest.Baseline.Run(cache, null, token));
        Assert.Equal(3, compiler.Calls);
        Assert.Equal(2, cache.Statistics.Entries);
    }

    /// <summary>Checking kept programs and compiling after a mismatch ask the provider once per include and parent.</summary>
    [Fact]
    public void ProviderAnswersEachIncludeOncePerRequest()
    {
        var token = TestContext.Current.CancellationToken;
        var compiler = new ShaderBytecodeFakeCompiler();
        var cache = new ShaderBytecodeCache(compiler.Compile);
        var request = ShaderBytecodeRequest.Baseline;
        var tree = Tree();
        tree["outer.hlsli"] = new ShaderSource(OuterName,
            "#include \"leaf.hlsli\"\n#include \"leaf.hlsli\"\nfloat4 Shade() { return Color(); }");
        (string Name, string? Parent)[] expected = [("outer.hlsli", RootName), ("leaf.hlsli", OuterName)];
        for (var round = 0; round < 3; round++)
        {
            if (round == 2)
            {
                tree["leaf.hlsli"] = new ShaderSource("virtual/leaf.hlsli", LeafText(7));
            }

            using var provider = CreateProvider(tree);
            request.Run(cache, provider, token);
            Assert.Equal(expected, provider.Calls);
        }

        Assert.Equal(2, compiler.Calls);
    }

    /// <summary>Two requests that both miss compile at the same time; both get correct bytes and one copy is kept.</summary>
    /// <returns>The asynchronous test.</returns>
    [Fact]
    public async Task ConcurrentIdenticalRequestsReturnCorrectBytesAndKeepOneEntry()
    {
        var token = TestContext.Current.CancellationToken;
        using var overlap = new Barrier(2);
        var compiler = new ShaderBytecodeFakeCompiler { OnCompile = () => WaitForPeer(overlap, token) };
        var cache = new ShaderBytecodeCache(compiler.Compile);
        var request = ShaderBytecodeRequest.Baseline;
        var tree = Tree();
        using var left = CreateProvider(tree);
        using var right = CreateProvider(tree);
        var leftTask = Task.Factory.StartNew(() => request.Run(cache, left, token), token,
            TaskCreationOptions.LongRunning, TaskScheduler.Default);
        var rightTask = Task.Factory.StartNew(() => request.Run(cache, right, token), token,
            TaskCreationOptions.LongRunning, TaskScheduler.Default);
        var results = await Task.WhenAll(leftTask, rightTask);
        using var fresh = CreateProvider(tree);
        var expected = request.Fresh(fresh);
        Assert.Equal(expected, results[0]);
        Assert.Equal(expected, results[1]);
        Assert.Equal(2, compiler.Calls);
        Assert.Equal(1, cache.Statistics.Entries);
        var answers = new byte[32][];
        Parallel.For(0, answers.Length, new ParallelOptions { CancellationToken = token }, index =>
        {
            using var provider = CreateProvider(tree);
            answers[index] = request.Run(cache, provider, token);
        });
        Assert.All(answers, answer => Assert.Equal(expected, answer));
        Assert.Equal(new ShaderBytecodeCacheStatistics(2, answers.Length, 1, expected.Length), cache.Statistics);
    }

    /// <summary>Past the capacity, the least recently used programs leave first.</summary>
    [Fact]
    public void LeastRecentlyUsedEntriesLeaveFirst()
    {
        var calls = 0;
        var cache = new ShaderBytecodeCache((_, entryPoint, _, _, _, _, _) =>
        {
            calls++;
            return Enumerable.Repeat((byte)entryPoint[0], 100).ToArray();
        }, 300);

        void Run(string entryPoint)
        {
            cache.GetOrCompile(new ShaderSource("virtual/plain.hlsl", "text"), entryPoint, "ps_5_1", null, [],
                ShaderFlags.None, TestContext.Current.CancellationToken);
        }

        Run("a");
        Run("b");
        Run("c");
        Run("a");
        Assert.Equal(3, calls);
        Run("d");
        Assert.Equal(4, calls);
        Assert.Equal(new ShaderBytecodeCacheStatistics(4, 1, 3, 300), cache.Statistics);
        Run("a");
        Run("c");
        Run("d");
        Assert.Equal(4, calls);
        Run("b");
        Assert.Equal(5, calls);
        Run("a");
        Assert.Equal(6, calls);
    }

    /// <summary>One request identity keeps a bounded number of include variants; the oldest leaves first.</summary>
    [Fact]
    public void IncludeVariantsPerKeyAreBounded()
    {
        var token = TestContext.Current.CancellationToken;
        var compiler = new ShaderBytecodeFakeCompiler();
        var cache = new ShaderBytecodeCache(compiler.Compile);
        var request = ShaderBytecodeRequest.Baseline;

        (string Name, string? Parent)[] RunVariant(int variant)
        {
            using var provider = CreateProvider(Tree(LeafText(variant)));
            request.Run(cache, provider, token);
            return provider.Calls;
        }

        for (var variant = 0; variant <= ShaderBytecodeCache.VariantsPerKey; variant++)
        {
            RunVariant(variant);
        }

        Assert.Equal(ShaderBytecodeCache.VariantsPerKey + 1, compiler.Calls);
        Assert.Equal(ShaderBytecodeCache.VariantsPerKey, cache.Statistics.Entries);
        Assert.Equal(2, RunVariant(ShaderBytecodeCache.VariantsPerKey).Length);
        Assert.Equal(ShaderBytecodeCache.VariantsPerKey + 1, compiler.Calls);
        RunVariant(0);
        RunVariant(1);
        Assert.Equal(ShaderBytecodeCache.VariantsPerKey + 3, compiler.Calls);
        RunVariant(3);
        Assert.Equal(ShaderBytecodeCache.VariantsPerKey + 3, compiler.Calls);
    }

    /// <summary>A program larger than the whole capacity is returned but never kept.</summary>
    [Fact]
    public void BytecodeLargerThanCapacityIsNotKept()
    {
        var calls = 0;
        var cache = new ShaderBytecodeCache((_, _, _, _, _, _, _) =>
        {
            calls++;
            return new byte[11];
        }, 10);
        var source = new ShaderSource("virtual/plain.hlsl", "text");
        var token = TestContext.Current.CancellationToken;
        Assert.Equal(11, cache.GetOrCompile(source, "main", "ps_5_1", null, [], ShaderFlags.None, token).Length);
        Assert.Equal(11, cache.GetOrCompile(source, "main", "ps_5_1", null, [], ShaderFlags.None, token).Length);
        Assert.Equal(2, calls);
        Assert.Equal(new ShaderBytecodeCacheStatistics(2, 0, 0, 0), cache.Statistics);
    }

    /// <summary>The cache requires a compilation function and a positive capacity.</summary>
    [Fact]
    public void ConstructorRejectsMissingCompilerOrCapacity()
    {
        Assert.Throws<ArgumentNullException>(() => new ShaderBytecodeCache(null!));
        var compiler = new ShaderBytecodeFakeCompiler();
        Assert.Throws<ArgumentOutOfRangeException>(() => new ShaderBytecodeCache(compiler.Compile, 0));
    }

    /// <summary>The native compiler's own repeated request is answered from memory with identical bytes.</summary>
    [Fact(Skip = "Requires the Windows HLSL compiler.", SkipUnless = nameof(IsWindows))]
    public void NativeCompilerAnswersRepeatedRequestFromMemory()
    {
        var token = TestContext.Current.CancellationToken;
        var marker = Guid.NewGuid().ToString("N");
        var source = new ShaderSource("virtual/cached-" + marker + ".hlsl",
            "// " + marker + "\n#include \"value.hlsli\"\nfloat4 main() : SV_Target { return float4(Value, 0, 0, 1); }");
        var value = "static const float Value = 0.25;";
        using var provider = new ShaderCompilerSourceProvider((name, _) => name == "value.hlsli"
            ? new ShaderSource("virtual/value.hlsli", value)
            : throw new FileNotFoundException("Unexpected fixture include.", name));
        var before = ShaderCompiler.CacheStatistics;
        var first = ShaderCompiler.CompileSource(source, "main", "ps_5_1", provider, cancellationToken: token);
        var compiled = ShaderCompiler.CacheStatistics;
        var second = ShaderCompiler.CompileSource(source, "main", "ps_5_1", provider, cancellationToken: token);
        var answered = ShaderCompiler.CacheStatistics;
        Assert.Equal(first, second);
        Assert.NotSame(first, second);
        Assert.True(compiled.Compilations > before.Compilations);
        Assert.True(answered.Hits > compiled.Hits);
        value = "static const float Value = 0.75;";
        var changed = ShaderCompiler.CompileSource(source, "main", "ps_5_1", provider, cancellationToken: token);
        Assert.False(first.AsSpan().SequenceEqual(changed));
        Assert.Equal("DXBC"u8.ToArray(), changed[..4]);
    }

    /// <summary>Builds a provider over a fixed table of include names, recording every call.</summary>
    /// <param name="tree">Sources by include operand; the including source is recorded, not used.</param>
    /// <returns>A provider the caller disposes.</returns>
    private static ShaderCompilerSourceProvider CreateProvider(Dictionary<string, ShaderSource> tree)
    {
        return new ShaderCompilerSourceProvider((name, _) => tree.TryGetValue(name, out var source)
            ? source
            : throw new FileNotFoundException("Unexpected fixture include.", name));
    }

    /// <summary>Builds the two-level include tree the baseline root asks for.</summary>
    /// <param name="leafText">The innermost include's text.</param>
    /// <param name="leafName">The innermost include's canonical name.</param>
    /// <param name="outerName">The outer include's canonical name, which the leaf request names as its parent.</param>
    /// <returns>Sources by include operand.</returns>
    private static Dictionary<string, ShaderSource> Tree(string? leafText = null,
        string leafName = "virtual/leaf.hlsli", string outerName = OuterName)
    {
        return new Dictionary<string, ShaderSource>(StringComparer.Ordinal)
        {
            ["outer.hlsli"] = new(outerName, "#include \"leaf.hlsli\"\nfloat4 Shade() { return Color(); }"),
            ["leaf.hlsli"] = new(leafName, leafText ?? LeafText(1))
        };
    }

    /// <summary>Gives the leaf include a distinct text per number.</summary>
    /// <param name="value">The number the leaf returns.</param>
    /// <returns>The leaf text.</returns>
    private static string LeafText(int value)
    {
        return string.Create(CultureInfo.InvariantCulture, $"float4 Color() {{ return {value}; }}");
    }

    /// <summary>Applies one named change to a request.</summary>
    /// <param name="request">The baseline request.</param>
    /// <param name="change">The input to change.</param>
    /// <returns>A request differing in that input only.</returns>
    private static ShaderBytecodeRequest Change(ShaderBytecodeRequest request, string change)
    {
        var source = request.Source;
        return change switch
        {
            "text" => request with { Source = source with { Text = source.Text + "\n// changed" } },
            "text-same-length" => request with
            {
                Source = source with { Text = source.Text.Replace("Shade", "Shadf", StringComparison.Ordinal) }
            },
            "name" => request with { Source = source with { Name = "virtual/other.hlsl" } },
            "entry" => request with { EntryPoint = "other" },
            "profile" => request with { Profile = "ps_5_0" },
            "flags" => request with { Flags = ShaderFlags.None },
            "macro-name" => request with { Macros = [new ShaderMacro("C", "1"), new ShaderMacro("B", "2")] },
            "macro-value" => request with { Macros = [new ShaderMacro("A", "3"), new ShaderMacro("B", "2")] },
            "macro-order" => request with { Macros = [new ShaderMacro("B", "2"), new ShaderMacro("A", "1")] },
            "macro-count" => request with { Macros = [new ShaderMacro("A", "1")] },
            "macro-none" => request with { Macros = [] },
            _ => throw new ArgumentOutOfRangeException(nameof(change), change, "Unknown fixture change.")
        };
    }

    /// <summary>Holds both compilations inside the compiler until the other arrives, failing instead of hanging.</summary>
    /// <param name="barrier">The two-compilation rendezvous.</param>
    /// <param name="token">The test's cancellation.</param>
    private static void WaitForPeer(Barrier barrier, CancellationToken token)
    {
        if (!barrier.SignalAndWait(TimeSpan.FromSeconds(15), token))
        {
            throw new TimeoutException("The two compilations did not overlap.");
        }
    }
}
