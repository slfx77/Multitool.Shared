// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Presentation.Dialogue;

/// <summary>Where the workspace presents an application's speech control.</summary>
public enum DialogueSpeechMode
{
    /// <summary>The source offers no speech control.</summary>
    Absent,
    /// <summary>The speech control sits to the right of the conversation.</summary>
    Beside,
    /// <summary>The speech control sits below the conversation.</summary>
    Below
}

/// <summary>The picker and speech widths around the conversation, in effective pixels.</summary>
public readonly record struct DialoguePaneWidths(DialogueSpeechMode Mode, double Picker, double Speech);

/// <summary>Fits the retained dialogue panes using the Bethesda dialogue workspace's width policy.</summary>
public static class DialoguePaneLayout
{
    /// <summary>The space between adjacent panes.</summary>
    public const double SplitterWidth = 1;

    /// <summary>The minimum conversation width when speech sits beside it.</summary>
    public const double ConversationMinimum = 520;

    private const double PickerWidth = 340;
    private const double PickerMinimum = 280;
    private const double SpeechWidth = 360;
    private const double SpeechMinimum = 300;
    private const double BesideMinimum = PickerMinimum + 2 * SplitterWidth + ConversationMinimum + SpeechMinimum;

    /// <summary>Fits the side panes proportionally until the conversation reaches its minimum.</summary>
    public static DialoguePaneWidths Fit(double contentWidth, bool hasSpeech)
    {
        if (!hasSpeech || contentWidth < BesideMinimum)
        {
            return new DialoguePaneWidths(hasSpeech ? DialogueSpeechMode.Below : DialogueSpeechMode.Absent,
                PickerWidth, 0);
        }

        var excess = PickerWidth + SpeechWidth + ConversationMinimum + 2 * SplitterWidth - contentWidth;
        var pickerRoom = PickerWidth - PickerMinimum;
        var speechRoom = SpeechWidth - SpeechMinimum;
        var share = Math.Clamp(excess / (pickerRoom + speechRoom), 0, 1);
        return new DialoguePaneWidths(DialogueSpeechMode.Beside,
            PickerWidth - pickerRoom * share, SpeechWidth - speechRoom * share);
    }
}
