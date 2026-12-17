// SPDX-License-Identifier: 0BSD

using System.Globalization;

namespace Slfx77.Multitool.Core.Worlds;

/// <summary>The name a composed world document gives each placement's root node: "{InstanceId:X16}#{Ordinal}".</summary>
/// <remarks>
///     The world composer names every placement root through <see cref="Format" />, so a consumer can map a drawn node
///     back to its full occurrence identity: the world instance id AND the placement ordinal (the placement's position in
///     the composition plan). The instance id alone is not unique, because one instance id can be placed more than once;
///     the ordinal keeps repeated identities distinct. The id is sixteen uppercase hexadecimal digits and the ordinal a
///     nonnegative invariant decimal without sign or leading zeros.
/// </remarks>
public static class WorldScenePlacementName
{
    /// <summary>Formats a placement root's name.</summary>
    /// <param name="instanceId">The world instance id.</param>
    /// <param name="ordinal">The nonnegative placement ordinal.</param>
    /// <returns>The name.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The ordinal is negative.</exception>
    public static string Format(ulong instanceId, int ordinal)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(ordinal);
        return string.Create(CultureInfo.InvariantCulture, $"{instanceId:X16}#{ordinal}");
    }

    /// <summary>Parses a placement root's name.</summary>
    /// <param name="name">The candidate name.</param>
    /// <param name="instanceId">The instance id when it parses.</param>
    /// <param name="ordinal">The ordinal when it parses.</param>
    /// <returns>Whether the name is exactly a formatted placement name.</returns>
    public static bool TryParse(string? name, out ulong instanceId, out int ordinal)
    {
        instanceId = 0;
        ordinal = 0;
        if (name is null || name.Length < 18 || name[16] != '#')
        {
            return false;
        }

        for (var index = 0; index < 16; index++)
        {
            if (name[index] is not (>= '0' and <= '9' or >= 'A' and <= 'F'))
            {
                return false;
            }
        }

        var digits = name.AsSpan(17);
        if (digits.Length is 0 or > 10 || (digits.Length > 1 && digits[0] == '0'))
        {
            return false;
        }

        foreach (var digit in digits)
        {
            if (digit is < '0' or > '9')
            {
                return false;
            }
        }

        if (!int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out ordinal))
        {
            return false;
        }

        instanceId = ulong.Parse(name.AsSpan(0, 16), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
        return true;
    }
}
