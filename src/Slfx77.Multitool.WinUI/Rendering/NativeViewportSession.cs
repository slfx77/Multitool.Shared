using Slfx77.Multitool.Core.Lifetime;

namespace Slfx77.Multitool.WinUI.Rendering;

/// <summary>Owns one native renderer, graphics lease and panel surface on the caller's UI thread.</summary>
/// <remarks>
/// Unmount releases only the surface. Final disposal retires the complete graph. An uncertain GPU
/// boundary retains every possibly live resource; the caller must retain this session and retry
/// disposal after the graphics owner can establish completion or terminal device ownership.
/// </remarks>
public sealed class NativeViewportSession : IDisposable
{
    private readonly INativeViewportGraphicsProvider _provider;
    private readonly Action _verifyAccess;
    private readonly Action<string, Exception>? _report;
    private readonly RetiredResourceDisposal _surfaceCleanup;
    private readonly RetiredResourceDisposal _rendererCleanup;
    private readonly RetiredResourceDisposal _graphicsCleanup;
    private INativeViewportRenderer? _renderer;
    private INativeViewportGraphicsLease? _graphics;
    private INativeViewportSurface? _surface;
    private bool _initialized;
    private bool _initializationAttempted;
    private bool _retired;
    private bool _releaseSurface;
    private int _operationDepth;
    private long _generation;

    /// <summary>Transfers renderer ownership; provider and callbacks remain borrowed.</summary>
    /// <param name="provider">Explicit device/recorder lease factory.</param>
    /// <param name="renderer">Backend to initialize, render and finally dispose.</param>
    /// <param name="verifyAccess">Enforces the owning UI thread.</param>
    /// <param name="report">Optional diagnostic sink; its failures cannot interrupt cleanup.</param>
    public NativeViewportSession(INativeViewportGraphicsProvider provider, INativeViewportRenderer renderer,
        Action verifyAccess, Action<string, Exception>? report = null)
    {
        ArgumentNullException.ThrowIfNull(provider);
        ArgumentNullException.ThrowIfNull(renderer);
        ArgumentNullException.ThrowIfNull(verifyAccess);
        _provider = provider;
        _renderer = renderer;
        _verifyAccess = verifyAccess;
        _report = report;
        _surfaceCleanup = new RetiredResourceDisposal(report);
        _rendererCleanup = new RetiredResourceDisposal(report);
        _graphicsCleanup = new RetiredResourceDisposal(report);
    }

    /// <summary>Gets the current source/presentation generation.</summary>
    public long Generation => _generation;
    /// <summary>Gets whether this exact generation has successfully presented.</summary>
    public bool HasPresentedFrame { get; private set; }
    /// <summary>Gets whether backend initialization has finished.</summary>
    public bool IsInitialized => _initialized;
    /// <summary>Gets whether a callback is currently using native resources.</summary>
    public bool IsOperating => _operationDepth != 0;
    /// <summary>Gets whether native use has been permanently retired.</summary>
    public bool IsRetired => _retired;
    /// <summary>Gets whether cleanup is retaining resources because GPU safety is uncertain.</summary>
    public bool RetirementPending { get; private set; }
    /// <summary>Gets whether a failed Dispose is retained for retry, without further rendering use.</summary>
    public bool CleanupPending => _surfaceCleanup.HasPending || _rendererCleanup.HasPending || _graphicsCleanup.HasPending;
    /// <summary>Gets the current surface as a borrowed reference.</summary>
    public INativeViewportSurface? Surface => _surface;
    /// <summary>Gets the current graphics lease as a borrowed reference.</summary>
    public INativeViewportGraphicsLease? Graphics => _graphics;
    /// <summary>Gets the current backend state; retirement always disables rendering.</summary>
    public NativeViewportRenderState State => _retired ? NativeViewportRenderState.Faulted :
        !_initialized ? NativeViewportRenderState.Preparing : _renderer!.State;
    /// <summary>Gets whether a current ready backend requests another frame.</summary>
    public bool RequiresContinuousFrames => !_retired && _initialized && _renderer!.RequiresContinuousFrames;

    /// <summary>Invalidates presentation proof before replacing source or changing surface.</summary>
    public void ResetPresentation()
    {
        _verifyAccess();
        _generation++;
        HasPresentedFrame = false;
    }

    /// <summary>Acquires one device lease and initializes the backend without reentrant duplication.</summary>
    public void EnsureInitialized()
    {
        _verifyAccess();
        ObjectDisposedException.ThrowIf(_retired, this);
        if (_initialized || IsOperating) { return; }
        if (_initializationAttempted) { throw new InvalidOperationException("The native viewport initialization already failed."); }
        _initializationAttempted = true;
        _operationDepth++;
        try
        {
            _graphics ??= _provider.Acquire() ?? throw new InvalidOperationException("Graphics factory returned no lease.");
            if (_retired) { return; }
            _renderer!.Initialize(_graphics);
            if (!_retired) { _initialized = true; }
        }
        finally { EndOperation(); }
    }

    /// <summary>Creates or resizes a ready surface; zero-sized layout does not allocate.</summary>
    /// <param name="width">Allocated pixel width.</param>
    /// <param name="height">Allocated pixel height.</param>
    public void EnsureSurface(uint width, uint height)
    {
        _verifyAccess();
        ObjectDisposedException.ThrowIf(_retired, this);
        EnsureInitialized();
        if (!IsOperating && (_releaseSurface || RetirementPending || CleanupPending)) { DrainRequestedCleanup(); }
        if (IsOperating || _retired || State != NativeViewportRenderState.Ready || width == 0 || height == 0) { return; }
        _operationDepth++;
        try
        {
            if (_surface is null)
            {
                _surface = _graphics!.CreateSurface(width, height) ??
                    throw new InvalidOperationException("Surface factory returned no surface.");
            }
            else if (_surface.PixelWidth != width || _surface.PixelHeight != height)
            {
                ResetPresentation();
                RequireRetirement();
                _surface.Resize(width, height);
            }
        }
        finally { EndOperation(); }
    }

