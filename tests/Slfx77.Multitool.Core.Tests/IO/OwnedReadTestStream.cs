// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Tests.IO;

/// <summary>Records cursor and owner retirement order while exposing one retryable cleanup failure.</summary>
internal sealed class OwnedReadTestStream : MemoryStream
{
    private readonly string _name;
    private readonly List<string> _events;

    /// <summary>Creates a writable source so the owning read wrapper must enforce its own read-only contract.</summary>
    /// <param name="name">The retirement label used by this cursor or owner.</param>
    /// <param name="events">The shared ordered retirement observations.</param>
    public OwnedReadTestStream(string name, List<string> events) : base([10, 11, 12, 13], writable: true)
    {
        _name = name;
        _events = events;
    }

    /// <summary>Gets or sets the number of cleanup attempts that fail before closing the source.</summary>
    internal int FailuresRemaining { get; set; }

    /// <summary>Gets the exact failure retained across ownership retries.</summary>
    internal IOException Failure { get; } = new("Injected retirement failure.");

    /// <summary>Gets the number of actual disposal calls received by this resource.</summary>
    internal int DisposalAttempts { get; private set; }

    /// <summary>Gets the exact token forwarded by the owning stream's asynchronous read.</summary>
    internal CancellationToken LastReadToken { get; private set; }

    /// <summary>Observes the unmodified read token before delegating to the real memory cursor.</summary>
    /// <param name="buffer">The caller's destination.</param>
    /// <param name="cancellationToken">The per-read token to record.</param>
    /// <returns>The underlying read result or cancellation.</returns>
    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        LastReadToken = cancellationToken;
        return base.ReadAsync(buffer, cancellationToken);
    }

    /// <summary>Records the real cleanup order and fails before closing while retries remain.</summary>
    /// <param name="disposing">Whether managed cleanup was requested.</param>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            DisposalAttempts++;
            _events.Add(_name);
            if (FailuresRemaining > 0)
            {
                FailuresRemaining--;
                throw Failure;
            }
        }
        base.Dispose(disposing);
    }
}
