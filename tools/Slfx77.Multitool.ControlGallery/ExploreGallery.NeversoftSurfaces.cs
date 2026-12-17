// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models.Import;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    // Only the gallery understands these particular Neversoft review files. Keep game-specific
    // interpretation out of the shared GLB importer and the native renderer.
    private sealed class PsxSurfaces
    {
        private readonly Dictionary<(int, int), Surface> _surfaces = [];
        private readonly Pulse[] _channels;
        public ModelDocument Document { get; }
        public SceneAnimationTimeline? Timeline { get; }
        public bool HasPulses { get; }
        public bool HasWibbles { get; }

        private sealed record Surface(ScenePrimitive Primitive, byte[]? Pulses, bool Motion);
        private sealed record Pulse(float[][] PortableKeys, int[] Intervals, int KeyIndex, int Accumulator,
            bool PortableDisplayInterpolation)
        {
            // The four channels in the Hangar are stored in linear space. The game starts at a
            // different point in each cycle. Match the 12-bit interpolation in the review board.
            public Vector3 Sample(int frame)
            {
                int key = KeyIndex;
                int cycle = Intervals.Sum();
                int time = cycle == 0 ? 0 : (frame + Accumulator) % cycle;
                while (cycle != 0 && time >= Intervals[key])
                {
                    time -= Intervals[key];
                    key = (key + 1) % Intervals.Length;
                }
                static Vector3 Rgb(float[] rgb) => new(rgb[0], rgb[1], rgb[2]);
                float weight = cycle == 0 ? 0 : ((time << 12) / Intervals[key]) / 4096f;
                return Vector3.Lerp(Rgb(PortableKeys[key]), Rgb(PortableKeys[(key + 1) % PortableKeys.Length]), weight);
            }
        }

        private PsxSurfaces(ModelDocument document, Pulse[] channels, Dictionary<(int, int), byte[]> animated,
            CancellationToken token)
        {
            Document = document;
            _channels = channels;
            for (int mesh = 0; mesh < document.Meshes.Count; mesh++)
            {
                token.ThrowIfCancellationRequested();
                var primitives = document.Meshes[mesh].Primitives;
                for (int index = 0; index < primitives.Count; index++)
                {
                    var primitive = primitives[index];
                    animated.TryGetValue((mesh, index), out var pulses);
                    var uv = primitive.AdditionalTextureCoordinates;
                    bool motion = uv.Count == 3 && uv[2].Values.Any(v => v.X > 0 && v.Y < 1);
                    if (pulses is null && !motion) continue;
                    if (pulses is not null && pulses.Length != primitive.Vertices.Count)
                        throw new InvalidDataException("The Hangar color stream has a different vertex count.");
                    _surfaces.Add((mesh, index), new Surface(primitive, pulses, motion));
                    HasPulses |= pulses is not null;
                    HasWibbles |= motion;
                }
            }
            if (_surfaces.Count != 0) Timeline = new SceneAnimationTimeline(document, [], token);
        }

        public static PsxSurfaces Read(byte[] bytes, string name, CancellationToken token)
        {
            int length = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(12));
            var json = JsonNode.Parse(bytes.AsSpan(20, length))!.AsObject();
            var scene = json["scenes"]![json["scene"]?.GetValue<int>() ?? 0]!;
            var channels = scene["extras"]?["neversoftColourPulseChannels"]?.Deserialize<Pulse[]>(JsonSerializerOptions.Web) ?? [];
            foreach (var pulse in channels)
            {
                if (pulse.PortableDisplayInterpolation || pulse.Intervals.Length == 0 ||
                    pulse.PortableKeys.Length != pulse.Intervals.Length || pulse.PortableKeys.Any(v => v.Length < 3) ||
                    pulse.Intervals.Any(v => v is < 0 or > 65535) || pulse.Accumulator is < 0 or > 65535 ||
                    (uint)pulse.KeyIndex >= pulse.Intervals.Length)
                    throw new InvalidDataException("Unsupported PlayStation pulse channel in the review file.");
            }
            var flags = new Dictionary<(int, int), byte[]>();
            var meshes = json["meshes"]!.AsArray();
            var binary = bytes.AsSpan(checked(28 + length));
            for (int mesh = 0; mesh < meshes.Count; mesh++)
            {
                token.ThrowIfCancellationRequested();
                if (meshes[mesh]!["extras"]?["neversoftPsxVertexCarriers"]?.GetValue<int>() != 1) continue;
                var list = meshes[mesh]!["primitives"]!.AsArray();
                for (int index = 0; index < list.Count; index++)
                {
                    var attributes = list[index]!["attributes"]!.AsObject();
                    if (channels.Length > 0 && attributes["COLOR_1"] is { } flag)
                    {
                        var accessor = json["accessors"]![flag.GetValue<int>()]!;
                        if (ReadCodes(json, accessor, binary, channels.Length) is { } codes)
                            flags.Add((mesh, index), codes);
                    }
                    // COLOR_0 already holds the portable colors. Only edit the preview's JSON copy.
                    attributes.Remove("_PSX_COLOR_0");
                    attributes.Remove("COLOR_1");
                }
            }
            var header = JsonSerializer.SerializeToUtf8Bytes(json);
            int padded = checked(header.Length + 3) & ~3;
            var copy = new byte[checked(bytes.Length - length + padded)];
            bytes.AsSpan(0, 20).CopyTo(copy);
            BinaryPrimitives.WriteInt32LittleEndian(copy.AsSpan(8), copy.Length);
            BinaryPrimitives.WriteInt32LittleEndian(copy.AsSpan(12), padded);
            header.CopyTo(copy, 20);
            copy.AsSpan(20 + header.Length, padded - header.Length).Fill(32);
            bytes.AsSpan(20 + length).CopyTo(copy.AsSpan(20 + padded));
            var doc = SceneGlbImporter.Read(copy, name, cancellationToken: token);
            return new PsxSurfaces(doc, channels, flags, token);
        }

        private static byte[]? ReadCodes(JsonObject json, JsonNode accessor, ReadOnlySpan<byte> binary, int channels)
        {
            if (accessor["type"]?.GetValue<string>() != "VEC4" || accessor["normalized"]?.GetValue<bool>() != true ||
                accessor["componentType"]?.GetValue<int>() != 5123 || accessor["sparse"] is not null)
                throw new InvalidDataException("Expected normalized unsigned short PlayStation color flags.");
            var view = json["bufferViews"]![accessor["bufferView"]!.GetValue<int>()]!;
            var data = binary.Slice(view["byteOffset"]?.GetValue<int>() ?? 0, view["byteLength"]!.GetValue<int>());
            int start = accessor["byteOffset"]?.GetValue<int>() ?? 0;
            int stride = view["byteStride"]?.GetValue<int>() ?? 8;
            int count = accessor["count"]!.GetValue<int>();
            if (start < 0 || stride < 8 || count <= 0 || start + (count - 1L) * stride + 8 > data.Length)
                throw new InvalidDataException("Invalid PlayStation color stream extent.");
            byte[]? result = null;
            for (int i = 0; i < count; i++)
            {
                int lane = BinaryPrimitives.ReadUInt16LittleEndian(data[(start + i * stride + 6)..]);
                if (lane == 0) continue;
                if (lane % 257 != 0 || lane / 257 > channels)
                    throw new InvalidDataException("Invalid PlayStation pulse channel.");
                (result ??= new byte[count])[i] = (byte)(lane / 257);
            }
            return result;
        }

        private static readonly int[] Sine =
        [
            0,401,799,1189,1567,1931,2276,2598,2896,3166,3406,3612,3784,3920,4017,4076,
            4096,4076,4017,3920,3784,3612,3406,3166,2896,2598,2276,1931,1567,1189,799,401,
            0,-401,-799,-1189,-1567,-1931,-2276,-2598,-2896,-3166,-3406,-3612,-3784,-3920,-4017,-4076,
            -4096,-4076,-4017,-3920,-3784,-3612,-3406,-3166,-2896,-2598,-2276,-1931,-1567,-1189,-799,-401
        ];

        private static Vector2 Shift(Vector2 velocity, Vector2 wave, Vector2 size, int frame)
        {
            // Each auxiliary UV's stored V was pre-flipped for Blender on export.
            if (size.X <= 0 || size.Y >= 1) return default;
            int phase = (int)Math.Floor(frame * (double)wave.X / 1024);
            int packed = (int)MathF.Round(1 - wave.Y);
            float Delta(double speed, int parameters, float extent)
            {
                int wobble = (Sine[(phase + 4 * (parameters & 15)) & 63] * ((parameters >> 4) & 15)) >> 4;
                return (float)((Math.Floor(frame * speed / 16) + wobble) / (256 * Math.Max(1, extent)));
            }
            return new Vector2(Delta(velocity.X, packed >> 8, size.X), Delta(1 - velocity.Y, packed, 1 - size.Y));
        }

        public NativeSceneSurfaceFrame Sample(double seconds, int enabled)
        {
            int frame = (int)Math.Floor(seconds * 60 % 0x100000);
            var colors = _channels.Select(pulse => pulse.Sample((enabled & 1) != 0 ? frame : 0)).ToArray();
            var samples = new Dictionary<(int, int), NativeSceneSurfaceVertex[]>(_surfaces.Count);
            foreach (var (key, surface) in _surfaces)
            {
                bool shift = surface.Motion && (enabled & 2) != 0;
                if (!shift && surface.Pulses is null) continue;
                var source = surface.Primitive.Vertices;
                var uv = surface.Primitive.AdditionalTextureCoordinates;
                var values = new NativeSceneSurfaceVertex[source.Count];
                for (int i = 0; i < source.Count; i++)
                {
                    var vertex = source[i];
                    int code = surface.Pulses?[i] ?? 0;
                    var rgb = code == 0 ? new Vector3(vertex.Color.X, vertex.Color.Y, vertex.Color.Z) : colors[code - 1];
                    var offset = shift ? Shift(uv[0].Values[i], uv[1].Values[i], uv[2].Values[i], frame) : default;
                    values[i] = new NativeSceneSurfaceVertex(rgb, vertex.TexCoord + offset);
                }
                samples.Add(key, values);
            }
            return (mesh, primitive) => samples.GetValueOrDefault((mesh, primitive));
        }
    }

    private sealed class SurfacePlayback
    {
        private readonly CheckBox _pulses = new() { Content = "Color pulses", IsChecked = true, MinWidth = 0 };
        private readonly CheckBox _motion = new() { Content = "Texture wibbles", IsChecked = true, MinWidth = 0 };
        private readonly TextBlock _status = Label("", "ExploreMetadataStyle");
        private readonly NativeSceneView _view;
        private PsxSurfaces? _active;
        private volatile int _enabled = 3;
        public Expander Panel { get; }

        public SurfacePlayback(NativeSceneView view, string prefix)
        {
            _view = view;
            Panel = new Expander
            {
                Header = "Surface animations", HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch, Content = Column(ToolBar(_pulses, _motion), _status)
            };
            AutomationProperties.SetAutomationId(Panel, prefix + ".Surface");
            AutomationProperties.SetAutomationId(_pulses, prefix + ".Pulses");
            AutomationProperties.SetAutomationId(_motion, prefix + ".Wibbles");
            AutomationProperties.SetAutomationId(_status, prefix + ".SurfaceStatus");
            _pulses.Click += (_, _) => Update();
            _motion.Click += (_, _) => Update();
            Bind(null);
        }

        public NativeSceneSurfaceAnimation? Animation(PsxSurfaces? source) =>
            source?.Timeline is null ? null : seconds => source.Sample(seconds, _enabled);

        public NativeSceneSurfaceAnimation? Freeze(PsxSurfaces? source)
        {
            int flags = _enabled;
            return source?.Timeline is null ? null : seconds => source.Sample(seconds, flags);
        }

        public void SetActive(bool active)
        {
            _view.StateChanged -= Retry;
            if (active && _active?.Timeline is not null) Update();
        }

        public void Bind(PsxSurfaces? source)
        {
            _view.StateChanged -= Retry;
            _active = source;
            _pulses.IsEnabled = source?.HasPulses == true;
            _motion.IsEnabled = source?.HasWibbles == true;
            Panel.IsExpanded = source?.Timeline is not null;
            if (!Panel.IsExpanded)
            {
                _status.Text = "No surface animation in this mesh.";
                return;
            }
            Update();
        }

        private void Retry(object? sender, EventArgs args)
        {
            _view.StateChanged -= Retry;
            Update();
        }

        private void Update()
        {
            _enabled = (_pulses.IsChecked == true ? 1 : 0) | (_motion.IsChecked == true ? 2 : 0);
            if (_active?.Timeline is not { } timeline) return;
            var state = _view.Snapshot;
            if (!ReferenceEquals(state.AnimationTimeline, timeline)) return;
            _view.StateChanged -= Retry;
            bool colors = _active.HasPulses && (_enabled & 1) != 0;
            bool motion = _active.HasWibbles && (_enabled & 2) != 0;
            bool playing = colors || motion;
            if (!playing && state.IsPlaying) _view.Pause();
            if (playing ? !state.IsPlaying && !_view.PlayTimeline(timeline) : !_view.SeekTimeline(timeline, 0))
            {
                if (_view.Snapshot.Failure is { } error) _status.Text = error.Message;
                else
                {
                    _status.Text = "Waiting for the viewport…";
                    _view.StateChanged += Retry;
                }
                return;
            }
            _status.Text = (colors, motion) switch
            {
                (true, true) => "Playing both effects",
                (true, false) => "Playing color pulses",
                (false, true) => "Playing texture wibbles",
                _ => "Original colors and texture coordinates"
            };
        }
    }
}
