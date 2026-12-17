namespace Slfx77.Multitool.Media.MemoryCards;

/// <summary>When the console shows an icon file. A save often names the same file for all three.</summary>
[Flags]
public enum Ps2IconUses
{
    /// <summary>Never.</summary>
    None = 0,

    /// <summary>In the list of saves.</summary>
    List = 1,

    /// <summary>While the save is copied.</summary>
    Copy = 2,

    /// <summary>When the save is about to be deleted.</summary>
    Delete = 4,

    /// <summary>Always.</summary>
    All = List | Copy | Delete
}
