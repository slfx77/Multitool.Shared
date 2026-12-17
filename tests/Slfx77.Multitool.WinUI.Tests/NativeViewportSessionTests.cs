using Slfx77.Multitool.WinUI.Rendering;
using Xunit;

namespace Slfx77.Multitool.WinUI.Tests;

public sealed class NativeViewportSessionTests
{
    /// <summary>Reentrant and repeated initialization acquire graphics and initialize the renderer only once.</summary>
    [Fact]
    public void InitializationCannotBeDuplicatedByReentrantNativeCallback()
    {
        var fixture = new Fixture();
        fixture.Renderer.Initializing = fixture.Session.EnsureInitialized;
        fixture.Session.EnsureInitialized();
        fixture.Session.EnsureInitialized();
        Assert.Equal(["acquire", "initialize"], fixture.Events);
        fixture.Session.Dispose();
    }

    /// <summary>Failed initialization is not retried implicitly, and disposal still releases renderer and graphics owners.</summary>
    [Fact]
    public void InitializationFailureIsNotSilentlyRetried()
    {
        var fixture = new Fixture();
        fixture.Renderer.Initializing = () => throw new InvalidOperationException("init");
        Assert.Throws<InvalidOperationException>(fixture.Session.EnsureInitialized);
        Assert.Throws<InvalidOperationException>(fixture.Session.EnsureInitialized);
        Assert.Single(fixture.Events, item => item == "initialize");
        fixture.Session.Dispose();
        Assert.Contains("renderer-dispose", fixture.Events);
        Assert.Contains("graphics-dispose", fixture.Events);
    }

    /// <summary>
    ///     Unmount clears presentation and releases the surface while remount reuses the initialized renderer and
    ///     graphics lease.
    /// </summary>
    [Fact]
    public void UnmountReleasesOnlySurfaceAndRemountRetainsDeviceAndRenderer()
    {
        var fixture = new Fixture();
        fixture.Session.EnsureSurface(128, 96);
        Assert.True(fixture.Session.Render(10, 0.02f));
        var original = fixture.Session.Surface;
        fixture.Session.ReleaseSurface();
        Assert.Null(fixture.Session.Surface);
        Assert.False(fixture.Session.HasPresentedFrame);
        Assert.DoesNotContain("renderer-dispose", fixture.Events);
        Assert.DoesNotContain("graphics-dispose", fixture.Events);
        fixture.Session.EnsureSurface(256, 192);
        Assert.NotSame(original, fixture.Session.Surface);
        Assert.Single(fixture.Events, item => item == "acquire");
        Assert.Single(fixture.Events, item => item == "initialize");
        Assert.False(fixture.Session.HasPresentedFrame);
        fixture.Session.Dispose();
    }

    /// <summary>Resizing establishes retirement proof before changing dimensions and clears the prior presentation state.</summary>
    [Fact]
    public void ResizeRequiresProofBeforeChangingTheAllocatedSurface()
    {
        var fixture = new Fixture();
        fixture.Session.EnsureSurface(128, 96);
        fixture.Session.Render(10, 0.02f);
        fixture.Events.Clear();
        fixture.Session.EnsureSurface(256, 192);
        Assert.Equal(["proof", "resize:256x192"], fixture.Events);
        Assert.False(fixture.Session.HasPresentedFrame);
        fixture.Session.Dispose();
    }

    /// <summary>A preparing renderer or zero-sized viewport cannot create a surface or report a rendered frame.</summary>
    [Fact]
    public void PreparingAndZeroSizeCannotCreateAPresentationSurface()
    {
        var fixture = new Fixture();
        fixture.Renderer.State = NativeViewportRenderState.Preparing;
        fixture.Session.EnsureSurface(100, 100);
        fixture.Renderer.State = NativeViewportRenderState.Ready;
        fixture.Session.EnsureSurface(0, 100);
        Assert.Null(fixture.Session.Surface);
        Assert.False(fixture.Session.Render(1, 0));
        fixture.Session.Dispose();
    }

