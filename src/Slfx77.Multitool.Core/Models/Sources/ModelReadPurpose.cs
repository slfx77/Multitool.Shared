namespace Slfx77.Multitool.Core.Models.Sources;

/// <summary>Selects conversion, encoded inspection or decoded preview without changing borrowed source ownership.</summary>
public enum ModelReadPurpose
{
    /// <summary>Read complete source state for a writer, including image preparation required by the adapter.</summary>
    Conversion,

    /// <summary>Read complete geometry and metadata while retaining encoded images without decoding their pixels.</summary>
    Inspection,

    /// <summary>Prepare decoded display content while allowing unresolved physical units; writer admission remains separate.</summary>
    Preview
}
