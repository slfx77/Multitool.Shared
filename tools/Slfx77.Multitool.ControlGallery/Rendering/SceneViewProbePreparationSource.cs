using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Acquires an actual input inside its factory and records exact preparation/cleanup ownership boundaries.</summary>
internal sealed class SceneViewProbePreparationSource : IAsyncDisposable
{
    private const string MalformedPng = "89504E470D0A1A0A0000000D49484452000000010000000108060000001E15C4890000000D49444154789C63F8FFFFFF7F0009FB03FD2A86E38A0000000049454E44AE426082";
    private readonly object _gate = new();
    private readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly bool _malformed;
    private Task? _disposal;
    private int _acquisitions;
    private int _releases;
    private int _released;

    /// <summary>Registers a source description without acquiring its input or native resources.</summary>
    /// <param name="name">Unique fixture identity, independent of duplicate scene labels.</param>
    /// <param name="malformed">Whether the referenced image has the independently frozen invalid IHDR CRC.</param>
    /// <param name="factoryFailure">Exact error thrown only after factory-local untransferred input cleanup.</param>
    /// <param name="holdRelease">Whether real source disposal must await an explicit fixture release.</param>
    /// <param name="cleanupFailure">Exact error thrown by that source disposal, or null for successful release.</param>
    internal SceneViewProbePreparationSource(string name, bool malformed, Exception? factoryFailure = null,
        bool holdRelease = false, Exception? cleanupFailure = null)
    {
        Name = name; _malformed = malformed; FactoryFailure = factoryFailure; CleanupFailure = cleanupFailure;
        if (!holdRelease) _release.SetResult();
    }

    /// <summary>Gets this separately registered fixture source identity.</summary>
    internal string Name { get; }
    /// <summary>Gets the exact input created only by the actual invoked factory.</summary>
    internal NativeSceneInput? Input { get; private set; }
    /// <summary>Gets the exact factory request token, without treating it as the caller's linked-token identity.</summary>
    internal CancellationToken AcquisitionToken { get; private set; }
    /// <summary>Gets whether the factory returned its input to the actual preparation operation.</summary>
    internal bool Returned { get; private set; }
    /// <summary>Gets the pre-created failure thrown before input transfer.</summary>
    internal Exception? FactoryFailure { get; }
    /// <summary>Gets the pre-created source-disposal error that must remain retained.</summary>
    internal Exception? CleanupFailure { get; }
    /// <summary>Gets actual factory invocation count, safely observed after the completion/latch boundary.</summary>
    internal int Acquisitions => Volatile.Read(ref _acquisitions);
    /// <summary>Gets actual source-disposal entry count.</summary>
    internal int Releases => Volatile.Read(ref _releases);
    /// <summary>Gets successful source release, distinct from a faulted cached release task.</summary>
    internal bool Released => Volatile.Read(ref _released) != 0;
    /// <summary>Gets the marker published by actual source release before waiting on its latch.</summary>
    internal Task ReleaseEntered => _entered.Task;

    /// <summary>Reports actual factory and owner observations without inferring controller retention from fixture references.</summary>
    internal JsonObject State => new()
    {
        ["name"] = Name, ["acquisitions"] = Acquisitions, ["returned"] = Returned,
        ["releases"] = Releases, ["released"] = Released, ["factoryFailure"] = FactoryFailure is not null,
        ["expectedRetainedFailure"] = CleanupFailure is not null, ["malformedPng"] = _malformed,
        ["pngSha256"] = _malformed && Input is not null ? Convert.ToHexStringLower(SHA256.HashData(Input.Document.Images[0].CopyContent())) : null
    };

    /// <summary>Acquires one input; a local factory failure releases its untransferred handle before propagating.</summary>
    /// <param name="token">Actual linked request lifetime provided by production preparation.</param>
    /// <returns>The exact once-transferred input; factory failures never return it.</returns>
    internal async Task<NativeSceneInput> AcquireAsync(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        AcquisitionToken = token;
        if (Interlocked.Increment(ref _acquisitions) != 1) throw new InvalidOperationException("Preparation fixture acquired twice.");
        Input = new NativeSceneInput(CreateDocument(_malformed), 0, this);
        if (FactoryFailure is not null)
        {
            await Input.DisposeAsync();
            throw FactoryFailure;
        }
        Returned = true;
        return Input;
    }

    /// <summary>Allows the already entered owner release to succeed or throw its exact registered error.</summary>
    internal void ReleaseDisposal() => _release.TrySetResult();

    /// <summary>Publishes a single shared release marker before invoking any asynchronous source work.</summary>
    /// <returns>The same successful or failed source-release task for every call.</returns>
    public ValueTask DisposeAsync()
    {
        TaskCompletionSource completion;
        lock (_gate)
        {
            if (_disposal is not null) return new ValueTask(_disposal);
            completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _disposal = completion.Task;
        }
        _ = CompleteReleaseAsync(completion);
        return new ValueTask(completion.Task);
    }

    /// <summary>Records actual worker/UI cleanup entry, preserving a failed owner rather than claiming release.</summary>
    /// <param name="completion">Already registered terminal marker.</param>
    private async Task CompleteReleaseAsync(TaskCompletionSource completion)
    {
        Interlocked.Increment(ref _releases);
        _entered.TrySetResult();
        try
        {
            await _release.Task.ConfigureAwait(false);
            if (CleanupFailure is not null) throw CleanupFailure;
            Volatile.Write(ref _released, 1);
            completion.SetResult();
        }
        catch (Exception failure) { completion.SetException(failure); }
    }

    /// <summary>Uses the accepted analytic geometry, optionally binding one deliberately malformed actual PNG.</summary>
    /// <param name="malformed">Whether to reference the frozen CRC-corrupt 1x1 RGBA8 PNG.</param>
    /// <returns>A fresh immutable source; no decoder, pose evaluator or failure is mocked.</returns>
    private static ModelDocument CreateDocument(bool malformed)
    {
        var source = SceneAtomicProbeInputs.Create(false);
        if (!malformed) return source;
        return new ModelDocument(source.SourceFormat, source.Name, source.Scenes, source.Nodes, source.Meshes,
            materials: [new SceneMaterial("same", Vector4.One, new SceneTextureBinding(0, 0), unlit: false)],
            images: [new SceneImage("invalid-ihdr-crc", Convert.FromHexString(MalformedPng))],
            samplers: [new SceneSampler(SceneTextureWrap.ClampToEdge, SceneTextureWrap.ClampToEdge)],
            animations: source.Animations);
    }
}
