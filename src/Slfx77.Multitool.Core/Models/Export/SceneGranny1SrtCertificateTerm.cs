// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Pairs one unchanged scalar Taylor certificate with its optional source-SRT expression index.</summary>
internal readonly record struct SceneGranny1SrtCertificateTerm(SceneScalarTaylorNode Taylor, int Index)
{
    /// <summary>Creates an exact constant that needs no rounding-error source or trace allocation.</summary>
    /// <param name="value">The exact retained scalar.</param>
    /// <returns>A constant Taylor node outside the trace.</returns>
    internal static SceneGranny1SrtCertificateTerm Constant(double value)
    {
        return new SceneGranny1SrtCertificateTerm(SceneScalarTaylorNode.Constant(value), -1);
    }
}
