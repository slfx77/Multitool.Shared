namespace Slfx77.Multitool.Core.Models;

/// <summary>The requested ordering within one draw priority.</summary>
public enum SceneDrawSort
{
    /// <summary>Retain authored draw order.</summary>
    Authored,

    /// <summary>Draw nearer geometry first, retaining authored order for equal depths.</summary>
    FrontToBack,

    /// <summary>Draw farther geometry first, retaining authored order for equal depths.</summary>
    BackToFront
}
