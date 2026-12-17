// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Inspection;

/// <summary>Identifies the metadata categories available in the source-check inspector.</summary>
public enum ModelInfoSectionKind
{
    /// <summary>Source identity, result status, declared metadata and memory observations.</summary>
    Summary,

    /// <summary>Original texture metadata followed by separately paged mip declarations.</summary>
    Textures,

    /// <summary>Independent source census and reader dispositions.</summary>
    Coverage,

    /// <summary>Unfinished material interpretation requirements.</summary>
    MaterialPreparation,

    /// <summary>Source layer declarations and separately paged member occurrences.</summary>
    Layers,

    /// <summary>One writer's admission summary and explicit feature outcomes.</summary>
    Fidelity
}
