// SPDX-License-Identifier: 0BSD
namespace Slfx77.Multitool.WinUI.Layout;

/// <summary>Allocation of the first field in a row followed by zero or more variable-width commands.</summary>
internal static class WrappingRowSizing
{
    /// <summary>Keep the commands together below the field if they would squeeze it below its useful width.</summary>
    internal static double LeadingWidth(ReadOnlySpan<(double Width, double Height)> sizes, double available,
        double gap, double minimum)
    {
        if (!double.IsFinite(available))
        {
            return Math.Max(minimum, sizes[0].Width);
        }

        var remaining = available;
        foreach (var size in sizes[1..])
        {
            if (size.Width > 0 || size.Height > 0)
            {
                remaining -= gap + size.Width;
            }
        }

        return remaining >= minimum ? remaining : available;
    }
}
