using Microsoft.UI.Xaml;

namespace Slfx77.Multitool.WinUI.Controls;

/// <summary>Retains one successfully created pane and the last successful synchronous presentation commands.</summary>
internal sealed class ExplorePaneState
{
    /// <summary>Captures borrowed registration and content without mounting or disposing either.</summary>
    /// <param name="registration">The validated pane declaration.</param>
    /// <param name="content">The factory's one retained result.</param>
    internal ExplorePaneState(ExplorePaneRegistration registration, FrameworkElement content)
    {
        Registration = registration;
        Content = content;
    }

    /// <summary>The application-owned callbacks and stable pane identity.</summary>
    internal ExplorePaneRegistration Registration { get; }

    /// <summary>The application-owned native pane, already retained by its workspace.</summary>
    internal FrameworkElement Content { get; }

    /// <summary>The last successful activity command, or null before initialization or after a failed command.</summary>
    internal bool? Active { get; set; }

    /// <summary>Whether the most recently attempted variant command completed successfully.</summary>
    internal bool HasVariant { get; set; }

    /// <summary>The last successfully selected variant, including a valid null ordinary variant.</summary>
    internal string? Variant { get; set; }
}
