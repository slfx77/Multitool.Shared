using System.Diagnostics;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Notifies consumers of an adopted player without treating an observer failure as a decoder failure.</summary>
internal static class NativePlayerReplacementNotification
{
    /// <summary>Invokes each current observer once, stopping if a callback replaces or retires the presentation.</summary>
    /// <param name="observers">The event snapshot captured after player adoption.</param>
    /// <param name="sender">The session owning the adopted player.</param>
    /// <param name="isCurrent">Observational check of the same request's lifetime, including after reentrant callbacks.</param>
    /// <param name="reportFailure">Reports each observer failure; diagnostic observer failures are traced and contained.</param>
    /// <exception cref="ArgumentNullException">A required owner or callback is null.</exception>
    internal static void Publish(EventHandler? observers, object sender, Func<bool> isCurrent,
        Action<Exception> reportFailure)
    {
        ArgumentNullException.ThrowIfNull(sender);
        ArgumentNullException.ThrowIfNull(isCurrent);
        ArgumentNullException.ThrowIfNull(reportFailure);
        foreach (EventHandler observer in observers?.GetInvocationList() ?? [])
        {
            if (!isCurrent())
            {
                return;
            }

            try
            {
                observer(sender, EventArgs.Empty);
            }
            catch (Exception failure)
            {
                Debug.WriteLine(failure);
                try
                {
                    reportFailure(failure);
                }
                catch (Exception diagnosticFailure)
                {
                    Debug.WriteLine(diagnosticFailure);
                }
            }
        }
    }
}
