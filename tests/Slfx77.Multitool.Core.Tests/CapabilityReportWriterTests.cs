// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Text.Json;
using Slfx77.Multitool.Core.Operations;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks executable-only capability reporting, invariant descriptor preservation and borrowed output ownership.</summary>
public sealed class CapabilityReportWriterTests
{
    /// <summary>
    ///     Reports only executable descriptors in ordinal order with exact strings, list order and culture-independent
    ///     JSON.
    /// </summary>
    [Fact]
    public async Task ReportPreservesExecutableDescriptorsAndInvariantOrdering()
    {
        var registry = new CapabilityRegistry();
        var handler = new ExecutableRegistryTestOperation((request, _) => Task.FromResult(request));
        registry.Register(Capability("A.descriptor-only"));
        registry.Register<object, object>(Capability("z"), handler);
        registry.Register<object, object>(Capability("i"), handler);
        var escaped = new OperationCapability("I", "Display.Ä°tem\"\\\n\t",
            ["video", "image", "quoted\"kind"], ["Linux", "Windows", "macOS"], ["tool\t>=7", "path\\name"]);
        registry.Register<object, object>(escaped, handler);

        var english = await WriteUnderCultureAsync(registry, "en-US");
        var turkish = await WriteUnderCultureAsync(registry, "tr-TR");
        Assert.Equal(english, turkish);
        using var report = JsonDocument.Parse(english);
        var root = report.RootElement;
        Assert.Equal(["schemaVersion", "operations"], root.EnumerateObject().Select(property => property.Name));
        Assert.Equal(1, root.GetProperty("schemaVersion").GetInt32());
        var operations = root.GetProperty("operations").EnumerateArray().ToArray();
        Assert.Equal(["I", "i", "z"], operations.Select(operation => operation.GetProperty("id").GetString()));
        var first = operations[0];
        Assert.Equal(["id", "displayNameKey", "mediaKinds", "platforms", "requiredDependencies"],
            first.EnumerateObject().Select(property => property.Name));
        Assert.Equal(escaped.DisplayNameKey, first.GetProperty("displayNameKey").GetString());
        Assert.Equal(escaped.MediaKinds,
            first.GetProperty("mediaKinds").EnumerateArray().Select(value => value.GetString()));
        Assert.Equal(escaped.Platforms,
            first.GetProperty("platforms").EnumerateArray().Select(value => value.GetString()));
        Assert.Equal(escaped.RequiredDependencies,
            first.GetProperty("requiredDependencies").EnumerateArray().Select(value => value.GetString()));
        Assert.Equal(0, handler.Calls);
        Assert.Equal(0, handler.AlternateCalls);
    }

    /// <summary>Writes at the caller's current position and leaves its stream open for subsequent output.</summary>
    [Fact]
    public async Task SuccessfulReportLeavesBorrowedOutputOpenAndPreservesItsPrefix()
    {
        using var output = new CapabilityReportOutputStream();
        output.WriteByte(90);
        var registry = new CapabilityRegistry();
        registry.Register(Capability("descriptor-only"));
        await CapabilityReportWriter.WriteAsync(registry, output, TestContext.Current.CancellationToken);

        var bytes = output.ToArray();
        Assert.Equal(90, bytes[0]);
        using var report = JsonDocument.Parse(bytes.AsMemory(1));
        Assert.Empty(report.RootElement.GetProperty("operations").EnumerateArray());
        Assert.True(output.CanWrite);
        Assert.False(output.IsDisposed);
        Assert.Equal(0, output.SynchronousWrites);
        Assert.Equal(0, output.SynchronousFlushes);
        Assert.True(output.AsyncFlushes > 0);
        var reportEnd = output.Position;
        output.WriteByte(91);
        Assert.Equal(reportEnd + 1, output.Position);
    }

    /// <summary>Pre-canceled reporting leaves both existing bytes and the caller's cursor completely untouched.</summary>
    [Fact]
    public async Task PreCanceledReportDoesNotWriteOrFlush()
    {
        using var output = new CapabilityReportOutputStream();
        output.WriteByte(10);
        output.WriteByte(20);
        output.Position = 1;
        var canceled = new CancellationToken(true);
        var failure = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            CapabilityReportWriter.WriteAsync(Registry("a"), output, canceled));