    /// <summary>
    ///     Failed presentation and reentrant presentation reset do not mark a frame ready; a later current frame can
    ///     succeed.
    /// </summary>
    [Fact]
    public void ReadinessRequiresSuccessfulPresentFromTheExactGeneration()
    {
        var fixture = new Fixture();
        fixture.Session.EnsureSurface(128, 96);
        fixture.Renderer.Presented = false;
        Assert.False(fixture.Session.Render(10, 0.02f));
        Assert.False(fixture.Session.HasPresentedFrame);
        fixture.Renderer.Presented = true;
        fixture.Renderer.Rendering = fixture.Session.ResetPresentation;
        Assert.False(fixture.Session.Render(20, 0.02f));
        Assert.False(fixture.Session.HasPresentedFrame);
        fixture.Renderer.Rendering = null;
        Assert.True(fixture.Session.Render(30, 0.02f));
        fixture.Session.Dispose();
    }

    /// <summary>Rendering retains the supplied timestamp and clamps or sanitizes the frame delta.</summary>
    /// <param name="requested">Requested frame delta in seconds.</param>
    /// <param name="expected">Expected bounded delta delivered to the renderer.</param>
    [Theory]
    [InlineData(-3f, 0f)]
    [InlineData(4f, 0.1f)]
    [InlineData(0.025f, 0.025f)]
    [InlineData(float.NaN, 0f)]
    public void FrameUsesExactTimestampAndBoundedDelta(float requested, float expected)
    {
        var fixture = new Fixture();
        fixture.Session.EnsureSurface(128, 96);
        fixture.Session.Render(999, requested);
        Assert.Equal(999, fixture.Renderer.LastFrame.Timestamp);
        Assert.Equal(expected, fixture.Renderer.LastFrame.DeltaSeconds);
        fixture.Session.Dispose();
    }

    /// <summary>
    ///     Disposal requested inside rendering waits for render exit, then retires the surface, renderer and graphics in
    ///     order.
    /// </summary>
    [Fact]
    public void ReentrantDisposeWaitsUntilRenderReturnsBeforeRetiringResources()
    {
        var fixture = new Fixture();
        fixture.Session.EnsureSurface(128, 96);
        fixture.Events.Clear();
        fixture.Renderer.Rendering = fixture.Session.Dispose;
        Assert.False(fixture.Session.Render(10, 0.02f));
        Assert.Equal(["render-start", "render-end", "proof", "surface-dispose", "renderer-dispose", "graphics-dispose"],
            fixture.Events);
        Assert.Null(fixture.Session.Surface);
        Assert.Null(fixture.Session.Graphics);
    }

    /// <summary>Disposal requested while proving retirement does not duplicate proof or resource disposal.</summary>
    [Fact]
    public void ReentrantDisposeDuringRetirementProofDoesNotRecurse()
    {
        var fixture = new Fixture();
        fixture.Session.EnsureSurface(128, 96);
        fixture.Graphics.Proving = fixture.Session.Dispose;
        fixture.Session.Dispose();
        Assert.Single(fixture.Events, item => item == "proof");
        Assert.Single(fixture.Events, item => item == "surface-dispose");
        Assert.Single(fixture.Events, item => item == "graphics-dispose");
    }

    /// <summary>Disposal during surface creation retires the newly returned surface and graphics instead of publishing them.</summary>
    [Fact]
    public void ReentrantDisposeDuringSurfaceCreationRetiresTheReturnedSurface()
    {
        var fixture = new Fixture();
        fixture.Graphics.Creating = fixture.Session.Dispose;
        fixture.Session.EnsureSurface(128, 96);
        Assert.True(fixture.Session.IsRetired);
        Assert.Null(fixture.Session.Surface);
        Assert.Contains("surface-dispose", fixture.Events);
        Assert.Contains("graphics-dispose", fixture.Events);
    }

    /// <summary>
    ///     Uncertain retirement retains the surface and blocks reuse until a drained proof permits replacement and
    ///     rendering.
    /// </summary>
    [Fact]
    public void UncertainUnmountRetainsGraphAndBlocksFramesUntilProofArrives()
    {
        var fixture = new Fixture();
        fixture.Session.EnsureSurface(128, 96);
        var surface = fixture.Session.Surface;
        fixture.Graphics.Proof = NativeViewportRetirement.Uncertain;
        Assert.Throws<InvalidOperationException>(fixture.Session.ReleaseSurface);
        Assert.Same(surface, fixture.Session.Surface);
        Assert.True(fixture.Session.RetirementPending);
        Assert.False(fixture.Session.Render(10, 0.02f));
        Assert.Throws<InvalidOperationException>(() => fixture.Session.EnsureSurface(128, 96));
        Assert.DoesNotContain("surface-dispose", fixture.Events);
        fixture.Graphics.Proof = NativeViewportRetirement.Drained;
        fixture.Session.ReleaseSurface();
        fixture.Session.EnsureSurface(128, 96);
        Assert.NotSame(surface, fixture.Session.Surface);
        Assert.True(fixture.Session.Render(20, 0.02f));
        fixture.Session.Dispose();
    }

