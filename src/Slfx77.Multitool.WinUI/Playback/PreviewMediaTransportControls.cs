using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Uses the SDK transport template and omits casting from asset previews.</summary>
/// <remarks>The template-part names are verified against Microsoft.WindowsAppSDK.WinUI 2.3.6.</remarks>
[WinRT.GeneratedWinRTExposedType]
public sealed partial class PreviewMediaTransportControls : MediaTransportControls
{
    private FlyoutBase? _volumeFlyout;

    /// <summary>Keeps the SDK's default style, responsive layout, commands and accessibility peers.</summary>
    public PreviewMediaTransportControls() => DefaultStyleKey = typeof(MediaTransportControls);

    /// <summary>Removes only the casting action after the SDK has initialized its current template.</summary>
    protected override void OnApplyTemplate()
    {
        DismissTransientUi();
        base.OnApplyTemplate();
        _volumeFlyout = (GetTemplateChild("VolumeMuteButton") as AppBarButton)?.Flyout;
        if (GetTemplateChild("CastButton") is AppBarButton castButton)
        {
            castButton.Visibility = Visibility.Collapsed;
            castButton.IsEnabled = false;
            castButton.IsTabStop = false;
            if (GetTemplateChild("MediaControlsCommandBar") is CommandBar commandBar)
            {
                commandBar.PrimaryCommands.Remove(castButton);
            }
        }
    }

    /// <summary>Closes this transport's stock volume flyout without changing the player, position or volume.</summary>
    internal void DismissTransientUi() => _volumeFlyout?.Hide();
}
