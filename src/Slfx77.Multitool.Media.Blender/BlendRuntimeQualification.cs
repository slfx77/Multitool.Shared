// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Blender executables whose measured inverse schedule is narrower than the admitted hull.</summary>
/// <remarks>
///     An entry applies only to the exact image with its byte length and SHA-256. The same version or build
///     hash from another platform, store, package or self-built configuration is not covered. The table never admits
///     or refuses a Blender: any Blender at or above 5.0 writes, and an unmeasured one uses the admitted hull.
/// </remarks>
internal static class BlendRuntimeQualification
{
    /// <summary>The bpy.app version string of every measured executable.</summary>
    internal const string MeasuredVersion = "5.1.1";

    /// <summary>Measured executables.</summary>
    /// <remarks>
    ///     The official Windows x64 Blender 5.1.1 release (build b70da489d7f4) was measured on 2026-10-03.
    ///     Every discriminating input matched packet division on all sixteen lanes and none matched RCPPS refinement:
    ///     127 through EIG_invert_m4_m4 (object parent inverse, Child Of inverse and BKE_pose_bone_done chan_mat),
    ///     72 through math::invert (the Invert Matrix node), and 595 premat and 251 world_to_object objects through
    ///     the Armature modifier itself. The build targets x86-64-v2 without FMA, so Eigen's preciprocal is pdiv.
    ///     The separately hashed official portable image was measured on 2026-11-11 through the same writer-used
    ///     native sites. Its evidence records finite numeric equality and signed-zero differences separately.
    /// </remarks>
    internal static IReadOnlyList<Entry> Measured { get; } = Array.AsReadOnly(new[]
    {
        new Entry(MeasuredVersion, "b70da489d7f4", 108_686_296,
            "b952b58cafe44050ae016bda94c91de0968b028b1c7082a824d7087985619642",
            BlendInverseReciprocalSchedule.Division,
            "docs/foundation-handoff-2026-10-02.md#blender-inverse-qualification"),
        new Entry(MeasuredVersion, "b70da489d7f4", 108_686_296,
            "1a74baefdff10661368a2a544a90a8a41273fea268baccbc7e86c02423501abb",
            BlendInverseReciprocalSchedule.Division,
            "docs/foundation-handoff-2026-10-02.md#blender-inverse-requalification-2026-11-11")
    });

    /// <summary>One measured executable image and the schedule its inverse code was observed to run.</summary>
    /// <param name="Version">The bpy.app version string reported by the measured process.</param>
    /// <param name="BuildHash">The bpy.app build hash reported by the measured process.</param>
    /// <param name="Length">The exact executable length in bytes.</param>
    /// <param name="Sha256">The lowercase hexadecimal SHA-256 of the executable.</param>
    /// <param name="Schedule">The measured reciprocal schedule.</param>
    /// <param name="Evidence">Where the measurement method, counts and receipts are recorded.</param>
    internal sealed record Entry(
        string Version,
        string BuildHash,
        long Length,
        string Sha256,
        BlendInverseReciprocalSchedule Schedule,
        string Evidence);
}
