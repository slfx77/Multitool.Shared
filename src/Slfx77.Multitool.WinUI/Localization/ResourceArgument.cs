namespace Slfx77.Multitool.WinUI.Localization;

/// <summary>Marks a nested resource argument explicitly; ordinary strings remain untranslated data.</summary>
/// <param name="Key">The nested catalog resource key.</param>
public sealed record ResourceArgument(string Key);