    /// <summary>A failed retirement wait retains all resource owners until a later successful disposal attempt.</summary>
    [Fact]
    public void ThrowingWaitDoesNotAuthorizeResourceRelease()
    {
        var fixture = new Fixture();
        fixture.Session.EnsureSurface(128, 96);
        fixture.Graphics.Proving = () => throw new InvalidOperationException("wait");
        Assert.Throws<InvalidOperationException>(fixture.Session.Dispose);
        Assert.True(fixture.Session.RetirementPending);
        Assert.DoesNotContain("surface-dispose", fixture.Events);
        Assert.DoesNotContain("renderer-dispose", fixture.Events);
        Assert.DoesNotContain("graphics-dispose", fixture.Events);
        fixture.Graphics.Proving = null;
        fixture.Session.Dispose();
        Assert.False(fixture.Session.RetirementPending);
    }

    /// <summary>Terminal-device proof permits resource cleanup despite a recorded device failure and a throwing reporter.</summary>
    [Fact]
    public void EstablishedTerminalDeviceAllowsCleanupDespiteOriginalWaitFailure()
    {
        var fixture = new Fixture(true);
        fixture.Session.EnsureSurface(128, 96);
        fixture.Graphics.Proof = NativeViewportRetirement.DeviceTerminal;
        fixture.Graphics.Failure = new InvalidOperationException("removed device");
        fixture.Session.Dispose();
        Assert.Contains("surface-dispose", fixture.Events);
        Assert.Contains("renderer-dispose", fixture.Events);
        Assert.Contains("graphics-dispose", fixture.Events);
    }

    /// <summary>
    ///     Renderer cleanup failure does not prevent surface cleanup and keeps graphics alive until renderer retry
    ///     succeeds.
    /// </summary>
    [Fact]
    public void ThrowingBackendDoesNotSkipIndependentCleanupAndIsRetainedForRetry()
    {
        var fixture = new Fixture(true);
        fixture.Session.EnsureSurface(128, 96);
        fixture.Renderer.DisposeFailures = 1;
        Assert.Throws<AggregateException>(fixture.Session.Dispose);
        Assert.True(fixture.Session.CleanupPending);
        Assert.Contains("surface-dispose", fixture.Events);
        Assert.DoesNotContain("graphics-dispose", fixture.Events);
        Assert.Same(fixture.Graphics, fixture.Session.Graphics);
        fixture.Session.Dispose();
        Assert.False(fixture.Session.CleanupPending);
        Assert.Equal(2, fixture.Events.Count(item => item == "renderer-dispose"));
        Assert.Single(fixture.Events, item => item == "graphics-dispose");
    }

    /// <summary>Failed surface and renderer cleanup retain usable graphics for both retries, then dispose graphics last.</summary>
    [Fact]
    public void FailedSiblingsKeepTheirGraphicsPrerequisiteUsableForBothRetries()
    {
        var fixture = new Fixture();
        fixture.Session.EnsureSurface(128, 96);
        var surface = (Surface)fixture.Session.Surface!;
        surface.Disposing = fixture.Graphics.AssertUsable;
        fixture.Renderer.Disposing = fixture.Graphics.AssertUsable;
        surface.DisposeFailures = 1;
        fixture.Renderer.DisposeFailures = 1;
        Assert.Throws<AggregateException>(fixture.Session.Dispose);
        Assert.Contains("surface-dispose", fixture.Events);
        Assert.Contains("renderer-dispose", fixture.Events);
        fixture.Graphics.AssertUsable();
        Assert.False(fixture.Session.Render(1, 0));
        fixture.Session.Dispose();
        Assert.False(fixture.Session.CleanupPending);
        Assert.Equal(2, fixture.Events.Count(item => item == "surface-dispose"));
        Assert.Equal(2, fixture.Events.Count(item => item == "renderer-dispose"));
        Assert.Equal("graphics-dispose", fixture.Events[^1]);
    }