    /// <summary>Renders one current frame, never promoting a scene replaced during the callback.</summary>
    /// <param name="timestamp">Stopwatch timestamp for UI and animation reporting.</param>
    /// <param name="deltaSeconds">Elapsed movement interval, bounded here before backend use.</param>
    /// <returns>Whether this exact current generation successfully presented.</returns>
    public bool Render(long timestamp, float deltaSeconds)
    {
        _verifyAccess();
        if (_retired || IsOperating || _releaseSurface || RetirementPending || CleanupPending ||
            _surface is null || State != NativeViewportRenderState.Ready) { return false; }
        var surface = _surface;
        var generation = _generation;
        _operationDepth++;
        try
        {
            var frame = new NativeViewportFrame(generation, timestamp,
                float.IsFinite(deltaSeconds) ? Math.Clamp(deltaSeconds, 0f, 0.1f) : 0f);
            var presented = _renderer!.Render(surface, frame);
            if (presented && !_retired && !_releaseSurface && generation == _generation && ReferenceEquals(surface, _surface))
            {
                HasPresentedFrame = true;
            }
            return presented && HasPresentedFrame && generation == _generation;
        }
        finally { EndOperation(); }
    }

    /// <summary>Releases only panel resources; graphics and renderer remain available for remount.</summary>
    public void ReleaseSurface()
    {
        _verifyAccess();
        ResetPresentation();
        _releaseSurface = true;
        if (!IsOperating) { DrainRequestedCleanup(); }
    }

    /// <summary>Retires native use immediately and releases all owned resources when safe.</summary>
    /// <remarks>Retry is allowed after an uncertain retirement; already released resources are not revisited.</remarks>
    public void Dispose()
    {
        _verifyAccess();
        if (!_retired) { ResetPresentation(); }
        _retired = true;
        _releaseSurface = true;
        if (!IsOperating) { DrainRequestedCleanup(); }
    }

    /// <summary>Completes a callback before any deferred native ownership changes.</summary>
    private void EndOperation()
    {
        _operationDepth--;
        if (!IsOperating && (_releaseSurface || _retired)) { DrainRequestedCleanup(); }
    }

    /// <summary>Checks the supplied device boundary; a failed wait alone never authorizes release.</summary>
    private void RequireRetirement()
    {
        if (_graphics is null) { return; }
        NativeViewportRetirement proof;
        Exception? failure;
        try { proof = _graphics.EstablishRetirement(out failure); }
        catch (Exception exception) { proof = NativeViewportRetirement.Uncertain; failure = exception; }
        if (failure is not null) { Report("GPU retirement", failure); }
        RetirementPending = proof is not NativeViewportRetirement.Drained and not NativeViewportRetirement.DeviceTerminal;
        if (RetirementPending)
        {
            throw new InvalidOperationException("Native viewport resources remain owned until GPU retirement is proven.", failure);
        }
    }

    /// <summary>Retires sibling dependents before their graphics prerequisite, including reentrant final retirement.</summary>
    private void DrainRequestedCleanup()
    {
        if (!_releaseSurface && !_retired && !CleanupPending && !RetirementPending) { return; }
        _operationDepth++;
        try
        {
            if (_graphics is not null && (_surface is not null || _retired || CleanupPending)) { RequireRetirement(); }
            _releaseSurface = false;
            var surface = _surface;
            _surface = null;
            _surfaceCleanup.Add(surface, "surface");
            List<Exception>? failures = null;
            DrainStage(_surfaceCleanup, ref failures);
            // A surface callback may request final disposal while the outer operation is draining.
            // Observe that request here rather than returning a retired session with live owners.
            if (_retired)
            {
                var renderer = _renderer;
                _renderer = null;
                _rendererCleanup.Add(renderer, "renderer");
                _initialized = false;
                DrainStage(_rendererCleanup, ref failures);
                // Both siblings borrow graphics, including during a failed disposal retry.
                if (!_surfaceCleanup.HasPending && !_rendererCleanup.HasPending)
                {
                    var graphics = _graphics;
                    _graphics = null;
                    _graphicsCleanup.Add(graphics, "graphics lease");
                    DrainStage(_graphicsCleanup, ref failures);
                }
            }
            _releaseSurface = false;
            if (failures is not null) { throw new AggregateException("Native viewport retirement remains incomplete.", failures); }
        }
        finally { _operationDepth--; }
    }

    /// <summary>Attempts every member of one dependency stage while preserving failures for the caller.</summary>
    /// <param name="stage">Already retired sibling resources whose prerequisites remain owned.</param>
    /// <param name="failures">Accumulated errors; later independent stages may still be attempted.</param>
    private static void DrainStage(RetiredResourceDisposal stage, ref List<Exception>? failures)
    {
        try { stage.Dispose(); }
        catch (Exception exception) { (failures ??= []).Add(exception); }
    }

    /// <summary>Contains an application reporter failure so native cleanup can continue.</summary>
    /// <param name="label">Operation being reported.</param>
    /// <param name="exception">Original operation failure.</param>
    private void Report(string label, Exception exception)
    {
        try { _report?.Invoke(label, exception); }
        catch (Exception) { /* Reporting must never interrupt native resource retirement. */ }
    }
}
