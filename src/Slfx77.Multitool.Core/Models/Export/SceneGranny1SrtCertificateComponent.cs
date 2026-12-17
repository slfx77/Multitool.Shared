// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>One matrix lane's continuous reference and separate qualified runtime-rounding enclosure.</summary>
/// <remarks>Derivatives describe the smooth reference in source seconds, not the discontinuous Float32 execution.</remarks>
public readonly struct SceneGranny1SrtCertificateComponent
{
    /// <summary>Publishes an already admitted analytic lane without narrowing its outward endpoints.</summary>
    /// <param name="node">Finite reference, derivatives and runtime error from the shared scalar operation graph.</param>
    internal SceneGranny1SrtCertificateComponent(SceneScalarTaylorNode node)
    {
        node.RequireFinite();
        Value = node.Value;
        FirstDerivative = node.First;
        SecondDerivative = node.Second;
        MaximumRuntimeError = node.Error;
        RuntimeValue = SceneScalarTaylorNode.Enclose(node.LowInclusive, node.HighInclusive);
    }

    /// <summary>The outward value enclosure of the continuous reference, excluding runtime rounding.</summary>
    public SceneClockInterval Value { get; }

    /// <summary>The outward first derivative with respect to unrounded caller time, in matrix units per second.</summary>
    public SceneClockInterval FirstDerivative { get; }

    /// <summary>The outward second derivative in matrix units per second squared.</summary>
    public SceneClockInterval SecondDerivative { get; }

    /// <summary>The absolute runtime-versus-reference bound, including caller time, binary64 arithmetic and Float32 stores.</summary>
    public double MaximumRuntimeError { get; }

    /// <summary>The outward value interval including the complete qualified runtime error.</summary>
    public SceneClockInterval RuntimeValue { get; }
}
