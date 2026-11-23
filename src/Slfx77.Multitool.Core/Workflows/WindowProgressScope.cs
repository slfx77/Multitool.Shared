// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Documents;

namespace Slfx77.Multitool.Core.Workflows;

/// <summary>A display-only operation scope; updates and idempotent retirement may run on any thread.</summary>
/// <remarks>Owns no work, cancellation, inputs or results. Retiring a scope restores the previous active display.</remarks>
public sealed class WindowProgressScope : IDisposable, IProgress<double>
{
    private WindowProgressController? _owner;

    /// <summary>Creates one scope before the controller publishes it in begin order.</summary>
    /// <param name="owner">The existing window's progress registry.</param>
    /// <param name="label">The original display label.</param>
    /// <param name="indeterminate">Whether the operation begins without a measurable total.</param>
    internal WindowProgressScope(WindowProgressController? owner, string label, bool indeterminate)
    {
        _owner = owner;
        Retired = owner is null;
        Label = label;
        Indeterminate = indeterminate;
    }

    /// <summary>Gets or sets retirement under the owning registry's lock.</summary>
    internal bool Retired { get; set; }

    /// <summary>Gets or sets the fraction in thousandths under the owning registry's lock.</summary>
    internal int Permille { get; set; }

    /// <summary>Gets or sets the original label under the owning registry's lock.</summary>
    internal string Label { get; set; }

    /// <summary>Gets or sets the immutable resource label under the owning registry's lock, or null for raw text.</summary>
    internal DocumentText? LabelResource { get; set; }

    /// <summary>Gets or sets the phase under the owning registry's lock.</summary>
    internal bool Indeterminate { get; set; }

    /// <summary>Removes only this scope; repeated retirement and later updates cannot revive it.</summary>
    public void Dispose()
    {
        Interlocked.Exchange(ref _owner, null)?.Remove(this);
    }

    /// <summary>Reports the original fraction, allowing decreases and preserving thousandth precision.</summary>
    /// <param name="value">The fraction; NaN displays zero, and infinities clamp to the zero-to-one range.</param>
    public void Report(double value)
    {
        Volatile.Read(ref _owner)?.Report(this, value);
    }

    /// <summary>Reports a current count and its possibly growing total without enforcing monotonic progress.</summary>
    /// <param name="current">The original completed count.</param>
    /// <param name="total">The current total; zero or a negative total displays zero progress.</param>
    public void Report(int current, int total)
    {
        Report(total <= 0 ? 0.0 : (double)current / total);
    }

    /// <summary>Changes the original raw label and relinquishes localization without changing order or fraction.</summary>
    /// <param name="label">The caller's captured or newly localized label.</param>
    /// <exception cref="ArgumentNullException">The label is null.</exception>
    public void SetLabel(string label)
    {
        Volatile.Read(ref _owner)?.SetLabel(this, label);
    }

    /// <summary>Retains a resource label for live language changes without changing scope order or fraction.</summary>
    /// <param name="key">The nonblank invariant resource key.</param>
    /// <param name="arguments">Immutable scalar values or nested document text, copied before return.</param>
    /// <remarks>A retired scope ignores later updates without reading a catalog or acquiring another owner.</remarks>
    /// <exception cref="ArgumentNullException">The key or argument array is null.</exception>
    /// <exception cref="ArgumentException">The resource key or bounded immutable arguments are invalid.</exception>
    /// <exception cref="InvalidOperationException">The active window has not configured its display language.</exception>
    public void SetLabelResource(string key, params object?[] arguments)
    {
        Volatile.Read(ref _owner)?.SetLabelResource(this, key, arguments);
    }

    /// <summary>Changes between determinate and indeterminate display without resetting progress.</summary>
    /// <param name="indeterminate">Whether a measurable total is currently unavailable.</param>
    public void SetIndeterminate(bool indeterminate)
    {
        Volatile.Read(ref _owner)?.SetIndeterminate(this, indeterminate);
    }

    /// <summary>Releases the borrowed owner when window retirement invalidates every display scope.</summary>
    internal void Detach()
    {
        Retired = true;
        LabelResource = null;
        Volatile.Write(ref _owner, null);
    }
}
