// SPDX-License-Identifier: 0BSD
namespace Slfx77.Multitool.Core.Code;

/// <summary>The languages a code view can color.</summary>
public enum CodeLanguage
{
    /// <summary>Plain monospaced text.</summary>
    Text,

    /// <summary>Bethesda script source, as the editors of Morrowind to New Vegas compile it.</summary>
    Geck,

    /// <summary>Papyrus source.</summary>
    Papyrus,

    /// <summary>The instruction listing of a compiled Papyrus script.</summary>
    PapyrusListing
}
