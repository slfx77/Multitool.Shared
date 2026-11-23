// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Retains complete original-phase transform maxima for one exact source, layout and output scale.</summary>
/// <remarks>
///     This result is published only after independent rest and every original clip have accepted covering
///     windows. Callback acceptance is not relabeled as a geometry, skinning or production export certificate.
/// </remarks>
internal sealed class BlendNativeHierarchyResult
{
    private readonly BlendGrannySrtPreparation _preparation;
    private readonly BlendArmatureStaticBounds[]? _staticBounds;

    /// <summary>Takes ownership of a completed private aggregate after every phase and final cancellation check.</summary>
    [SuppressMessage("Sonar", "S107", Justification =
        "Retains source/layout identity, complete phase evidence and the exact candidate owner/revision separately.")]
    internal BlendNativeHierarchyResult(ModelDocument source, BlendNativeHierarchyLayout layout, double optionScale,
        int phaseCount, int acceptedWindowCount, double[] errors, BlendGrannySrtPreparation preparation, long revision,
        SceneAffineMatrixEnvelope? evaluatedRoot = null, BlendArmatureStaticBounds[]? staticBounds = null)
    {
        if (revision != preparation.NativeRevision)
        {
            throw new InvalidOperationException("Native candidates changed before hierarchy evidence publication.");
        }

        Source = source;
        Layout = layout;
        OptionScale = optionScale;
        PhaseCount = phaseCount;
        AcceptedWindowCount = acceptedWindowCount;
        MaximumAbsoluteComponentErrors = Array.AsReadOnly(errors);
        _preparation = preparation;
        NativeRevision = revision;
        EvaluatedRoot = evaluatedRoot;
        _staticBounds = staticBounds;
    }

    /// <summary>The exact native-key revision used by all accepted complete-phase evidence.</summary>
    internal long NativeRevision { get; }

    /// <summary>The exact static destination-root condition consumed by every completed phase, when measured.</summary>
    internal SceneAffineMatrixEnvelope? EvaluatedRoot { get; }

    /// <summary>The exact unchanged original source document and clip collection.</summary>
    internal ModelDocument Source { get; }

    /// <summary>The exact persistent original-node destination layout used for every comparison.</summary>
    internal BlendNativeHierarchyLayout Layout { get; }

    /// <summary>The exact requested scale shared by every conditional output-root comparison.</summary>
    internal double OptionScale { get; }

    /// <summary>Independent true rest plus every original clip, including absent-track and zero-duration clips.</summary>
    internal int PhaseCount { get; }

    /// <summary>The total accepted covering windows; rejected attempts never contribute to the aggregate.</summary>
    internal int AcceptedWindowCount { get; }

    /// <summary>Immutable output-space absolute matrix-component maxima in complete original-node order.</summary>
    internal IReadOnlyList<double> MaximumAbsoluteComponentErrors { get; }

    /// <summary>Prevents a package from dropping or exchanging the static root used by completed hierarchy evidence.</summary>
    internal void RequireRoot(IReadOnlyList<BlendArmatureStaticBounds>? bounds)
    {
        if (_staticBounds?.Any(static receipt => receipt.RestChannelOwner is not null) == true)
        {
            if (bounds is null || bounds.Count != _staticBounds.Length)
            {
                throw new ArgumentException(
                    "Completed rest-channel evidence requires its exact original static receipts.", nameof(bounds));
            }

            for (var skin = 0; skin < _staticBounds.Length; skin++)
            {
                if (!ReferenceEquals(bounds[skin], _staticBounds[skin]))
                {
                    throw new ArgumentException("Completed rest-channel evidence cannot exchange its static receipts.",
                        nameof(bounds));
                }
            }
        }
        else if (bounds?.Any(static receipt => receipt?.RestChannelOwner is not null) == true)
        {
            throw new ArgumentException("Completed hierarchy evidence did not consume these measured rest channels.",
                nameof(bounds));
        }

        if (EvaluatedRoot is null)
        {
            return;
        }

        if (bounds is null || bounds.Count != Source.Skins.Count || bounds.Count == 0)
        {
            throw new ArgumentException(
                "Completed measured-root hierarchy evidence requires every original static armature receipt.",
                nameof(bounds));
        }

        foreach (var receipt in bounds)
        {
            BlendRootPrecision.RequireSame(EvaluatedRoot,
                receipt?.EvaluatedRootEnvelope ??
                throw new ArgumentException("A measured root receipt is missing.", nameof(bounds)));
        }
    }

    /// <summary>Rejects stale or foreign candidate owners before the result is used for packaging.</summary>
    /// <param name="preparation">The candidate owner that the package mapper will query.</param>
    /// <exception cref="ArgumentException">Another owner could emit different prepared keys.</exception>
    /// <exception cref="InvalidOperationException">The owner has refined keys after this result was completed.</exception>
    internal void RequireCurrentPreparation(BlendGrannySrtPreparation preparation)
    {
        ExecuteWithCurrentPreparation(preparation, static () => { });
    }

    /// <summary>Publishes synchronously under the exact candidate owner's revision guard.</summary>
    /// <param name="preparation">The candidate owner used by the package mapper.</param>
    /// <param name="publication">Completed output publication; it must not start asynchronous work.</param>
    /// <exception cref="ArgumentException">The supplied owner differs from the completed hierarchy owner.</exception>
    /// <exception cref="InvalidOperationException">Native candidates are being refined or have changed.</exception>
    internal void ExecuteWithCurrentPreparation(BlendGrannySrtPreparation preparation, Action publication)
    {
        if (!ReferenceEquals(_preparation, preparation))
        {
            throw new ArgumentException("Native hierarchy evidence requires its exact candidate owner.",
                nameof(preparation));
        }

        preparation.ExecuteAtNativeRevision(NativeRevision, publication);
    }
}
