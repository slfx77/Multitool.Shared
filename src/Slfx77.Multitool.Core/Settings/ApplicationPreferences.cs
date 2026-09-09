namespace Slfx77.Multitool.Core.Settings;

/// <summary>Application-wide preferences; conversion inputs and options belong to their workflows.</summary>
/// <param name="Theme">The requested theme.</param>
/// <param name="Language">The requested display culture, or empty to follow the system.</param>
public sealed record ApplicationPreferences(ThemeMode Theme = ThemeMode.System, string Language = "");
