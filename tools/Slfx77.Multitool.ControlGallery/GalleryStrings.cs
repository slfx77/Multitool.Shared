using System.Globalization;
using Slfx77.Multitool.Core.Localization;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Contains gallery-specific explanations; shared controls retain their own common resource keys.</summary>
internal static class GalleryStrings
{
    private static readonly IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Catalogs =
        new Dictionary<string, IReadOnlyDictionary<string, string>>
        {
            ["en-US"] = new Dictionary<string, string>
            {
                ["Gallery.Title"] = "Multitool control gallery",
                ["Gallery.Export.Preparing"] = "Preparing {0} synthetic exports",
                ["Gallery.Export.Progress"] = "Confirmed {0} of {1}; written {2}",
                ["Gallery.Export.Terminal"] = "Export {0}: written {1} of {2}. Output: {3}. Details: {4}",
                ["Gallery.Media"] = "Media controls",
                ["Gallery.Waveform"] = "Audio waveform",
                ["Gallery.Waveform.Description"] = "A shared native waveform follows the same Windows media session as the controls below. The two channels have opposite phase, with silent intervals. Replace the source during scanning, seek while playing or paused, change language, and leave this pane to exercise retained-state behavior.",
                ["Gallery.Waveform.Signal"] = "Replace signal",
                ["Gallery.Waveform.Silence"] = "Silence",
                ["Gallery.Waveform.Unknown"] = "Unknown PCM length",
                ["Gallery.Waveform.Unavailable"] = "Without waveform",
                ["Gallery.Waveform.Inspect"] = "Inspect waveform state",
                ["Gallery.Waveform.Language"] = "Toggle language",
                ["Gallery.Toolbar"] = "Source toolbar",
                ["Gallery.Layout"] = "Panels and resizing",
                ["Gallery.Video"] = "Video layout",
                ["Gallery.Thumbnails"] = "Thumbnail gallery",
                ["Gallery.Thumbnails.Replace"] = "Replace source",
                ["Gallery.Thumbnails.Clear"] = "Clear items",
                ["Gallery.Thumbnails.Inspect"] = "Inspect tiles",
                ["Gallery.Thumbnails.ValidOnly"] = "Valid images only",
                ["Gallery.Thumbnails.EvenOnly"] = "Even references only",
                ["Gallery.AudioGroups"] = "Grouped audio browser",
                ["Gallery.AudioGroups.Replace"] = "Replace source",
                ["Gallery.AudioGroups.Language"] = "Toggle language",
                ["Gallery.AudioGroups.Inspect"] = "Inspect groups",
                ["Gallery.AudioGroups.GroupSummary"] = "{0} generated audio entries",
                ["Gallery.AudioGroups.RowSummary"] = "Duration: {0} · Synthetic occurrence: {1}",
                ["Gallery.Video.State"] = "Inspect layout",
                ["Gallery.Video.Retemplate"] = "Reapply video template",
                ["Gallery.Video.Narrow"] = "Toggle video width",
                ["Gallery.Video.Actual"] = "Toggle 100% video",
                ["Gallery.Video.Language"] = "Toggle language",
                ["Gallery.Video.Detach"] = "Detach player",
                ["Gallery.Video.Attach"] = "Attach player",
                ["Gallery.Video.Long"] = "Toggle long source",
                ["Gallery.Video.TransportTemplate"] = "Reapply transport template",
                ["Gallery.Video.DisposeTransport"] = "Retire transport observers",
                ["Gallery.Layout.Assets"] = "Assets",
                ["Gallery.Layout.Search"] = "Filter assets",
                ["Gallery.Layout.Preview"] = "Preview",
                ["Gallery.Layout.Properties"] = "Properties",
                ["Gallery.Layout.Help"] = "Show Help dialog",
                ["Gallery.Layout.Close"] = "Close",
                ["Gallery.Layout.DialogText"] = "Drag the gaps to resize adjacent panels. Focus a splitter and use the arrow keys to resize with the keyboard.",
                ["Gallery.Layout.ResizeColumns"] = "Resize asset and preview panels",
                ["Gallery.Layout.ResizeRows"] = "Resize preview and properties panels",
                ["Gallery.Toolbar.Empty"] = "Open a source",
                ["Gallery.Toolbar.Folder"] = "Open folder",
                ["Gallery.Toolbar.File"] = "Open file or archive",
                ["Gallery.Toolbar.Refresh"] = "Refresh source",
                ["Gallery.Toolbar.Tools"] = "Dependency tools",
                ["Gallery.Toolbar.Count"] = "Source actions: {0}",
                ["Gallery.Toolbar.Width"] = "Toggle narrow or wide toolbar",
                ["Gallery.Image"] = "Generated RGBA image",
                ["Gallery.ImageZoom"] = "Image zoom",
                ["Gallery.ImageZoom.State"] = "Inspect image state",
                ["Gallery.ImageZoom.Continuous"] = "Toggle continuous zoom",
                ["Gallery.ImageZoom.Quarter"] = "Set 25%",
                ["Gallery.ImageZoom.Custom"] = "Set 137.5%",
                ["Gallery.ImageZoom.Maximum"] = "Set 1600%",
                ["Gallery.ImageZoom.Actual"] = "Set 100%",
                ["Gallery.ImageZoom.Replace"] = "Replace image",
                ["Gallery.ImageZoom.Clear"] = "Clear image",
                ["Gallery.ImageZoom.Language"] = "Toggle language",
                ["Gallery.Playback"] = "External backend fallback: synthetic clock, no audio",
                ["Gallery.Explanation"] = "The standard player uses WinUI's built-in media controls with a generated silent WAV. The image and optional external-backend demonstration are generated locally.",
                ["Gallery.NativePlayback"] = "Native audio: standard WinUI controls",
                ["Gallery.NativeSource"] = "Generated WAV source {0}: 90 seconds of silence",
                ["Gallery.ReplaceNative"] = "Replace WAV source",
                ["Gallery.RetemplateNative"] = "Reapply SDK template",
                ["Gallery.NarrowNative"] = "Toggle 320-pixel audio strip",
                ["Gallery.NativeFixture"] = "Native layout checks",
                ["Gallery.InPaneLanguage"] = "Toggle language in this pane",
                ["Gallery.LateNativePlay"] = "Simulate late backend play",
                ["Gallery.DetachNative"] = "Detach paused WAV player",
                ["Gallery.AttachNative"] = "Reattach paused WAV player",
                ["Gallery.TitleAction"] = "Action {0}",
                ["Gallery.ToggleTitleAction"] = "Show extra action",
                ["Gallery.OptionalTitleAction"] = "Extra action",
                ["Gallery.TrailingTitleAction"] = "Help action",
                ["Gallery.Replace"] = "Replace synthetic source",
                ["Gallery.Capabilities"] = "Enable seeking and volume",
                ["Gallery.Source"] = "Synthetic source {0}",
                ["Gallery.Status"] = "Leaving the media pane stops playback and resets position. Volume is retained. SDK-owned captions use Windows resources."
            }
        };

    /// <summary>Creates the requested display catalog with English fallback and optional pseudo expansion.</summary>
    public static IStringCatalog Create(CultureInfo culture, bool pseudoLocalize) => new StringCatalog(Catalogs, culture, pseudoLocalize);
}
