// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Retains glTF key-list callers while sharing collision, wrap and storage rules with the clock kernel.</summary>
internal sealed class ModelGltfClockKeyList
{
    private readonly SceneClockKeyList _core;

    /// <summary>Creates a key collector with the original complete width and cubic layout.</summary>
    internal ModelGltfClockKeyList(int width, bool cubic)
    {
        _core = new SceneClockKeyList(width, cubic);
    }

    /// <summary>The number of collected output keys.</summary>
    internal int Count => _core.Count;

    /// <summary>Appends or merges one key using the shared Float32 collision rules.</summary>
    internal void Push(double exact, double[] value, double[]? incoming, double[]? outgoing, bool inserted)
    {
        _core.Push(exact, value, incoming, outgoing, inserted);
    }

    /// <summary>Removes redundant endpoint holds using the shared key-value comparison.</summary>
    internal void TrimHolds(CancellationToken token)
    {
        _core.TrimHolds(token);
    }

    /// <summary>Publishes independent arrays with the existing optional unit-rotation requirement.</summary>
    internal (float[] Times, float[] Values, double ErrorUlp) ToArrays(bool rotation, double unitTolerance,
        CancellationToken token)
    {
        return _core.ToArrays(rotation, unitTolerance, token);
    }
}
