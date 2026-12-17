// SPDX-License-Identifier: 0BSD

using System.Globalization;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>An inverse reciprocal schedule and, when narrower than the admitted hull, the executable it holds for.</summary>
/// <remarks>
///     A qualified profile is a premise about one exact Blender image, identified by its SHA-256. Only a
///     write-time <see cref="BlendExecutableLease" /> creates one, after hashing the executable it then keeps pinned.
/// </remarks>
internal sealed class BlendInverseProfile
{
    /// <summary>Retains an already validated schedule and executable identity.</summary>
    private BlendInverseProfile(BlendInverseReciprocalSchedule schedule, string? executableSha256)
    {
        Schedule = schedule;
        ExecutableSha256 = executableSha256;
    }

    /// <summary>The executable-independent profile used whenever no measured executable is pinned.</summary>
    internal static BlendInverseProfile Admitted { get; } = new(BlendInverseReciprocalSchedule.Admitted, null);

    /// <summary>The reciprocal outcomes every inverse enclosure must cover.</summary>
    internal BlendInverseReciprocalSchedule Schedule { get; }

    /// <summary>The lowercase SHA-256 of the measured executable, or null for the admitted profile.</summary>
    internal string? ExecutableSha256 { get; }

    /// <summary>Whether bounds depend on the identity of the executable that evaluates them.</summary>
    internal bool IsQualified => Schedule != BlendInverseReciprocalSchedule.Admitted;

    /// <summary>The sentence that geometry fidelity rows append for a qualified profile; empty otherwise.</summary>
    internal string Scope => IsQualified
        ? string.Create(CultureInfo.InvariantCulture,
            $" Matrix inverses use the {Schedule} reciprocal schedule measured for the Blender executable with SHA-256 {ExecutableSha256}; evaluation by any other executable is outside these bounds.")
        : string.Empty;

    /// <summary>Creates a qualified profile for one exact measured executable.</summary>
    /// <param name="schedule">A schedule narrower than <see cref="BlendInverseReciprocalSchedule.Admitted" />.</param>
    /// <param name="executableSha256">The 64-character lowercase hexadecimal SHA-256 of that executable.</param>
    /// <returns>The qualified profile.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The schedule is not a qualified schedule.</exception>
    /// <exception cref="ArgumentException">The hash is not 64 lowercase hexadecimal characters.</exception>
    internal static BlendInverseProfile Qualified(BlendInverseReciprocalSchedule schedule, string executableSha256)
    {
        if (schedule != BlendInverseReciprocalSchedule.Division)
        {
            throw new ArgumentOutOfRangeException(nameof(schedule));
        }

        ArgumentNullException.ThrowIfNull(executableSha256);
        if (executableSha256.Length != 64 ||
            executableSha256.Any(static character => character is not (>= '0' and <= '9' or >= 'a' and <= 'f')))
        {
            throw new ArgumentException("A qualified inverse profile requires a lowercase hexadecimal SHA-256.",
                nameof(executableSha256));
        }

        return new BlendInverseProfile(schedule, executableSha256);
    }
}