        Assert.Equal(canceled, failure.CancellationToken);
        Assert.Equal(new byte[] { 10, 20 }, output.ToArray());
        Assert.Equal(1, output.Position);
        Assert.Equal(0, output.AsyncWrites);
        Assert.Equal(0, output.SynchronousWrites);
        Assert.Equal(0, output.AsyncFlushes);
        Assert.Equal(0, output.SynchronousFlushes);
        Assert.False(output.IsDisposed);
    }

    /// <summary>
    ///     An output failure remains the original exception, permits partial bytes, and never closes or reflushes the
    ///     caller's stream.
    /// </summary>
    [Fact]
    public async Task OutputFailurePreservesCallerOwnershipAndOriginalFailure()
    {
        var expected = new IOException("Synthetic report output failure.");
        using var output = new CapabilityReportOutputStream { WriteFailure = expected };
        var actual = await Assert.ThrowsAsync<IOException>(() =>
            CapabilityReportWriter.WriteAsync(Registry("a", "z"), output, TestContext.Current.CancellationToken));

        Assert.Same(expected, actual);
        Assert.True(output.Length > 0);
        Assert.Equal(1, output.AsyncWrites);
        Assert.Equal(0, output.SynchronousWrites);
        Assert.Equal(0, output.SynchronousFlushes);
        Assert.False(output.IsDisposed);
        Assert.True(output.CanWrite);
        var partialEnd = output.Position;
        output.WriteByte(92);
        Assert.Equal(partialEnd + 1, output.Position);
    }

    /// <summary>
    ///     Cancellation during the first record flush stops later records without performing an uncancelable disposal
    ///     write.
    /// </summary>
    [Fact]
    public async Task CancellationAfterPartialOutputStopsFurtherRecords()
    {
        using var cancellation = new CancellationTokenSource();
        using var output = new CapabilityReportOutputStream { Written = cancellation.Cancel };
        var failure = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            CapabilityReportWriter.WriteAsync(Registry("a", "z"), output, cancellation.Token));

        Assert.Equal(cancellation.Token, failure.CancellationToken);
        Assert.True(output.Length > 0);
        Assert.Equal(1, output.AsyncWrites);
        Assert.Equal(0, output.SynchronousWrites);
        Assert.Equal(0, output.SynchronousFlushes);
        Assert.False(output.IsDisposed);
        Assert.True(output.CanWrite);
    }

    /// <summary>Registrations added while output is flushing do not enter the already captured executable snapshot.</summary>
    [Fact]
    public async Task ReportUsesOneExecutableSnapshotAcrossFlushes()
    {
        var registry = Registry("z", "a");
        var added = false;
        using var output = new CapabilityReportOutputStream
        {
            Written = () =>
            {
                if (added)
                {
                    return;
                }

                added = true;
                registry.Register<object, object>(Capability("b"),
                    new ExecutableRegistryTestOperation((request, _) => Task.FromResult(request)));
            }
        };
        await CapabilityReportWriter.WriteAsync(registry, output, TestContext.Current.CancellationToken);

        using var report = JsonDocument.Parse(output.ToArray());
        Assert.Equal(["a", "z"], report.RootElement.GetProperty("operations").EnumerateArray()
            .Select(operation => operation.GetProperty("id").GetString()));
        Assert.Equal(["a", "b", "z"], registry.ListExecutable().Select(operation => operation.Id));
    }

    /// <summary>Null inputs and non-writable destinations are rejected before output is produced.</summary>
    [Fact]
    public async Task InvalidInputsAreRejectedBeforeWriting()
    {
        using var writable = new MemoryStream();
        using var readOnly = new MemoryStream(new byte[] { 10 }, false);
        await Assert.ThrowsAsync<ArgumentNullException>(() =>
            CapabilityReportWriter.WriteAsync(null!, writable, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ArgumentNullException>(() =>
            CapabilityReportWriter.WriteAsync(new CapabilityRegistry(), null!, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            CapabilityReportWriter.WriteAsync(new CapabilityRegistry(), readOnly,
                TestContext.Current.CancellationToken));
        Assert.Equal(0, writable.Length);
        Assert.Equal(0, readOnly.Position);
        Assert.True(writable.CanWrite);
    }

    /// <summary>Serializes a report under a caller culture while restoring the original display and formatting context.</summary>
    /// <param name="registry">The same executable registry used for each culture.</param>
    /// <param name="cultureName">The caller culture that must not change serialized descriptor bytes.</param>
    /// <returns>The output bytes used for semantic and cross-culture comparisons.</returns>
    private static async Task<byte[]> WriteUnderCultureAsync(CapabilityRegistry registry, string cultureName)
    {
        var previousCulture = CultureInfo.CurrentCulture;
        var previousUiCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(cultureName);
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(cultureName);
            using var output = new MemoryStream();
            await CapabilityReportWriter.WriteAsync(registry, output, TestContext.Current.CancellationToken);
            return output.ToArray();
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
            CultureInfo.CurrentUICulture = previousUiCulture;
        }
    }

    /// <summary>Creates executable registrations without invoking or probing any real operation.</summary>
    /// <param name="ids">The invariant identifiers in deliberately caller-selected insertion order.</param>
    /// <returns>A registry whose executable snapshot controls reporting order.</returns>
    private static CapabilityRegistry Registry(params string[] ids)
    {
        var registry = new CapabilityRegistry();
        foreach (var id in ids)
        {
            registry.Register<object, object>(Capability(id),
                new ExecutableRegistryTestOperation((request, _) => Task.FromResult(request)));
        }

        return registry;
    }

    /// <summary>Creates a descriptor with explicit declared requirements independent of the current machine.</summary>
    /// <param name="id">The exact executable or descriptor-only identifier.</param>
    /// <returns>A small invariant capability descriptor.</returns>
    private static OperationCapability Capability(string id)
    {
        return new OperationCapability(id, "Capability.Export", ["asset"], ["Windows", "Linux"], []);
    }
}
