using Slfx77.Multitool.WinUI.Direct3D12.Shaders;
using Vortice.D3DCompiler;
using Vortice.Direct3D;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Exercises actual FXC callbacks and bytecode on Windows, with portable pre-compilation ownership checks.</summary>
public sealed class ShaderCompilerTests
{
    private const string WindowsReason = "Runtime HLSL compilation requires Windows D3DCompiler.";
    private const string ValidSource = "float4 main() : SV_Target { return float4(0.25, 0.5, 0.75, 1); }";
    private const string RootSource = "#include \"outer.hlsli\"\nfloat4 main() : SV_Target { return Shade(); }";

    /// <summary>Gets whether native compiler tests can execute on the current platform.</summary>
    public static bool IsWindows => OperatingSystem.IsWindows();

    /// <summary>Rejects cancellation before resolving any root or include, without disposing the borrowed provider.</summary>
    /// <param name="suppliedRoot">Whether the caller supplies root text instead of requesting root resolution.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PreCanceledCompilationDoesNotCallOrDisposeProvider(bool suppliedRoot)
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        using var provider = new ShaderCompilerSourceProvider((_, _) =>
            throw new InvalidOperationException("Canceled compilation must not resolve source."));
        var failure = Assert.Throws<OperationCanceledException>(() =>
        {
            if (suppliedRoot)
            {
                ShaderCompiler.CompileSource(new ShaderSource("root.hlsl", RootSource), "main", "ps_5_1",
                    provider, cancellationToken: cancellation.Token);
            }
            else
            {
                ShaderCompiler.Compile(provider, "root", "main", "ps_5_1", cancellationToken: cancellation.Token);
            }
        });
        Assert.Equal(cancellation.Token, failure.CancellationToken);
        Assert.Empty(provider.Calls);
        Assert.Equal(0, provider.DisposeCount);
    }

    /// <summary>Observes cancellation raised during root resolution before platform admission or native compilation.</summary>
    [Fact]
    public void ProviderCancellationDiscardsReturnedSourceBeforeCompilation()
    {
        using var cancellation = new CancellationTokenSource();
        using var provider = new ShaderCompilerSourceProvider((_, _) =>
        {
            cancellation.Cancel();
            return new ShaderSource("owned/root.hlsl", "not valid HLSL");
        });
        var failure = Assert.Throws<OperationCanceledException>(() => ShaderCompiler.Compile(provider,
            "root-alias", "main", "ps_5_1", cancellationToken: cancellation.Token));
        Assert.Equal(cancellation.Token, failure.CancellationToken);
        Assert.Equal(("root-alias", (string?)null), Assert.Single(provider.Calls));
        Assert.Equal(0, provider.DisposeCount);
    }

    /// <summary>Preserves a root-provider failure and leaves the borrowed provider available to its caller on every platform.</summary>
    [Fact]
    public void RootResolutionFailurePreservesExceptionAndProviderOwnership()
    {
        var missing = new FileNotFoundException("Fixture root is unavailable.", "missing-root.hlsl");
        var valid = new ShaderSource("owned/root.hlsl", ValidSource);
        using var provider = new ShaderCompilerSourceProvider((name, _) => name == "missing" ? throw missing : valid);
        Assert.Same(missing, Assert.Throws<FileNotFoundException>(() =>
            ShaderCompiler.Compile(provider, "missing", "main", "ps_5_1",
                cancellationToken: TestContext.Current.CancellationToken)));
        Assert.Equal(0, provider.DisposeCount);
        Assert.Same(valid, provider.Load("good", null));
        Assert.Equal(2, provider.Calls.Length);
    }

    /// <summary>Compiles nested virtual includes using returned canonical names, without assuming physical paths.</summary>
    /// <param name="suppliedRoot">Whether root text bypasses the provider while includes still use it.</param>
    [Theory(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    [InlineData(false)]
    [InlineData(true)]
    public void NestedIncludesReceiveCanonicalParents(bool suppliedRoot)
    {
        using var provider = CreateNestedProvider("0.25");
        var token = TestContext.Current.CancellationToken;
        var bytecode = suppliedRoot
            ? ShaderCompiler.CompileSource(new ShaderSource("virtual/root.hlsl", RootSource), "main", "ps_5_1",
                provider,
                cancellationToken: token)
            : ShaderCompiler.Compile(provider, "root-alias", "main", "ps_5_1", cancellationToken: token);
        AssertDxbc(bytecode);
        (string Name, string? Parent)[] expected = suppliedRoot
            ? [("outer.hlsli", "virtual/root.hlsl"), ("leaf.hlsli", "virtual/renamed/outer.hlsli")]
            :
            [
                ("root-alias", null), ("outer.hlsli", "virtual/root.hlsl"),
                ("leaf.hlsli", "virtual/renamed/outer.hlsli")
            ];
        Assert.Equal(expected, provider.Calls);
        Assert.Equal(0, provider.DisposeCount);
    }

    /// <summary>Macro values change executable output, while returned arrays remain independent across native calls.</summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void MacrosChangeBytecodeAndReturnedArraysAreOwned()
    {
        var source = new ShaderSource("macros.hlsl", "float4 main() : SV_Target { return float4(VALUE, 0, 0, 1); }");
        ShaderMacro[] lower = [new("VALUE", "0.25")];
        ShaderMacro[] higher = [new("VALUE", "0.75")];
        var token = TestContext.Current.CancellationToken;
        var first = ShaderCompiler.CompileSource(source, "main", "ps_5_1", macros: lower, cancellationToken: token);
        var different =
            ShaderCompiler.CompileSource(source, "main", "ps_5_1", macros: higher, cancellationToken: token);
        AssertDxbc(first);
        AssertDxbc(different);
        Assert.False(first.AsSpan().SequenceEqual(different));
        var retained = (byte[])first.Clone();
        Array.Clear(first);
        var repeated = ShaderCompiler.CompileSource(source, "main", "ps_5_1", macros: lower, cancellationToken: token);
        Assert.Equal(retained, repeated);
        Assert.NotSame(first, repeated);
        AssertDxbc(different);
    }

    /// <summary>Compiles all root bytes after multibyte UTF-8 text and produces the same program when only a comment changes.</summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void MultibyteRootCommentDoesNotTruncateShaderSource()
    {
        var ascii = new ShaderSource("encoded-root.hlsl", "// cafe Japanese palette naive\n" + ValidSource);
        var utf8 = new ShaderSource("encoded-root.hlsl", "// café 日本語 naïve\n" + ValidSource);
        var token = TestContext.Current.CancellationToken;
        var expected = ShaderCompiler.CompileSource(ascii, "main", "ps_5_1", cancellationToken: token);
        var actual = ShaderCompiler.CompileSource(utf8, "main", "ps_5_1", cancellationToken: token);
        AssertDxbc(expected);
        AssertDxbc(actual);
        Assert.Equal(expected, actual);
    }

    /// <summary>
    ///     Default flags permit an unbounded descriptor array declared only in an include; explicit caller flags remain
    ///     exact.
    /// </summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void UnboundedDescriptorTableInIncludeUsesUnconditionalDefaultFlag()
    {
        using var provider = new ShaderCompilerSourceProvider((name, parent) => (name, parent) switch
        {
            ("root", null) => new ShaderSource("virtual/unbounded.hlsl",
                "#include \"resources.hlsli\"\nfloat4 main(float4 p : SV_Position) : SV_Target { return Images[(uint)p.x].Load(int3(0, 0, 0)); }"),
            ("resources.hlsli", "virtual/unbounded.hlsl") => new ShaderSource("virtual/resources.hlsli",
                "Texture2D<float4> Images[] : register(t0);"),
            _ => throw new FileNotFoundException("Unexpected shader request.", name)
        });
        var token = TestContext.Current.CancellationToken;
        AssertDxbc(ShaderCompiler.Compile(provider, "root", "main", "ps_5_1", cancellationToken: token));
        var failure = Assert.Throws<InvalidOperationException>(() =>
            ShaderCompiler.Compile(provider, "root", "main", "ps_5_1", flags: ShaderFlags.None,
                cancellationToken: token));
        Assert.Contains("unbounded", failure.Message, StringComparison.OrdinalIgnoreCase);
        AssertDxbc(ShaderCompiler.Compile(provider, "root", "main", "ps_5_1", cancellationToken: token));
        Assert.Equal(0, provider.DisposeCount);
    }

    /// <summary>
    ///     Overlapping native include callbacks keep their own parent identities and produce each caller's expected
    ///     program.
    /// </summary>
    /// <remarks>
    ///     Each concurrent root differs from its baseline, and from the other, only by a comment that is new in every run,
    ///     so neither request is answered from the process bytecode cache and both reach the native compiler; the
    ///     comment leaves the program unchanged. Near miss: with the baseline roots, both requests would be cache hits
    ///     whose include reloads meet at the barrier outside the native compiler.
    /// </remarks>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public async Task ConcurrentCompilationsKeepIndependentIncludeCallbacks()
    {
        using var baselineLeft = CreateNestedProvider("0.25");
        using var baselineRight = CreateNestedProvider("0.75");
        var token = TestContext.Current.CancellationToken;
        var expectedLeft =
            ShaderCompiler.Compile(baselineLeft, "root-alias", "main", "ps_5_1", cancellationToken: token);
        var expectedRight =
            ShaderCompiler.Compile(baselineRight, "root-alias", "main", "ps_5_1", cancellationToken: token);
        Assert.False(expectedLeft.AsSpan().SequenceEqual(expectedRight));
        using var callbacks = new Barrier(2);
        using var left = CreateNestedProvider("0.25", () => WaitForPeer(callbacks, token), UncachedRoot());
        using var right = CreateNestedProvider("0.75", () => WaitForPeer(callbacks, token), UncachedRoot());
        var before = ShaderCompiler.CacheStatistics;
        var leftTask = Task.Factory.StartNew(() => ShaderCompiler.Compile(left, "root-alias", "main", "ps_5_1",
            cancellationToken: token), token, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        var rightTask = Task.Factory.StartNew(() => ShaderCompiler.Compile(right, "root-alias", "main", "ps_5_1",
            cancellationToken: token), token, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        var results = await Task.WhenAll(leftTask, rightTask);
        Assert.True(ShaderCompiler.CacheStatistics.Compilations - before.Compilations >= 2,
            "Both concurrent requests must run the native compiler.");
        Assert.Equal(expectedLeft, results[0]);
        Assert.Equal(expectedRight, results[1]);
        Assert.Equal(baselineLeft.Calls, left.Calls);
        Assert.Equal(baselineRight.Calls, right.Calls);
        Assert.Equal(0, left.DisposeCount);
        Assert.Equal(0, right.DisposeCount);
    }

    /// <summary>
    ///     Preserves managed include errors and native diagnostics while a later compile through the same provider
    ///     succeeds.
    /// </summary>
    /// <param name="missingInclude">Whether failure comes from provider lookup rather than HLSL semantic validation.</param>
    [Theory(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    [InlineData(false)]
    [InlineData(true)]
    public void FailedCompilationRetainsDiagnosticsAndDoesNotPoisonNextCall(bool missingInclude)
    {
        var missing = new FileNotFoundException("Fixture include ownership failure.", "fault.hlsli");
        using var provider = new ShaderCompilerSourceProvider((name, parent) => (name, parent) switch
        {
            ("bad", null) => new ShaderSource("virtual/failure.hlsl", "#include \"fault.hlsli\"\n" + ValidSource),
            ("good", null) => new ShaderSource("virtual/good.hlsl", ValidSource),
            ("fault.hlsli", "virtual/failure.hlsl") => missingInclude
                ? throw missing
                : new ShaderSource("virtual/fault.hlsli", "float4 Broken() { return COMPILE_FAILURE_MARKER; }"),
            _ => throw new FileNotFoundException("Unexpected fixture request.", name)
        });
        var token = TestContext.Current.CancellationToken;
        var failure = Assert.Throws<InvalidOperationException>(() =>
            ShaderCompiler.Compile(provider, "bad", "main", "ps_5_1", cancellationToken: token));
        Assert.Contains("virtual/failure.hlsl", failure.Message, StringComparison.Ordinal);
        Assert.Contains("main/ps_5_1", failure.Message, StringComparison.Ordinal);
        if (missingInclude)
        {
            Assert.Same(missing, failure.InnerException);
            Assert.Contains("fault.hlsli", failure.Message, StringComparison.Ordinal);
        }
        else
        {
            Assert.Contains("COMPILE_FAILURE_MARKER", failure.Message, StringComparison.Ordinal);
        }

        Assert.Equal(0, provider.DisposeCount);
        AssertDxbc(ShaderCompiler.Compile(provider, "good", "main", "ps_5_1", cancellationToken: token));
        Assert.Equal(("good", (string?)null), provider.Calls[^1]);
        Assert.Equal(0, provider.DisposeCount);
    }

    /// <summary>Creates a virtual source tree whose canonical include names deliberately differ from directive operands.</summary>
    /// <param name="value">An invariant scalar HLSL literal distinguishing the compiled program.</param>
    /// <param name="onOuterInclude">
    ///     Optional concurrency gate executed whenever the outer include is loaded: inside the actual native include
    ///     callback when the request compiles, and while a request answered from the bytecode cache reloads its includes.
    /// </param>
    /// <param name="rootSource">The root text, or null for <see cref="RootSource" />.</param>
    /// <returns>A caller-owned provider with no filesystem dependencies.</returns>
    private static ShaderCompilerSourceProvider CreateNestedProvider(string value, Action? onOuterInclude = null,
        string? rootSource = null)
    {
        return new ShaderCompilerSourceProvider((name, parent) =>
        {
            if (name == "root-alias" && parent is null)
            {
                return new ShaderSource("virtual/root.hlsl", rootSource ?? RootSource);
            }

            if (name == "outer.hlsli" && parent == "virtual/root.hlsl")
            {
                onOuterInclude?.Invoke();
                return new ShaderSource("virtual/renamed/outer.hlsli",
                    "#include \"leaf.hlsli\"\nfloat4 Shade() { return Color(); }");
            }

            if (name == "leaf.hlsli" && parent == "virtual/renamed/outer.hlsli")
            {
                return new ShaderSource("unrelated/color.hlsli",
                    "float4 Color() { return float4(" + value + ", 0, 0, 1); }");
            }

            throw new FileNotFoundException("The canonical include parent was not preserved: " + parent, name);
        });
    }

    /// <summary>Gives the root a trailing comment never compiled before, so the request misses the bytecode cache.</summary>
    /// <returns>The root text with the same program and a unique comment.</returns>
    private static string UncachedRoot()
    {
        return RootSource + "\n// concurrent " + Guid.NewGuid().ToString("N");
    }

    /// <summary>
    ///     Requires two compiler-owned callbacks to overlap, failing promptly instead of deadlocking on a shared callback
    ///     owner.
    /// </summary>
    /// <param name="barrier">The two-compilation rendezvous.</param>
    /// <param name="token">The test runner's cancellation lifetime.</param>
    private static void WaitForPeer(Barrier barrier, CancellationToken token)
    {
        if (!barrier.SignalAndWait(TimeSpan.FromSeconds(15), token))
        {
            throw new TimeoutException("Independent native compiler callbacks did not overlap.");
        }
    }

    /// <summary>Checks the native result's container signature and nonempty payload without prescribing optimizer bytes.</summary>
    /// <param name="bytecode">The independently owned native output.</param>
    private static void AssertDxbc(byte[] bytecode)
    {
        Assert.True(bytecode.Length > 32);
        Assert.True(bytecode.AsSpan(0, 4).SequenceEqual("DXBC"u8));
    }
}
