namespace Slfx77.Multitool.Core.Inspection;

/// <summary>Chooses how an accepted empty hit list affects the current target.</summary>
public enum InspectionMissBehavior
{
    /// <summary>Preserves the selected target and its back history.</summary>
    RetainSelection,

    /// <summary>Selects no target while retaining the previous target in bounded back history.</summary>
    ClearSelection
}
