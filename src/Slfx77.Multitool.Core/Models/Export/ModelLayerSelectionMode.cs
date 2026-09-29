namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Selects default-on model layers, every alternative, or an explicit set of stable IDs.</summary>
public enum ModelLayerSelectionMode
{
    /// <summary>Use source default-on layers and report omitted alternatives.</summary>
    Default,

    /// <summary>Retain every alternative with the default state first.</summary>
    All,

    /// <summary>Select the exact ordinal IDs supplied with the selection.</summary>
    Explicit
}
