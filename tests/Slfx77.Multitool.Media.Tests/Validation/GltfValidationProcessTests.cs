using System.Text;
using Slfx77.Multitool.Media.Validation;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Validation;

/// <summary>Runs fake validators through the real process path: literal arguments, reports, cancellation and staging.</summary>
public sealed class GltfValidationProcessTests
{
    private const string CleanReport = """
                                       {"uri":"asset.glb","validatorVersion":"2.0.0-dev.3.10","issues":{"numErrors":0,"numWarnings":0,"numInfos":0,
                                       "numHints":0,"messages":[],"truncated":false}}
                                       """;

    private const string ErrorReport = """
                                       {"uri":"asset.glb","validatorVersion":"2.0.0-dev.3.10","issues":{"numErrors":1,"numWarnings":0,"numInfos":0,
                                       "numHints":0,"messages":[{"code":"GLB_UNEXPECTED_END_OF_CHUNK_DATA","message":"Unexpected end of chunk data.",
                                       "severity":0,"offset":40}],"truncated":false}}
                                       """;

    /// <summary>The validator receives exactly -o and the full path as two literal arguments, with no quoting added.</summary>
    [Fact]
    public async Task ValidatorReceivesExactlyTheOutputFlagAndTheFullPath()
    {
        using var tree = new GltfValidatorTestTree();
        var fake = await tree.CreateFakeAsync("validator", new GltfValidatorFakeBehavior(CleanReport));
        // Windows forbids a double quote in a file name, so that case is covered by the next test's literal argument.
        var name = OperatingSystem.IsWindows()
            ? "asset with spaces 'q' & %v% ^c;d.glb"
            : "asset with spaces \"q\" 'r' \\ $v & c;d.glb";
        var directory = Path.Combine(tree.Root, "assets dir");
        Directory.CreateDirectory(directory);
        var asset = Path.Combine(directory, name);
        await File.WriteAllBytesAsync(asset, new byte[] { 1, 2, 3 }, TestContext.Current.CancellationToken);

        var report =
            await KhronosGltfValidator.ValidateFileAsync(Location(fake), asset, TestContext.Current.CancellationToken);
        Assert.Equal(new[] { "-o", asset }, GltfValidatorTestTree.ReadArguments(fake));
        Assert.True(report.Passes(GltfValidationPolicy.ErrorsAndWarningsFail));
    }

    /// <summary>A path argument containing spaces, a double quote and backslashes reaches the child unchanged.</summary>
    [Fact]
    public async Task ArgumentWithADoubleQuoteIsPassedLiterally()
    {
        using var tree = new GltfValidatorTestTree();
        var fake = await tree.CreateFakeAsync("validator", new GltfValidatorFakeBehavior(CleanReport));
        var argument = Path.Combine(tree.Root, "a \"quoted\" name\\\\ with \\\"escapes\\ .glb");
        await KhronosGltfValidator.RunAsync(Location(fake), argument, TestContext.Current.CancellationToken);
        Assert.Equal(new[] { "-o", argument }, GltfValidatorTestTree.ReadArguments(fake));
    }

    /// <summary>Validation errors are a report with a nonzero exit code, not an exception.</summary>
    [Fact]
    public async Task ValidationErrorsAreReportedNotThrown()
    {
        using var tree = new GltfValidatorTestTree();
        var fake = await tree.CreateFakeAsync("validator", new GltfValidatorFakeBehavior(
            ErrorReport, "Errors: 1, Warnings: 0", 1));
        var report = await KhronosGltfValidator.ValidateBytesAsync(Location(fake), new byte[] { 1, 2, 3 },
            TestContext.Current.CancellationToken);
        Assert.Equal(1, report.ExitCode);
        Assert.Equal(1, report.NumErrors);
        Assert.Contains("Errors: 1", report.StandardError, StringComparison.Ordinal);
        Assert.False(report.Passes(GltfValidationPolicy.ErrorsFail));
    }

    /// <summary>A run that prints no report is an infrastructure error carrying the validator's stderr.</summary>
    [Fact]
    public async Task RunWithoutAReportIsAnInfrastructureError()
    {
        using var tree = new GltfValidatorTestTree();
        var fake = await tree.CreateFakeAsync("validator", new GltfValidatorFakeBehavior(
            StandardError: "asset.glb cannot be loaded - synthetic failure.", ExitCode: 1));
        var asset = Path.Combine(tree.Root, "asset.glb");
        await File.WriteAllBytesAsync(asset, new byte[] { 1 }, TestContext.Current.CancellationToken);
        var error = await Assert.ThrowsAsync<InvalidDataException>(() =>
            KhronosGltfValidator.ValidateFileAsync(Location(fake), asset, TestContext.Current.CancellationToken));
        Assert.Contains("synthetic failure", error.Message, StringComparison.Ordinal);
    }

