// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Workflows;

/// <summary>Captures the most recently begun still-active window progress display.</summary>
/// <param name="Label">The caller's original, already localized phase or operation label.</param>
/// <param name="Fraction">The clamped fraction truncated to thousandths.</param>
/// <param name="Indeterminate">Whether the operation currently has no measurable total.</param>
public sealed record WindowProgressSnapshot(string Label, double Fraction, bool Indeterminate)
{
    /// <summary>Formats the original label and truncated percentage using the calling display culture.</summary>
    /// <returns>The label alone when indeterminate; otherwise the label, em dash and integer percentage.</returns>
    public string FormatCaption()
    {
        return Indeterminate ? Label : $"{Label} — {(int)(Fraction * 100)}%";
    }
}
