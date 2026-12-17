// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Slfx77.Multitool.WinUI.Images;

namespace Slfx77.Multitool.ControlGallery;
public sealed partial class NmtMeshRows : ResourceDictionary
{
    public NmtMeshRows() => InitializeComponent();
}

internal sealed record NmtOutput(string? Path, string Name, long Size);
internal sealed record NmtFile(string Id, string Name, string Path, string Format, string Objects, string Meshes, string Triangles, string Status, bool Checked, Dictionary<string, NmtOutput> Outputs);
internal sealed record NmtScope(string Id, string Title, string Game, string Platform, string Path, string Kind, string[] Files);
internal sealed record NmtCatalog(NmtScope[] Sources, NmtFile[] Files);
internal sealed record NmtClip(string? Id, string DisplayName, string DurationDisplay, double DurationSeconds, bool SinglePose, bool MatchesSkeleton, bool InitiallyChecked);
internal sealed record NmtAnimation(string Model, string Filename, long Bytes, int RigBoneCount, NmtClip[] Clips, NmtCheckedArtifacts? CheckedExports);
internal sealed record NmtArt(string Thumbnail, NmtAnimation? Animation);
internal sealed record NmtArtCatalog(Dictionary<string, NmtArt> Rows);
public sealed class NmtMeshRow : ThumbnailItem<string>
{
    internal NmtFile File { get; init; } = null!;
    internal NmtArt? Art { get; init; }
    public override string Caption => File.Format;
    public override string ListCaption => PathLabel;
    public override string AutomationKey => File.Id;
    public override string Badge => File.Format;
    public override bool CanRequestThumbnail => Art?.Thumbnail is not null;
    public string PathLabel => File.Path;
    public string Objects => File.Objects;
    public string Meshes => File.Meshes;
    public string Triangles => File.Triangles;
    public string StateLabel { get; private set; } = "";

    internal void SetStatus(string label)
    {
        StateLabel = label;
        OnPropertyChanged(nameof(StateLabel));
    }
}
