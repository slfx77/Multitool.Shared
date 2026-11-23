// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Separates whole-window ideal pose-conversion losses from still-unqualified native execution.</summary>
/// <remarks>Matrix and translation terms are maximum absolute component errors, in local pose coordinates.
/// QuaternionControlError and QuaternionHandleTimeError are separate absolute raw WXYZ component errors.
/// Control storage and Bezier abscissa time warp stay distinct. These are not sampled maxima.
/// This result cannot authorize export: original Granny normalization/rounding, calculated basis versus
/// native rest inversion, Blender cubic/key-search execution, hierarchy, modifiers and output storage
/// remain unqualified. In particular, a small ideal result is not a native geometry certificate.</remarks>
internal sealed record BlendDirectRigConversionBound(
    double FixedLinearProjection,
    double QuaternionMapNormalization,
    double RotatingHelperTranslation,
    double FixedTranslationResidual,
    double QuaternionControlError,
    double QuaternionHandleTimeError,
    double QuaternionChannelMatrixError,
    double TranslationControlError,
    double TranslationHandleTimeError,
    double MappedQuaternionNormLowerBound)
{
    /// <summary>Every current result explicitly retains the missing execution qualification.</summary>
    internal bool HasRuntimeCertificate { get; }

    /// <summary>The combined ideal linear-matrix component error, rounded outward.</summary>
    internal double LinearComponentError => Add(Add(FixedLinearProjection, QuaternionMapNormalization), QuaternionChannelMatrixError);

    /// <summary>The combined ideal translation component error, rounded outward.</summary>
    internal double TranslationComponentError => Add(Add(RotatingHelperTranslation, FixedTranslationResidual), TranslationChannelError);

    /// <summary>The complete ideal mapped-translation property error from actual stored values and handle times.</summary>
    internal double TranslationChannelError => Add(TranslationControlError, TranslationHandleTimeError);

    /// <summary>Bounds ideal Euclidean point displacement from a nonnegative bound on its local L1 norm.</summary>
    internal double PositionError(double pointL1Norm)
    {
        if (!double.IsFinite(pointL1Norm) || pointL1Norm < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(pointL1Norm));
        }
        var component = SceneClockInterval.Exact(pointL1Norm) * SceneClockInterval.Exact(LinearComponentError) +
                        SceneClockInterval.Exact(TranslationComponentError);
        return (SceneClockInterval.Exact(3) * component.Square()).Sqrt().High;
    }

    /// <summary>Combines nonnegative error terms without rounding their sum inward.</summary>
    private static double Add(double first, double second) => (SceneClockInterval.Exact(first) + SceneClockInterval.Exact(second)).High;
}
