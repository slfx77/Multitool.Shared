using Microsoft.UI.Xaml.Data;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Formats the native slider's live thumb tooltip without changing the native seek value.</summary>
[WinRT.GeneratedWinRTExposedType]
internal sealed partial class NativeMediaTimeConverter : IValueConverter
{
    private readonly NativeMediaTimeline _timeline;

    /// <summary>Uses the current native duration and range retained by the owning timeline presenter.</summary>
    /// <param name="timeline">The presentation-only owner of the current native slider.</param>
    internal NativeMediaTimeConverter(NativeMediaTimeline timeline) => _timeline = timeline;

    /// <summary>Formats the native thumb value as a duration-bound timestamp.</summary>
    /// <param name="value">The native range value supplied by Slider.</param>
    /// <param name="targetType">The requested display type, unused because tooltip content is text.</param>
    /// <param name="parameter">Unused optional binding metadata.</param>
    /// <param name="language">Unused display metadata; media timestamps use invariant digits and separators.</param>
    /// <returns>A timestamp, or an unknown-time marker for unsupported native values.</returns>
    public object Convert(object value, Type targetType, object parameter, string language) =>
        value is double position ? _timeline.FormatPosition(position) : "--:--";

    /// <summary>Rejects reverse conversion because this presenter never supplies native seek values.</summary>
    /// <param name="value">Unused displayed tooltip content.</param>
    /// <param name="targetType">Unused requested source type.</param>
    /// <param name="parameter">Unused optional binding metadata.</param>
    /// <param name="language">Unused display metadata.</param>
    /// <returns>No value is returned.</returns>
    /// <exception cref="NotSupportedException">Reverse conversion is not part of native tooltip presentation.</exception>
    public object ConvertBack(object value, Type targetType, object parameter, string language) =>
        throw new NotSupportedException("A native media timestamp cannot supply a seek value.");
}
