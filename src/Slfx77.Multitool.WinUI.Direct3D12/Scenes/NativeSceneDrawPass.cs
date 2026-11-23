// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Identifies the exact existing scene pass an application shader must implement.</summary>
public enum NativeSceneDrawPass
{
    /// <summary>Ordinary material color and depth.</summary>
    Color,

    /// <summary>Only exactly opaque fragments of an eligible blended material, writing color and depth.</summary>
    OpaqueOnly,

    /// <summary>Only nonopaque fragments of that material; opaque coverage was already submitted.</summary>
    SoftOnly,

    /// <summary>Single-sample integer identity and depth, retaining the original indexed triangles.</summary>
    Inspection
}
