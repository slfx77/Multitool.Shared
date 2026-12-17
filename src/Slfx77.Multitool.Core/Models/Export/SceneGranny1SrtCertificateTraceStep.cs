// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Retains one bounded native SRT operation's independent-noise enclosure and local Jacobian factors.</summary>
internal readonly record struct SceneGranny1SrtCertificateTraceStep(
    SceneClockInterval Reference,
    double Error,
    int First,
    int Second,
    SceneClockInterval FirstPartial,
    SceneClockInterval SecondPartial,
    double Noise);
