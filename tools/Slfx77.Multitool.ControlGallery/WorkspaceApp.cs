// SPDX-License-Identifier: 0BSD
namespace Slfx77.Multitool.ControlGallery;

/// <summary>What one application puts into the shared shell: its name, tools, open source and source commands.</summary>
internal sealed record WorkspaceApp(string Title, string Source, string Game, string Platform, IReadOnlyList<string> Commands,
    IReadOnlyList<(string Section, (string Key, string Glyph)[] Items)> Tools, IReadOnlyList<string> DataTabs, bool HasDiagnostics = false)
{
    /// <summary>The views under Explore when they are not Assets, Data and Maps.</summary>
    internal IReadOnlyList<(string Key, string Glyph)> Rail { get; init; } = [];

    /// <summary>What else was found in the source, such as the open plugin, or null.</summary>
    internal string? Detail { get; init; }

    private static readonly WorkspaceApp Neversoft = new("Neversoft Multitool", "Tony Hawk's Pro Skater 2 (2000-9-19, PSX - Final)",
        "Tony Hawk's Pro Skater 2", "PlayStation", ["Workspace.OpenFile", "Workspace.OpenFolder"],
        [("Workspace.Tools", [("Workspace.Archive", "\uE7B8"), ("Workspace.Unpacker", "\uE896"), ("Workspace.Hashes", "\uE8EC")])], ["Overview", "Records", "Actors", "Layouts", "Scripts"]);

    private static readonly WorkspaceApp Awe = new("AWE Multitool", "SpongeBob SquarePants Lights Camera Pants/DATA1", "SpongeBob: Lights, Camera, Pants!", "PC",
        ["Workspace.OpenFile", "Workspace.OpenFolder"], [("Workspace.Tools", [("Workspace.Setup", "\uE70F")])], ["Overview", "Records", "Dialogue", "Reports"]);

    private static readonly WorkspaceApp Bethesda = new("Bethesda Multitool", "Fallout New Vegas/Data/FalloutNV.esm", "Fallout: New Vegas", "PC",
        ["Workspace.OpenFile", "Workspace.OpenFolder", "Workspace.LoadOrder"],
        [
            ("Workspace.Tools", [("Workspace.Archive", "\uE7B8"), ("Workspace.Models", "\uF158"), ("Workspace.Repacker", "\uE8B1"), ("Workspace.Ddx", "\uEB9F")]),
            ("Workspace.Dumps", [("Workspace.Carver", "\uE8FF"), ("Workspace.DumpEsm", "\uEE94"), ("Workspace.Batch", "\uE81E")])
        ], ["Overview", "Records", "Dialogue", "Actors", "Layouts", "Unused", "Reports"], HasDiagnostics: true);

    private static readonly WorkspaceApp Neutron = Awe with
    {
        Source = "Jimmy Neutron Boy Genius/DATA1", Game = "Jimmy Neutron: Boy Genius", DataTabs = ["Overview", "Records", "Actors", "Unused", "Reports"]
    };

    private static readonly WorkspaceApp Oregon = new("Oregon Trail Viewer", "Oregon Trail CD/OTWIN32", "The Oregon Trail", "Windows 95",
        ["Workspace.OpenFile", "Workspace.OpenFolder"], [], ["Overview", "Records", "Layouts", "Reports"]);

    private static readonly WorkspaceApp Document = new("Document Multitool", "North Shore Archive", "Document folder", "Classic Mac OS",
        ["Workspace.OpenFile", "Workspace.OpenFolder"], [], []) { Rail = [("Workspace.Files", "\uE8B7"), ("Workspace.Wiki", "\uE736")] };

    /// <summary>The application a concept address belongs to.</summary>
    internal static WorkspaceApp For(string route) => route.Split('?')[0].Split('/') switch
    {
        ["#saves", "1", ..] => Neversoft with { Source = "Invented card.mcr", Game = "PlayStation card image", Platform = "PS1", DataTabs = ["SavedGames"] },
        ["#saves", "4", ..] => Bethesda with { Source = "Invented Brotherhood card.ps2", Game = "PCSX2 folder card", Platform = "PS2", DataTabs = ["SavedGames"] },
        ["#saves", "3" or "5" or "6", ..] => Bethesda with
        {
            Source = route.Split('/')[1] switch { "3" => "Invented Fallout saves", "5" => "Invented Skyrim saves", _ => "Invented Morrowind saves" }, Game = "Save folder", DataTabs = ["SavedGames"]
        },
        ["#saves", ..] => Neversoft with { Source = "Invented card.ps2", Game = "PCSX2 folder card", Platform = "PS2", DataTabs = ["SavedGames"] },
        ["#awe-archive", _, "employee", ..] => Awe with
        {
            Source = "SpongeBob SquarePants Employee of the Month/data1.cab", Game = "InstallShield cabinet", Platform = string.Empty, DataTabs = ["Overview", "Records", "Dialogue"]
        },
        ["#awe-archive", ..] => Neutron with
        {
            Source = "Jimmy Neutron Boy Genius/DATA1/omt/water.omt", Game = "OMT archive", Platform = string.Empty, DataTabs = ["Overview", "Records", "Unused"]
        },
        ["#layouts", "t2", ..] => Neversoft with { Source = "Tony Hawk's Underground 2/Game/Data", Game = "Tony Hawk's Underground 2", Platform = "PC" },
        ["#actors", "t2", ..] => Neversoft with { Source = Neversoft.Source + "/SLUS_010.66" },
        ["#assets", "nv", ..] => Bethesda with { Source = "Fallout New Vegas/Data", Detail = "FalloutNV.esm" },
        ["#views", ..] => Bethesda with
        {
            Source = route.Contains("source=plugin", StringComparison.Ordinal) ? "Skyrim/Data/Skyrim.esm" : "Skyrim/Data/HNT.esm", Game = "The Elder Scrolls V: Skyrim", DataTabs = ["Records", "Dialogue", "DialogueViews"]
        },
        ["#dialogue", "mw", ..] => Bethesda with { Source = "Morrowind/Data Files/Morrowind.esm", Game = "The Elder Scrolls III: Morrowind" },
        ["#dialogue", "shadowkey-empty"] => Bethesda with { Source = "Shadowkey/No menus (sample)", Game = "The Elder Scrolls Travels: Shadowkey", Platform = "N-Gage" },
        ["#dialogue", "psp-empty"] => Bethesda with { Source = "Oblivion/2006-06-09/iND-TESTO090606.chd", Game = "The Elder Scrolls Travels: Oblivion", Platform = "PSP" },
        ["#dialogue", "shadowkey", ..] => Bethesda with { Source = "Shadowkey/6r51/6r51.app", Game = "The Elder Scrolls Travels: Shadowkey", Platform = "N-Gage" },
        ["#dialogue", "psp", ..] => Bethesda with { Source = "Oblivion/2007-04-27/iND-TESTO270407.chd", Game = "The Elder Scrolls Travels: Oblivion", Platform = "PSP" },
        ["#dialogue", "fo4", ..] => Bethesda with { Source = "Fallout 4/Data/Fallout4.esm", Game = "Fallout 4" },
        ["#maps", "jimmy", "employee", ..] => Awe with { Source = "SpongeBob SquarePants Employee of the Month/DATA1", Game = "SpongeBob: Employee of the Month" },
        ["#maps", "jimmy", "nightmare", ..] => Awe with { Source = "SpongeBob SquarePants Nighty Nightmare/DATA1", Game = "SpongeBob: Nighty Nightmare" },
        ["#maps", "nv", "travels", "dawnstar", ..] => Bethesda with { Source = "Dawnstar.jar", Game = "The Elder Scrolls Travels: Dawnstar", Platform = "J2ME" },
        ["#maps", "nv", "travels", ..] => Bethesda with { Source = "Stormhold.jar", Game = "The Elder Scrolls Travels: Stormhold", Platform = "J2ME" },
        ["#maps", "nv", "zones", "psp", ..] => Bethesda with { Source = "iND-TESTO310107.chd", Game = "The Elder Scrolls Travels: Oblivion", Platform = "PSP" },
        ["#maps", "nv", "zones", ..] => Bethesda with { Source = "6r51.app", Game = "The Elder Scrolls Travels: Shadowkey", Platform = "N-Gage" },
        ["#maps", "nv", "mobile", ..] => Bethesda with { Source = "elder_scrolls_iv_oblivion.jar", Game = "The Elder Scrolls Travels: Oblivion", Platform = "J2ME" },
        ["#maps", "t2", "gbc1", ..] => Neversoft with { Source = "Tony Hawk's Pro Skater (USA, Europe).gbc", Game = "Tony Hawk's Pro Skater", Platform = "Game Boy Color" },
        ["#maps", "t2", "gba2", ..] => Neversoft with { Source = "Tony Hawk's Pro Skater 2 (USA, Europe).gba", Game = "Tony Hawk's Pro Skater 2", Platform = "Game Boy Advance" },
        ["#maps", "t2", "thaw", ..] => Neversoft with { Source = "THAW / DATAP / DATAP.WAD", Game = "Tony Hawk's American Wasteland", Platform = "PlayStation 2" },
        ["#maps", "ot", "dll"] => Oregon with { Source = "Oregon Trail CD/OTWIN32/OREGON32.DLL" },
        [_, "nv", ..] => Bethesda,
        [_, "jimmy", "lights", ..] => Awe,
        [_, "jimmy", ..] => Neutron,
        [_, "ot", ..] => Oregon,
        [_, "document", ..] => Document,
        _ => Neversoft
    };
}