    /// <summary>Final disposal requested by surface cleanup also retires the remaining renderer and graphics owners.</summary>
    [Fact]
    public void FinalRetirementRequestedDuringSurfaceReleaseDrainsTheRemainingOwners()
    {
        var fixture = new Fixture();
        fixture.Session.EnsureSurface(128, 96);
        ((Surface)fixture.Session.Surface!).Disposing = fixture.Session.Dispose;
        fixture.Session.ReleaseSurface();
        Assert.True(fixture.Session.IsRetired);
        Assert.False(fixture.Session.CleanupPending);
        Assert.Null(fixture.Session.Graphics);
        Assert.Single(fixture.Events, item => item == "renderer-dispose");
        Assert.Single(fixture.Events, item => item == "graphics-dispose");
    }

    /// <summary>
    ///     Graphics cleanup retries after dependents are gone without calling retirement proof on the partially disposed
    ///     lease.
    /// </summary>
    [Fact]
    public void GraphicsFailureRetriesAfterDependentsWithoutReusingItsPartiallyDisposedProof()
    {
        var fixture = new Fixture();
        fixture.Session.EnsureSurface(128, 96);
        fixture.Graphics.DisposeFailures = 1;
        Assert.Throws<AggregateException>(fixture.Session.Dispose);
        fixture.Graphics.Proving = () => throw new InvalidOperationException("already retired graphics");
        Assert.True(fixture.Session.CleanupPending);
        fixture.Session.Dispose();
        Assert.False(fixture.Session.CleanupPending);
        Assert.Single(fixture.Events, item => item == "proof");
        Assert.Single(fixture.Events, item => item == "renderer-dispose");
        Assert.Equal(2, fixture.Events.Count(item => item == "graphics-dispose"));
    }

    /// <summary>A failed surface release blocks rendering and is retried before the next mount is admitted.</summary>
    [Fact]
    public void ThrowingSurfaceIsRetriedBeforeRemountAndNeverRenderedAgain()
    {
        var fixture = new Fixture();
        fixture.Session.EnsureSurface(128, 96);
        ((Surface)fixture.Session.Surface!).DisposeFailures = 1;
        Assert.Throws<AggregateException>(fixture.Session.ReleaseSurface);
        Assert.True(fixture.Session.CleanupPending);
        Assert.False(fixture.Session.Render(10, 0.02f));
        fixture.Session.EnsureSurface(128, 96);
        Assert.False(fixture.Session.CleanupPending);
        Assert.Equal(2, fixture.Events.Count(item => item == "surface-dispose"));
        fixture.Session.Dispose();
    }

    private sealed class Fixture
    {
        /// <summary>Creates event-recording graphics and renderer owners with an optional throwing failure reporter.</summary>
        /// <param name="throwReporter">Whether reported failures also make the reporter throw.</param>
        internal Fixture(bool throwReporter = false)
        {
            Renderer = new Renderer(Events);
            Graphics = new Graphics(Events);
            Session = new NativeViewportSession(new Provider(Events, Graphics), Renderer, () => { },
                (_, _) =>
                {
                    if (throwReporter)
                    {
                        throw new InvalidOperationException("reporter");
                    }
                });
        }

        internal List<string> Events { get; } = [];
        internal Renderer Renderer { get; }
        internal Graphics Graphics { get; }
        internal NativeViewportSession Session { get; }
    }

    /// <summary>Creates a provider that records acquisitions and returns one supplied graphics lease.</summary>
    /// <param name="events">Shared event log.</param>
    /// <param name="graphics">Lease returned by every acquisition.</param>
    private sealed class Provider(List<string> events, Graphics graphics) : INativeViewportGraphicsProvider
    {
        /// <summary>Records an acquisition and returns the same configured graphics lease.</summary>
        public INativeViewportGraphicsLease Acquire()
        {
            events.Add("acquire");
            return graphics;
        }
    }

    /// <summary>Creates a graphics lease whose lifecycle actions append to the supplied log.</summary>
    /// <param name="events">Shared lifecycle event log.</param>
    private sealed class Graphics(List<string> events) : INativeViewportGraphicsLease
    {
        private bool _disposed;
        internal int DisposeFailures { get; set; }
        internal Action? Proving { get; set; }
        internal Action? Creating { get; set; }
        internal NativeViewportRetirement Proof { get; set; } = NativeViewportRetirement.Drained;
        internal Exception? Failure { get; set; }

