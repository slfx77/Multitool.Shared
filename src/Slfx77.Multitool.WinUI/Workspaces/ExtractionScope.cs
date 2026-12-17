// SPDX-License-Identifier: 0BSD
namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>Which files an extraction takes.</summary>
public enum ExtractionScope
{
    /// <summary>The checked files.</summary>
    Checked,

    /// <summary>The file in the preview alone.</summary>
    Opened,

    /// <summary>The files the list shows.</summary>
    Shown,

    /// <summary>The files of the open archive or other container.</summary>
    Container,

    /// <summary>Every file of the source, or of the open tab's type.</summary>
    All
}
