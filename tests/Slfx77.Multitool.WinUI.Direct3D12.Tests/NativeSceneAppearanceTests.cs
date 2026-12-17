using System.Numerics;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Pins which parts of an appearance are normalised on the way in and which are kept raw.</summary>
/// <remarks>
///     The type stores a normalised light direction but keeps intensity and ambient exactly as given,
///     and <c>WithCamera</c> must carry all of that across unchanged while leaving the original alone.
///     Those are easy to get wrong in opposite directions: clamping ambient the way a colour would be
///     clamped loses linear radiance above one, and copying a raw direction instead of the normalised
///     one scales the whole lighting term by the caller's arbitrary magnitude.
///     <para>
///         One claim in the type's own documentation is <b>not</b> asserted here. <c>WithCamera</c>
///         says it avoids renormalising, but renormalising a unit vector is a fixed point in Float32,
///         so no test can distinguish an implementation that renormalises from one that does not. A
///         case was written for it, found to survive a deliberate mutation, and rewritten to assert
///         only that repeated camera changes accumulate no lighting change at all.
///     </para>
/// </remarks>
public sealed class NativeSceneAppearanceTests
{
    /// <summary>Contained framing survives every appearance copy without changing the declared lens or source appearance.</summary>
    [Fact]
    public void PreferredAspectSurvivesCameraFillAndBackgroundChanges()
    {
        var original = Appearance();
        var framed = original.WithPreferredAspectRatio(4d / 3)
            .WithCamera(Pose(), Lens()).WithWireframe(true).WithScreenBackground(null);
        var camera = framed.CreateFrame(101, 60);
        var parameters = framed.CreateParameters(camera);

        Assert.Null(original.PreferredAspectRatio);
        Assert.Equal(4d / 3, framed.PreferredAspectRatio);
        Assert.Equal(80f / 60, camera.AspectRatio);
        Assert.Equal(4d / 3, parameters.PreferredAspectRatio);
        Assert.Equal(1f, camera.Lens.VerticalExtent);
        Assert.True(parameters.Wireframe);
        Assert.Equal(original.Background, parameters.Background);
        var unframed = framed.WithPreferredAspectRatio(null);
        Assert.Equal(101f / 60, unframed.CreateFrame(101, 60).AspectRatio);
        Assert.Null(unframed.CreateParameters(unframed.CreateFrame(101, 60)).PreferredAspectRatio);
    }

    /// <summary>The opt-in fit does not replace an authored lens's independent crop-to-fill declaration.</summary>
    [Fact]
    public void PreferredAspectDoesNotRewriteAuthoredLens()
    {
        var lens = CameraLens.AuthoredPerspective(1, .1, 100, 2);
        var appearance = Appearance().WithCamera(Pose(), lens).WithPreferredAspectRatio(1);
        var frame = appearance.CreateFrame(120, 80);
        Assert.Same(lens, frame.Lens);
        Assert.Equal(2d, frame.Lens.AuthoredAspectRatio);
        Assert.Equal(1f, frame.AspectRatio);
        Assert.Equal(new CameraFrame(Pose(), lens, 1).Projection, frame.Projection);
    }

