// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Selects stock split blending or one complete application submission without changing source alpha mode.</summary>
public enum NativeSceneBlendSubmission
{
    /// <summary>Retains the existing opaque-fragment and soft-fragment policy.</summary>
    StockSplit,

    /// <summary>Records a scheduled Blend, Additive or Subtractive primitive once through the Color callback.</summary>
    Complete
}
