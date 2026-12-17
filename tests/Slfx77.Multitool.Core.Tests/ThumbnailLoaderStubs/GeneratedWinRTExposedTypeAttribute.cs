namespace WinRT;

/// <summary>Marks a linked presentation type without invoking Windows runtime code generation in portable tests.</summary>
[AttributeUsage(AttributeTargets.Class)]
internal sealed class GeneratedWinRTExposedTypeAttribute : Attribute;
