namespace Slfx77.Multitool.Core.Inspection;

/// <summary>Selects faces by ordered triangle winding in the actual posed world geometry.</summary>
/// <remarks>This does not apply material DoubleSided, reflected-rigid renderer policy or alpha visibility.</remarks>
public enum InspectionTriangleFaces
{
    /// <summary>Admits either nondegenerate face orientation.</summary>
    Both,

    /// <summary>Admits a negative dot product between the ordered world normal and ray direction.</summary>
    Front,

    /// <summary>Admits a positive dot product between the ordered world normal and ray direction.</summary>
    Back
}