        /// <summary>Records dimensions, invokes the optional creation callback and returns a new recording surface.</summary>
        /// <param name="width">Initial physical pixel width.</param>
        /// <param name="height">Initial physical pixel height.</param>
        public INativeViewportSurface CreateSurface(uint width, uint height)
        {
            events.Add($"create:{width}x{height}");
            Creating?.Invoke();
            return new Surface(events, width, height);
        }

        /// <summary>Records a proof attempt, invokes the optional callback and returns the configured proof and failure.</summary>
        /// <param name="failure">Receives the configured failure if the callback completes.</param>
        public NativeViewportRetirement EstablishRetirement(out Exception? failure)
        {
            events.Add("proof");
            Proving?.Invoke();
            failure = Failure;
            return Proof;
        }

        /// <summary>Records disposal and marks the lease unusable before throwing any configured cleanup failure.</summary>
        public void Dispose()
        {
            events.Add("graphics-dispose");
            _disposed = true;
            if (DisposeFailures-- > 0)
            {
                throw new InvalidOperationException("graphics");
            }
        }

        /// <summary>Asserts that no graphics disposal attempt has marked the lease unusable.</summary>
        internal void AssertUsable()
        {
            Assert.False(_disposed);
        }
    }

    /// <summary>Creates a recording surface with the supplied initial dimensions.</summary>
    /// <param name="events">Shared lifecycle event log.</param>
    /// <param name="width">Initial physical pixel width.</param>
    /// <param name="height">Initial physical pixel height.</param>
    private sealed class Surface(List<string> events, uint width, uint height) : INativeViewportSurface
    {
        internal Action? Disposing { get; set; }
        internal int DisposeFailures { get; set; }
        public uint PixelWidth { get; private set; } = width;
        public uint PixelHeight { get; private set; } = height;

        /// <summary>Records a resize and updates both physical dimensions.</summary>
        /// <param name="newWidth">Replacement pixel width.</param>
        /// <param name="newHeight">Replacement pixel height.</param>
        public void Resize(uint newWidth, uint newHeight)
        {
            events.Add($"resize:{newWidth}x{newHeight}");
            PixelWidth = newWidth;
            PixelHeight = newHeight;
        }

        /// <summary>Records surface disposal, invokes the optional callback and throws while configured failures remain.</summary>
        public void Dispose()
        {
            events.Add("surface-dispose");
            Disposing?.Invoke();
            if (DisposeFailures-- > 0)
            {
                throw new InvalidOperationException("surface");
            }
        }
    }

    /// <summary>Creates a recording renderer that initially reports ready and successful presentation.</summary>
    /// <param name="events">Shared lifecycle event log.</param>
    private sealed class Renderer(List<string> events) : INativeViewportRenderer
    {
        internal Action? Disposing { get; set; }
        internal Action? Initializing { get; set; }
        internal Action? Rendering { get; set; }
        internal bool Presented { get; set; } = true;
        internal int DisposeFailures { get; set; }
        internal NativeViewportFrame LastFrame { get; private set; }
        public NativeViewportRenderState State { get; set; } = NativeViewportRenderState.Ready;

        /// <summary>Reports that the recording renderer does not request continuous frames.</summary>
        public bool RequiresContinuousFrames => false;

        /// <summary>Accepts and discards state-change subscriptions because fixture state is driven directly.</summary>
        public event EventHandler? StateChanged
        {
            add { }
            remove { }
        }

        /// <summary>Records initialization and invokes the optional reentrant or failing callback.</summary>
        /// <param name="graphics">Supplied graphics lease; the fixture performs no native initialization.</param>
        public void Initialize(INativeViewportGraphicsLease graphics)
        {
            events.Add("initialize");
            Initializing?.Invoke();
        }

        /// <summary>Stores the exact frame, records callback entry and exit, and returns the configured presentation result.</summary>
        /// <param name="surface">Unused target surface; no pixels are rendered.</param>
        /// <param name="frame">Frame whose timestamp and bounded delta are retained for assertions.</param>
        public bool Render(INativeViewportSurface surface, in NativeViewportFrame frame)
        {
            LastFrame = frame;
            events.Add("render-start");
            Rendering?.Invoke();
            events.Add("render-end");
            return Presented;
        }

        /// <summary>Records renderer disposal, invokes the optional callback and throws while configured failures remain.</summary>
        public void Dispose()
        {
            events.Add("renderer-dispose");
            Disposing?.Invoke();
            if (DisposeFailures-- > 0)
            {
                throw new InvalidOperationException("renderer");
            }
        }
    }
}
