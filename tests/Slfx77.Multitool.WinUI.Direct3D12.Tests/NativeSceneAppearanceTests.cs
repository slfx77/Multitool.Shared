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

    private static CameraPose Pose() => new(new Vector3(0f, 0f, -5f), Vector3.UnitZ, Vector3.UnitY);

    private static CameraLens Lens() => CameraLens.Perspective(1f, 0.1f, 100f);

    /// <summary>Builds an appearance with one lighting field overridden.</summary>
    private static NativeSceneAppearance Appearance(
        Vector3? background = null, Vector3? lightDirection = null, float intensity = 1f,
        Vector3? ambient = null)
    {
        return new NativeSceneAppearance(Pose(), Lens(), background ?? Vector3.Zero,
            lightDirection ?? -Vector3.UnitZ, intensity, ambient ?? Vector3.Zero);
    }

    [Fact]
    public void TheLightDirectionIsStoredNormalised()
    {
        // The shader multiplies by this directly, so an unnormalised direction would scale the
        // diffuse term by its magnitude rather than only pointing it.
        var appearance = Appearance(lightDirection: new Vector3(0f, 0f, -50f));

        Assert.Equal(1f, appearance.LightDirection.Length(), 5);
        Assert.Equal(new Vector3(0f, 0f, -1f), appearance.LightDirection);
    }

    [Fact]
    public void IntensityAndAmbientAreStoredExactlyAsGiven()
    {
        // These are linear radiance, not colours, so there is no upper bound to clamp to and no
        // normalisation to apply. Only the direction is a direction.
        var appearance = Appearance(intensity: 3.25f, ambient: new Vector3(4f, 0.5f, 0f));

        Assert.Equal(3.25f, appearance.LightIntensity);
        Assert.Equal(new Vector3(4f, 0.5f, 0f), appearance.Ambient);
    }

    [Fact]
    public void WithCameraCarriesEveryLightingValueAcrossUnchanged()
    {
        var original = Appearance(background: new Vector3(0.1f, 0.2f, 0.3f),
            lightDirection: new Vector3(1f, 2f, 3f), intensity: 2.5f,
            ambient: new Vector3(0.4f, 0.5f, 0.6f));

        var moved = original.WithCamera(new CameraPose(Vector3.One, -Vector3.UnitZ, Vector3.UnitY),
            CameraLens.Orthographic(10f, 1f, 50f));

        Assert.Equal(original.Background, moved.Background);
        Assert.Equal(original.LightDirection, moved.LightDirection);
        Assert.Equal(original.LightIntensity, moved.LightIntensity);
        Assert.Equal(original.Ambient, moved.Ambient);
    }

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
        for (var move = 0; move < 50; move++) moved = moved.WithCamera(Pose(), Lens());

        Assert.Equal(original.LightDirection, moved.LightDirection);
        Assert.Equal(original.LightIntensity, moved.LightIntensity);
        Assert.Equal(original.Ambient, moved.Ambient);
        Assert.Equal(original.Background, moved.Background);
    }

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

    [Fact]
    public void TheReplacementCameraIsValidatedRatherThanTakenOnTrust()
    {
        var original = Appearance();

        Assert.Throws<ArgumentNullException>(() => original.WithCamera(null!, Lens()));
        Assert.Throws<ArgumentNullException>(() => original.WithCamera(Pose(), null!));
    }

    [Fact]
    public void InvalidLightingIsRefusedAtConstruction()
    {
        // Delegated to SceneRenderParameters, so this is really a check that the delegation happens
        // at all: an appearance that skipped it would hand the shader a NaN or negative term.
        Assert.Throws<ArgumentOutOfRangeException>(() => Appearance(lightDirection: Vector3.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => Appearance(intensity: -1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => Appearance(background: new Vector3(2f, 0f, 0f)));
        Assert.Throws<ArgumentOutOfRangeException>(() => Appearance(ambient: new Vector3(-1f, 0f, 0f)));
    }

    [Fact]
    public void CreateFrameUsesTheAspectItIsGivenRatherThanTheValidationAspect()
    {
        // Construction validates at aspect one, which the type documents; the real surface aspect
        // arrives later. A frame that ignored its argument would render every viewport as square.
        var appearance = Appearance();

        Assert.Equal(1f, appearance.CreateFrame(1f).AspectRatio);
        Assert.Equal(2.5f, appearance.CreateFrame(2.5f).AspectRatio);
    }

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
}
