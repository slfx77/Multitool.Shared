// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Names for controls that show a choice or an icon but no label of their own.</summary>
internal static class WorkspaceNames
{
    /// <summary>Gives a control the name a screen reader says.</summary>
    internal static T Named<T>(this T control, string name) where T : FrameworkElement
    {
        AutomationProperties.SetName(control, name);
        return control;
    }
}