    /// <summary>Invalid active ratios fail before an appearance can be published.</summary>
    [Theory]
    [InlineData(0d)]
    [InlineData(-1d)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void InvalidPreferredAspectIsRefused(double ratio)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Appearance().WithPreferredAspectRatio(ratio));
    }

    /// <summary>Camera movement retains wireframe and its material settings until an explicit fill change.</summary>
    [Fact]
    public void WireframeSurvivesCameraChangesAndFlowsIntoRenderParameters()
    {
        var solid = Appearance();
        var wireframe = solid.WithWireframe(true);
        var moved = wireframe.WithCamera(new CameraPose(new Vector3(4, 5, 6), -Vector3.UnitZ,
            Vector3.UnitY), CameraLens.Orthographic(3, 0.1f, 100));
        var parameters = moved.CreateParameters(moved.CreateFrame(1.5f), 0.25f);

        Assert.False(solid.Wireframe);
        Assert.True(parameters.Wireframe);
        Assert.Equal(0.25f, parameters.BackgroundAlpha);
        Assert.Equal(solid.Background, moved.Background);
        Assert.Equal(solid.Ambient, moved.Ambient);
        Assert.Equal(solid.LightDirection, moved.LightDirection);
        var filled = moved.WithWireframe(false);
        Assert.False(filled.CreateParameters(filled.CreateFrame(1.5f)).Wireframe);
        Assert.Same(moved.Camera, filled.Camera);
        Assert.Same(moved.Lens, filled.Lens);
    }

    /// <summary>Creates a camera at negative Z looking along positive Z with Y up.</summary>
    private static CameraPose Pose()
    {
        return new CameraPose(new Vector3(0f, 0f, -5f), Vector3.UnitZ, Vector3.UnitY);
    }

    /// <summary>Creates the finite perspective lens used by the appearance fixtures.</summary>
    private static CameraLens Lens()
    {
        return CameraLens.Perspective(1f, 0.1f, 100f);
    }

    /// <summary>Builds an appearance with one lighting field overridden.</summary>
    private static NativeSceneAppearance Appearance(
        Vector3? background = null, Vector3? lightDirection = null, float intensity = 1f,
        Vector3? ambient = null)
    {
        return new NativeSceneAppearance(Pose(), Lens(), background ?? Vector3.Zero,
            lightDirection ?? -Vector3.UnitZ, intensity, ambient ?? Vector3.Zero);
    }

    /// <summary>A scaled light direction is stored with unit length and the same orientation.</summary>
    [Fact]
    public void TheLightDirectionIsStoredNormalised()
    {
        // The shader multiplies by this directly, so an unnormalised direction would scale the
        // diffuse term by its magnitude rather than only pointing it.
        var appearance = Appearance(lightDirection: new Vector3(0f, 0f, -50f));

        Assert.Equal(1f, appearance.LightDirection.Length(), 5);
        Assert.Equal(new Vector3(0f, 0f, -1f), appearance.LightDirection);
    }

    /// <summary>Intensity and ambient radiance above one are retained without color-range clamping.</summary>
    [Fact]
    public void IntensityAndAmbientAreStoredExactlyAsGiven()
    {
        // These are linear radiance, not colours, so there is no upper bound to clamp to and no
        // normalisation to apply. Only the direction is a direction.
        var appearance = Appearance(intensity: 3.25f, ambient: new Vector3(4f, 0.5f, 0f));

        Assert.Equal(3.25f, appearance.LightIntensity);
        Assert.Equal(new Vector3(4f, 0.5f, 0f), appearance.Ambient);
    }

    /// <summary>Replacing camera pose and lens preserves background, light direction, intensity and ambient.</summary>
    [Fact]
    public void WithCameraCarriesEveryLightingValueAcrossUnchanged()
    {
        var original = Appearance(new Vector3(0.1f, 0.2f, 0.3f),
            new Vector3(1f, 2f, 3f), 2.5f,
            new Vector3(0.4f, 0.5f, 0.6f));

        var moved = original.WithCamera(new CameraPose(Vector3.One, -Vector3.UnitZ, Vector3.UnitY),
            CameraLens.Orthographic(10f, 1f, 50f));

        Assert.Equal(original.Background, moved.Background);
        Assert.Equal(original.LightDirection, moved.LightDirection);
        Assert.Equal(original.LightIntensity, moved.LightIntensity);
        Assert.Equal(original.Ambient, moved.Ambient);
    }

    /// <summary>Fifty camera replacements leave all stored lighting and background values equal to the original.</summary>
    [Fact]
    public void RepeatedCameraChangesDoNotAccumulateAnyLightingChange()
    {
        // Fifty moves rather than one, because a per-call change too small to see once would show
        // here. Note this does NOT prove the implementation avoids renormalising: renormalising a
        // unit vector is a fixed point in Float32, so that particular claim in the type's
        // documentation is not observable from outside and is deliberately not asserted.
        var original = Appearance(lightDirection: new Vector3(1f, 2f, 3f), intensity: 2.5f,
            ambient: new Vector3(0.4f, 0.5f, 0.6f));
        var moved = original;
        for (var move = 0; move < 50; move++)
        {
            moved = moved.WithCamera(Pose(), Lens());
        }

        Assert.Equal(original.LightDirection, moved.LightDirection);
        Assert.Equal(original.LightIntensity, moved.LightIntensity);
        Assert.Equal(original.Ambient, moved.Ambient);
        Assert.Equal(original.Background, moved.Background);
    }

    /// <summary>Camera replacement creates a different camera while preserving the original camera and lens references.</summary>
    [Fact]
    public void WithCameraLeavesTheSourceUntouched()
    {
        var original = Appearance();
        var camera = original.Camera;
        var lens = original.Lens;

        var moved = original.WithCamera(new CameraPose(new Vector3(9f, 9f, 9f), -Vector3.UnitZ,
            Vector3.UnitY), CameraLens.Orthographic(3f, 1f, 9f));

        Assert.Same(camera, original.Camera);
        Assert.Same(lens, original.Lens);
        Assert.NotSame(original.Camera, moved.Camera);
    }

    /// <summary>Camera replacement rejects a missing pose or lens.</summary>
    [Fact]
    public void TheReplacementCameraIsValidatedRatherThanTakenOnTrust()
    {
        var original = Appearance();

        Assert.Throws<ArgumentNullException>(() => original.WithCamera(null!, Lens()));
        Assert.Throws<ArgumentNullException>(() => original.WithCamera(Pose(), null!));
    }

    /// <summary>Appearance construction rejects zero light direction, negative radiance and out-of-range background color.</summary>
    [Fact]
    public void InvalidLightingIsRefusedAtConstruction()
    {
        // Delegated to SceneRenderParameters, so this is really a check that the delegation happens
        // at all: an appearance that skipped it would hand the shader a NaN or negative term.
        Assert.Throws<ArgumentOutOfRangeException>(() => Appearance(lightDirection: Vector3.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => Appearance(intensity: -1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => Appearance(new Vector3(2f, 0f, 0f)));
        Assert.Throws<ArgumentOutOfRangeException>(() => Appearance(ambient: new Vector3(-1f, 0f, 0f)));
    }

    /// <summary>Created frames retain the requested aspect ratio, including a nonsquare viewport.</summary>
    [Fact]
    public void CreateFrameUsesTheAspectItIsGivenRatherThanTheValidationAspect()
    {
        // Construction validates at aspect one, which the type documents; the real surface aspect
        // arrives later. A frame that ignored its argument would render every viewport as square.
        var appearance = Appearance();

        Assert.Equal(1f, appearance.CreateFrame(1f).AspectRatio);
        Assert.Equal(2.5f, appearance.CreateFrame(2.5f).AspectRatio);
    }

    /// <summary>Render parameters carry the appearance intensity and ambient with the supplied frame's eye position.</summary>
    [Fact]
    public void CreateParametersReusesTheStoredLightingWithTheSuppliedFrame()
    {
        var appearance = Appearance(lightDirection: new Vector3(0f, 1f, 0f), intensity: 2f,
            ambient: new Vector3(0.25f, 0f, 0f));
        var frame = appearance.CreateFrame(1.5f);

        var parameters = appearance.CreateParameters(frame);

        Assert.Equal(2f, parameters.LightDirectionAndIntensity.W);
        Assert.Equal(0.25f, parameters.Ambient.X);
        Assert.Equal(frame.Pose.Position, parameters.Eye);
    }

    /// <summary>
    ///     Naming a screen background keeps every other value exactly, and every later camera and fill change keeps the
    ///     same source instance, so a camera move can never drop the background.
    /// </summary>
    [Fact]
    public void ScreenBackgroundSurvivesCameraAndFillChanges()
    {
        var source = new ScreenBackgroundTestSource(12, 1);
        var original = Appearance(new Vector3(0.1f, 0.2f, 0.3f), new Vector3(1f, 2f, 3f), 2.5f,
            new Vector3(0.4f, 0.5f, 0.6f)).WithWireframe(true);

        var named = original.WithScreenBackground(source);

        Assert.Null(original.ScreenBackground);
        Assert.Same(source, named.ScreenBackground);
        Assert.Same(original.Camera, named.Camera);
        Assert.Same(original.Lens, named.Lens);
        Assert.Equal(original.Background, named.Background);
        Assert.Equal(original.LightDirection, named.LightDirection);
        Assert.Equal(original.LightIntensity, named.LightIntensity);
        Assert.Equal(original.Ambient, named.Ambient);
        Assert.True(named.Wireframe);
        var moved = named.WithCamera(new CameraPose(Vector3.One, -Vector3.UnitZ, Vector3.UnitY),
            CameraLens.Orthographic(10f, 1f, 50f));
        Assert.Same(source, moved.ScreenBackground);
        Assert.Same(source, moved.WithWireframe(false).ScreenBackground);
        Assert.Null(moved.WithScreenBackground(null).ScreenBackground);
    }

    /// <summary>Render parameters carry the named source; a portable capture state restores none.</summary>
    [Fact]
    public void ParametersCarryTheSourceAndCaptureStatesCarryNone()
    {
        var source = new ScreenBackgroundTestSource();
        var plain = Appearance();
        var named = plain.WithScreenBackground(source);

        Assert.Same(source, named.CreateParameters(named.CreateFrame(1.5f)).ScreenBackground);
        Assert.Null(plain.CreateParameters(plain.CreateFrame(1.5f)).ScreenBackground);
        var state = new SceneCaptureState(0, 320, 200, named.Camera, named.Lens, named.Background,
            named.LightDirection, named.Ambient, named.LightIntensity, false, null, 0, 0);
        Assert.Null(NativeSceneAppearance.FromCaptureState(state).ScreenBackground);
    }

    /// <summary>A screen background draws every pixel opaque, so parameters refuse a translucent clear beneath it.</summary>
    /// <remarks>Control: the same translucent clear without a source is accepted.</remarks>
    [Fact]
    public void TranslucentClearUnderAScreenBackgroundIsRefused()
    {
        var plain = Appearance();
        var named = plain.WithScreenBackground(new ScreenBackgroundTestSource());

        Assert.Throws<ArgumentException>(() => named.CreateParameters(named.CreateFrame(1f), 0.5f));
        Assert.Equal(0.5f, plain.CreateParameters(plain.CreateFrame(1f), 0.5f).BackgroundAlpha);
        Assert.Equal(1f, named.CreateParameters(named.CreateFrame(1f)).BackgroundAlpha);
    }
}
