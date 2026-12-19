// SPDX-License-Identifier: 0BSD
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Workspaces;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Opens Shared's Records page over the concept's invented records, at the record and panel its address names.</summary>
internal static class WorkspaceRecords
{
    /// <summary>Reads the concept's records and opens the one the address names.</summary>
    internal static async Task<(RecordsPage Owner, RecordWorkspace View)> CreateAsync(string site, LocalizationController localization, string route)
    {
        string[] address = route.Split('?')[0].Split('/');
        bool archive = address[0] == "#awe-archive";
        IWorkspaceRecordSource data = address[1] switch
        {
            _ when archive => new WorkspaceAweArchive(site, localization),
            "t2" => new WorkspaceNeversoftRecords(site),
            "ot" => new WorkspaceOregonRecords(site),
            _ => new WorkspaceRecordData(site)
        };
        string id = archive ? address.ElementAtOrDefault(5) ?? address.ElementAtOrDefault(4) ?? string.Empty : address[1] == "ot" ? address[^1] : string.Join('/', address.Skip(2));
        var owner = await RecordsPage.CreateAsync(data, localization, id);
        var view = owner.View;
        if (archive && address.Length > 5) await owner.ShowTypeAsync(address[4], address[5]);
        if (route.Contains("view=simple", StringComparison.Ordinal)) view.IsSimpleList = true;
        if (route.Contains("pane=links", StringComparison.Ordinal)) view.ShowPanel("Links");
        if (route.Contains("pane=columns", StringComparison.Ordinal)) view.ShowPanel("Columns");
        if (route.Contains("pane=export", StringComparison.Ordinal)) view.ShowPanel("Export");
        return (owner, view);
    }
}
