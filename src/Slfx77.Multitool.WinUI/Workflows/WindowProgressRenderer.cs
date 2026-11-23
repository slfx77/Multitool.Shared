// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Workflows;

namespace Slfx77.Multitool.WinUI.Workflows;

/// <summary>Applies a window's progress snapshot to borrowed native shell controls without owning their lifetime.</summary>
public static class WindowProgressRenderer
{
    /// <summary>Applies only the current display, checking reentrant invalidation before every native write.</summary>
    /// <param name="panel">The existing shell progress container.</param>
    /// <param name="progress">Its existing zero-to-one-hundred progress bar.</param>
    /// <param name="caption">Its existing label and percentage text.</param>
    /// <param name="snapshot">The newest active display, or null to clear presentation.</param>
    /// <param name="isCurrent">The registry's exact presentation or final-clear authority.</param>
    /// <exception cref="ArgumentNullException">A control or guard is null.</exception>
    /// <exception cref="InvalidOperationException">The call is outside the controls' UI thread.</exception>
    public static void Apply(FrameworkElement panel, ProgressBar progress, TextBlock caption,
        WindowProgressSnapshot? snapshot, Func<bool> isCurrent)
    {
        ArgumentNullException.ThrowIfNull(panel);
        ArgumentNullException.ThrowIfNull(progress);
        ArgumentNullException.ThrowIfNull(caption);
        ArgumentNullException.ThrowIfNull(isCurrent);
        if (!progress.DispatcherQueue.HasThreadAccess)
        {
            throw new InvalidOperationException("Window progress presentation requires the owning UI thread.");
        }

        if (!isCurrent())
        {
            return;
        }

        if (snapshot is null)
        {
            panel.Visibility = Visibility.Collapsed;
            if (isCurrent())
            {
                progress.IsIndeterminate = false;
            }

            return;
        }

        panel.Visibility = Visibility.Visible;
        if (!isCurrent())
        {
            return;
        }

        progress.IsIndeterminate = snapshot.Indeterminate;
        if (!isCurrent())
        {
            return;
        }

        if (!snapshot.Indeterminate)
        {
            progress.Value = snapshot.Fraction * 100;
            if (!isCurrent())
            {
                return;
            }
        }

        caption.Text = snapshot.FormatCaption();
    }
}
