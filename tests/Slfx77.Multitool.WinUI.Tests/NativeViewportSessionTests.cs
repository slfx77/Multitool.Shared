using Slfx77.Multitool.WinUI.Rendering;
using Xunit;

namespace Slfx77.Multitool.WinUI.Tests;

public sealed class NativeViewportSessionTests
{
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

    private sealed class Provider(List<string> events, Graphics graphics) : INativeViewportGraphicsProvider
    {
        public INativeViewportGraphicsLease Acquire()
        {
            events.Add("acquire");
            return graphics;
        }
    }

    private sealed class Graphics(List<string> events) : INativeViewportGraphicsLease
    {
        private bool _disposed;
        internal int DisposeFailures { get; set; }
        internal Action? Proving { get; set; }
        internal Action? Creating { get; set; }
        internal NativeViewportRetirement Proof { get; set; } = NativeViewportRetirement.Drained;
        internal Exception? Failure { get; set; }

        public INativeViewportSurface CreateSurface(uint width, uint height)
        {
            events.Add($"create:{width}x{height}");
            Creating?.Invoke();
            return new Surface(events, width, height);
        }

        public NativeViewportRetirement EstablishRetirement(out Exception? failure)
        {
            events.Add("proof");
            Proving?.Invoke();
            failure = Failure;
            return Proof;
        }

        public void Dispose()
        {
            events.Add("graphics-dispose");
            _disposed = true;
            if (DisposeFailures-- > 0)
            {
                throw new InvalidOperationException("graphics");
            }
        }

        internal void AssertUsable()
        {
            Assert.False(_disposed);
        }
    }

    private sealed class Surface(List<string> events, uint width, uint height) : INativeViewportSurface
    {
        internal Action? Disposing { get; set; }
        internal int DisposeFailures { get; set; }
        public uint PixelWidth { get; private set; } = width;
        public uint PixelHeight { get; private set; } = height;

        public void Resize(uint newWidth, uint newHeight)
        {
            events.Add($"resize:{newWidth}x{newHeight}");
            PixelWidth = newWidth;
            PixelHeight = newHeight;
        }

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

    private sealed class Renderer(List<string> events) : INativeViewportRenderer
    {
        internal Action? Disposing { get; set; }
        internal Action? Initializing { get; set; }
        internal Action? Rendering { get; set; }
        internal bool Presented { get; set; } = true;
        internal int DisposeFailures { get; set; }
        internal NativeViewportFrame LastFrame { get; private set; }
        public NativeViewportRenderState State { get; set; } = NativeViewportRenderState.Ready;
        public bool RequiresContinuousFrames => false;

        public event EventHandler? StateChanged
        {
            add { }
            remove { }
        }

        public void Initialize(INativeViewportGraphicsLease graphics)
        {
            events.Add("initialize");
            Initializing?.Invoke();
        }

        public bool Render(INativeViewportSurface surface, in NativeViewportFrame frame)
        {
            LastFrame = frame;
            events.Add("render-start");
            Rendering?.Invoke();
            events.Add("render-end");
            return Presented;
        }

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
