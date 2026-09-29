// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender;

/// <summary>The version-six stock-constraint construction for an explicitly declared portable billboard rule.</summary>
internal enum BlendTypedBillboardKind
{
    /// <summary>No implemented construction; the existing legacy route or explicit unresolved declaration applies.</summary>
    None,

    /// <summary>A lock about an inherited node axis, with live reflection compensation.</summary>
    NodeLocked,

    /// <summary>A document-axis target establishes the lock before tracking the camera.</summary>
    DocumentLocked,

    /// <summary>The camera-plane direction and inherited node-up establish the facing frame.</summary>
    PlaneNodeUp,

    /// <summary>The camera position and inherited node-up establish the facing frame.</summary>
    PositionNodeUp,

    /// <summary>Two camera-frame targets establish front and up without an Euler rotation copy.</summary>
    PlaneCamera,

    /// <summary>A camera-frame pair is swung toward the camera position by a minimum arc.</summary>
    PositionCameraSwung,

    /// <summary>The document-up target establishes roll around the camera-plane direction.</summary>
    PlaneFixedUp,

    /// <summary>The document-up target establishes roll around the camera-position direction.</summary>
    PositionFixedUp,

    /// <summary>A minimum arc turns the inherited front toward the camera-plane direction.</summary>
    PlaneMinimumArc,

    /// <summary>A minimum arc turns the inherited front toward the camera position.</summary>
    PositionMinimumArc
}