    /// <summary>Caller cancellation is the only deadline: it keeps the caller's token and ends the validator.</summary>
    [Fact]
    public async Task CancellationEndsTheValidator()
    {
        using var tree = new GltfValidatorTestTree();
        var fake = await tree.CreateFakeAsync("validator", new GltfValidatorFakeBehavior(Sleep: true));
        var asset = Path.Combine(tree.Root, "asset.glb");
        await File.WriteAllBytesAsync(asset, new byte[] { 1 }, TestContext.Current.CancellationToken);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var operation = KhronosGltfValidator.ValidateFileAsync(Location(fake), asset, cancellation.Token);
        var processId = await GltfValidatorTestTree.WaitForProcessIdAsync(fake, TimeSpan.FromSeconds(25));
        Assert.NotNull(processId);
        Assert.False(operation.IsCompleted);
        await cancellation.CancelAsync();
        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => operation);
        Assert.Equal(cancellation.Token, error.CancellationToken);
        GltfValidatorTestTree.AssertProcessEnded(processId.Value);
    }

    /// <summary>Bytes are staged as a private .glb holding exactly those bytes, which is removed afterwards.</summary>
    [Fact]
    public async Task ValidateBytesStagesAGlbAndRemovesIt()
    {
        using var tree = new GltfValidatorTestTree();
        var fake = await tree.CreateFakeAsync("validator", new GltfValidatorFakeBehavior(
            CleanReport, CaptureInput: true));
        var glb = Encoding.ASCII.GetBytes("glTF synthetic payload");
        var report =
            await KhronosGltfValidator.ValidateBytesAsync(Location(fake), glb, TestContext.Current.CancellationToken);
        Assert.True(report.Passes(GltfValidationPolicy.ErrorsFail));
        var arguments = GltfValidatorTestTree.ReadArguments(fake);
        Assert.Equal("-o", arguments[0]);
        Assert.EndsWith(".glb", arguments[1], StringComparison.Ordinal);
        Assert.True(Path.IsPathFullyQualified(arguments[1]));
        Assert.Equal(glb, GltfValidatorTestTree.ReadReceivedInput(fake));
        AssertStagingRemoved(arguments[1]);
    }

    /// <summary>The staged file is removed when the run fails.</summary>
    [Fact]
    public async Task ValidateBytesRemovesItsStagedFileOnFailure()
    {
        using var tree = new GltfValidatorTestTree();
        var fake = await tree.CreateFakeAsync("validator", new GltfValidatorFakeBehavior(ExitCode: 2));
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            KhronosGltfValidator.ValidateBytesAsync(Location(fake), new byte[] { 1 },
                TestContext.Current.CancellationToken));
        AssertStagingRemoved(GltfValidatorTestTree.ReadArguments(fake)[1]);
    }

    /// <summary>The staged file is removed when the caller cancels.</summary>
    [Fact]
    public async Task ValidateBytesRemovesItsStagedFileOnCancellation()
    {
        using var tree = new GltfValidatorTestTree();
        var fake = await tree.CreateFakeAsync("validator", new GltfValidatorFakeBehavior(Sleep: true));
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var operation = KhronosGltfValidator.ValidateBytesAsync(Location(fake), new byte[] { 1 }, cancellation.Token);
        var processId = await GltfValidatorTestTree.WaitForProcessIdAsync(fake, TimeSpan.FromSeconds(25));
        Assert.NotNull(processId);
        await cancellation.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => operation);
        GltfValidatorTestTree.AssertProcessEnded(processId.Value);
        AssertStagingRemoved(GltfValidatorTestTree.ReadArguments(fake)[1]);
    }

    /// <summary>Invalid locations and assets are rejected before any process starts.</summary>
    [Fact]
    public async Task InvalidRequestsAreRejectedBeforeLaunch()
    {
        using var tree = new GltfValidatorTestTree();
        var fake = await tree.CreateFakeAsync("validator", new GltfValidatorFakeBehavior(CleanReport));
        var asset = Path.Combine(tree.Root, "asset.glb");
        await File.WriteAllBytesAsync(asset, new byte[] { 1 }, TestContext.Current.CancellationToken);
        var token = TestContext.Current.CancellationToken;
        await Assert.ThrowsAsync<ArgumentException>(() =>
            KhronosGltfValidator.ValidateFileAsync(Location("relative/gltf_validator"), asset, token));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            KhronosGltfValidator.ValidateBytesAsync(Location("relative/gltf_validator"), new byte[] { 1 }, token));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            KhronosGltfValidator.ValidateFileAsync(Location(fake), Path.Combine(tree.Root, "asset.bin"), token));
        await Assert.ThrowsAsync<FileNotFoundException>(() =>
            KhronosGltfValidator.ValidateFileAsync(Location(fake), Path.Combine(tree.Root, "missing.glb"), token));
        Assert.Equal(0, GltfValidatorTestTree.RunCount(fake));
    }

    /// <summary>Wraps a fake as a located validator without a lookup.</summary>
    /// <param name="path">The fake's path.</param>
    /// <returns>A location the validation entry points accept.</returns>
    private static GltfValidatorLocation Location(string path)
    {
        return new GltfValidatorLocation(path, GltfValidatorSource.Explicit, "2.0.0-dev.3.10", new string('0', 64),
            true);
    }

    /// <summary>Asserts that a staged file and its private directory no longer exist.</summary>
    /// <param name="stagedPath">The path the fake received.</param>
    private static void AssertStagingRemoved(string stagedPath)
    {
        Assert.False(File.Exists(stagedPath), "The staged GLB was left behind.");
        Assert.False(Directory.Exists(Path.GetDirectoryName(stagedPath)),
            "The private staging directory was left behind.");
    }
}
