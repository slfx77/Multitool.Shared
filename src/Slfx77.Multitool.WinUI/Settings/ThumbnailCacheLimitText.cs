using Microsoft.UI.Xaml.Data;
using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.WinUI.Localization;
using WinRT;

namespace Slfx77.Multitool.WinUI.Settings;

/// <summary>Formats the limit slider's thumb tooltip ("Off", "512 MB", "1.5 GB") in the window's display language.</summary>
[GeneratedWinRTExposedType]
internal sealed partial class ThumbnailCacheLimitText : IValueConverter
{
    private readonly LocalizationController _localization;

    /// <summary>Formats through the given window's language.</summary>
    /// <param name="localization">The window's controller.</param>
    public ThumbnailCacheLimitText(LocalizationController localization)
    {
        _localization = localization;
    }

    /// <summary>Formats a slider value in megabytes.</summary>
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        var megabytes = value is double number && double.IsFinite(number) ? number : 0;
        return ThumbnailCachePresentation.FormatSteps((int)Math.Round(megabytes / 16),
            SettingsTextBinding.Current(_localization));
    }

    /// <summary>The tooltip is display-only.</summary>
    /// <exception cref="NotSupportedException">Always.</exception>
    public object ConvertBack(object value, Type targetType, object parameter, string language)
    {
        throw new NotSupportedException();
    }
}
