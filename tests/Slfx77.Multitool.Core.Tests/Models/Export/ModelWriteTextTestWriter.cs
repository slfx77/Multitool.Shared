// SPDX-License-Identifier: 0BSD

using System.Globalization;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Observes borrowed formatter ownership and requests cancellation during actual streamed character output.</summary>
internal sealed class ModelWriteTextTestWriter : StringWriter
{
    /// <summary>Uses invariant output and a fixed newline without acquiring files or other external resources.</summary>
    internal ModelWriteTextTestWriter() : base(CultureInfo.InvariantCulture)
    {
        NewLine = "\n";
    }

    /// <summary>The number of explicit flush requests made before caller cleanup.</summary>
    internal int FlushCount { get; private set; }

    /// <summary>The number of explicit disposal requests, independently of successful output.</summary>
    internal int DisposeCount { get; private set; }

    /// <summary>An optional callback after each escaped output character is stored.</summary>
    internal Action<char>? OnCharacter { get; set; }

    /// <summary>An optional exact storage failure raised when streaming a field value.</summary>
    internal IOException? WriteFailure { get; set; }

    /// <summary>Stores a character or propagates the fixture's exact write failure before invoking its observer.</summary>
    /// <param name="value">The current output character, not retained outside the writer buffer.</param>
    public override void Write(char value)
    {
        if (WriteFailure is { } failure)
        {
            throw failure;
        }

        base.Write(value);
        OnCharacter?.Invoke(value);
    }

    /// <summary>Counts an explicit flush without changing the inherited memory buffer.</summary>
    public override void Flush()
    {
        FlushCount++;
    }

    /// <summary>Counts caller retirement and preserves StringWriter's rejection of later writes.</summary>
    /// <param name="disposing">Whether managed resources are being explicitly retired.</param>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            DisposeCount++;
        }

        base.Dispose(disposing);
    }
}
