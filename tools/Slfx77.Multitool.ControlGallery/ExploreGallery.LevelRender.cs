// SPDX-License-Identifier: 0BSD
using System.Numerics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;

namespace Slfx77.Multitool.ControlGallery;

// Neversoft's LevelExportProjections and GlbRenderer.ApplyViewRotation, for
// the two static level samples. Do not change the orbit camera for a file export.
internal readonly record struct LevelRenderView(int Projection, int Direction, int Size)
{
    public float Azimuth => (Projection switch { 0 => 0, 1 => 45, _ => 30 }) + 90 * Direction;
    public float Elevation => Projection switch { 0 => 90, 1 => 30, _ => 25.65891f };
    public string Suffix => (Projection == 2 ? "_tri_" : "_") + (Projection == 0
        ? new[] { "n", "e", "s", "w" }[Direction] : new[] { "ne", "nw", "sw", "se" }[Direction]);

    // Each sample stores static glTF positions with Y up. The native software
    // exporter evaluates X,-Z,Y and measures screen Y down. Fit the visible
    // scene after node transforms, including any enabled overlay primitives.
    public NativeSceneCaptureRequest Frame(ModelDocument doc, CancellationToken token, double seconds = 0)
    {
        var (sa, ca) = MathF.SinCos(Azimuth * MathF.PI / 180);
        var (st, ct) = MathF.SinCos(Elevation * MathF.PI / 180);
        var eye = new Vector3(ca * ct, st, -sa * ct);
        var up = new Vector3(-st * ca, ct, st * sa);
        var right = new Vector3(-sa, 0, -ca);
        var min = new Vector3(float.PositiveInfinity);
        var max = new Vector3(float.NegativeInfinity);
        void Include(int index, Matrix4x4 parent)
        {
            token.ThrowIfCancellationRequested();
            var node = doc.Nodes[index];
            var world = node.LocalTransform * parent;
            if (node.MeshIndex is int mesh)
            {
                foreach (var part in doc.Meshes[mesh].Primitives)
                {
                    foreach (var vertex in part.Vertices)
                    {
                        var v = Vector3.Transform(vertex.Position, world);
                        var p = new Vector3(Vector3.Dot(v, right), Vector3.Dot(v, up), Vector3.Dot(v, eye));
                        min = Vector3.Min(min, p);
                        max = Vector3.Max(max, p);
                    }
                }
            }
            foreach (int child in node.Children) Include(child, world);
        }
        foreach (int index in doc.Scenes[doc.DefaultSceneIndex].RootNodeIndices) Include(index, Matrix4x4.Identity);
        var span = max - min;
        if (!(span.X > 0 && span.Y > 0) || !float.IsFinite(span.Length()))
            throw new InvalidDataException("The level has no visible surface from this direction.");

        var center = (min + max) * .5f;
        var target = right * center.X + up * center.Y + eye * center.Z;
        var distance = span.Length() * 2;
        var camera = new CameraPose(target + eye * distance, -eye, up);
        var length = Math.Max(span.X, span.Y);
        int width = span.X == length ? Size : Math.Max(1, (int)(Size * span.X / length));
        int height = span.Y == length ? Size : Math.Max(1, (int)(Size * span.Y / length));
        float extent = Math.Max(span.Y, span.X * height / width);
        var appearance = new NativeSceneAppearance(camera, CameraLens.Orthographic(extent, .01f, distance * 3),
            Vector3.Zero, Vector3.Normalize(new Vector3(-1, 2, 1)), 1f, new Vector3(.45f), false);
        return new NativeSceneCaptureRequest(width, height, appearance)
        {
            BackgroundAlpha = 0, AnimationLayers = [], TimeSeconds = seconds
        };
    }
}

internal sealed partial class ExploreGallery
{
    private sealed class LevelRenderOptions
    {
        private readonly ComboBox _projection, _direction;
        private readonly NumberBox _size = new()
        {
            Header = "Long edge (px)", Minimum = 64, Maximum = 4096, Value = 1536, SmallChange = 64, LargeChange = 512,
            SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Inline, MinWidth = 0
        };
        private readonly TextBlock _angles = Label("", "ExploreMetadataStyle");
        public StackPanel Panel { get; }
        public bool Valid => _size.Value is >= 64 and <= 4096 && Math.Truncate(_size.Value) == _size.Value
            && _projection.SelectedIndex >= 0 && _direction.SelectedIndex >= 0;
        public LevelRenderView View => new(_projection.SelectedIndex, _direction.SelectedIndex, (int)_size.Value);
        public event Action? Changed;

        public LevelRenderOptions(string id)
        {
            _projection = Options(id + ".Projection", "Projection", ["Orthographic (top-down)", "Isometric", "Trimetric"]);
            _direction = Options(id + ".Direction", "Direction", []);
            _projection.Header = "Projection";
            _direction.Header = "Direction";
            AutomationProperties.SetAutomationId(_size, id + ".LongEdge");
            AutomationProperties.SetAutomationId(_angles, id + ".Angles");
            Panel = Column(Label("Render", "ExploreSectionHeadingStyle"), _projection, _direction, _size, _angles);
            _projection.SelectionChanged += (_, _) =>
            {
                _direction.ItemsSource = _projection.SelectedIndex == 0
                    ? new[] { "North at top", "East at top", "South at top", "West at top" }
                    : new[] { "From the NE", "From the NW", "From the SW", "From the SE" };
                _direction.SelectedIndex = 0;
                Update();
            };
            _projection.SelectedIndex = 1;
            _direction.SelectionChanged += (_, _) => Update();
            _size.ValueChanged += (_, _) => Update();
            Update();
        }

        private void Update()
        {
            _angles.Text = Valid ? $"{View.Azimuth:0}° azimuth · {View.Elevation:0.##}° elevation"
                : "Enter a whole number from 64 to 4096.";
            Changed?.Invoke();
        }
    }
}
