// SPDX-License-Identifier: 0BSD

using Windows.System;

namespace Slfx77.Multitool.WinUI.Rendering;

/// <summary>
///     One decoded viewport command, from a key press or a <see cref="ViewportPointerBinding.Back" /> click.
/// </summary>
public sealed class ViewportKeyCommandEventArgs : EventArgs
{
    /// <summary>Retains one command.</summary>
    /// <param name="command">The decoded command; never <see cref="ViewportKeyCommand.None" />.</param>
    /// <param name="key">The key that raised it, or null when a pointer button did.</param>
    /// <param name="customCommand">
    ///     The host's identifier, present exactly for <see cref="ViewportKeyCommand.Custom" />.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException">The command is None or undefined.</exception>
    /// <exception cref="ArgumentException">
    ///     The identifier is missing for a custom command or present for another.
    /// </exception>
    public ViewportKeyCommandEventArgs(ViewportKeyCommand command, VirtualKey? key, string? customCommand)
    {
        if (command == ViewportKeyCommand.None || !Enum.IsDefined(command))
        {
            throw new ArgumentOutOfRangeException(nameof(command));
        }

        if (command == ViewportKeyCommand.Custom == string.IsNullOrWhiteSpace(customCommand))
        {
            throw new ArgumentException("Only a custom command carries an identifier, and it must not be blank.",
                nameof(customCommand));
        }

        Command = command;
        Key = key;
        CustomCommand = customCommand;
    }

    /// <summary>Gets the decoded command.</summary>
    public ViewportKeyCommand Command { get; }

    /// <summary>Gets the key that raised the command, or null when a pointer button did.</summary>
    public VirtualKey? Key { get; }

    /// <summary>
    ///     Gets the host's identifier of a <see cref="ViewportKeyCommand.Custom" /> command; null otherwise.
    /// </summary>
    public string? CustomCommand { get; }
}
