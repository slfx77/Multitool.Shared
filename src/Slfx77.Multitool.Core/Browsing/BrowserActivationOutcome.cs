// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Browsing;

/// <summary>What <see cref="BrowserActivator{TNode}.ActivateAsync" /> did with an activated node.</summary>
public enum BrowserActivationOutcome
{
    /// <summary>Nothing: the node has no activation, or it could no longer be entered.</summary>
    None,

    /// <summary>The location now shows the node's children.</summary>
    Entered,

    /// <summary>The application plays the node in its preview.</summary>
    Play,

    /// <summary>
    ///     The application's open step chose not to enter, for example a multi-asset file with one member or none;
    ///     the application previews the node instead.
    /// </summary>
    Declined,

    /// <summary>A newer activation, a location change, a cancel or disposal came first; nothing changed.</summary>
    Superseded
}
