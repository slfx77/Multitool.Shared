// SPDX-License-Identifier: 0BSD
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Slfx77.Multitool.WinUI.Layout;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed partial class NmtMeshPane
    {
        private const string RigFolder = "THUG2 / DATAP · Animation rigs";
        private Action? _restoreMeshes;
        private bool _meshPageActive = true;

        // The seven original sources are RW or PSX. Only this PS2 scene review offers source-rig selection.
        private void OpenRigs()
        {
            if (_job != null || _closed || _restoreMeshes != null) return;
            var workspace = _browser.Workspace;
            var previous = (workspace.BrowserHeader, workspace.BrowserContent, workspace.PreviewHeader,
                workspace.PreviewContent, workspace.InspectorHeader, workspace.InspectorContent);
            var rig = new RigReview(Read<RigCatalog>("NeversoftRigs"));
            _restoreMeshes = () =>
            {
                _restoreMeshes = null;
                workspace.BrowserHeader = previous.BrowserHeader;
                workspace.BrowserContent = previous.BrowserContent;
                workspace.PreviewHeader = previous.PreviewHeader;
                workspace.PreviewContent = previous.PreviewContent;
                workspace.InspectorHeader = previous.InspectorHeader;
                workspace.InspectorContent = previous.InspectorContent;
                SetActive(_meshPageActive);
            };
            SetActive(_meshPageActive);
            _header.Toolbar!.SourcePath = RigFolder;
            _header.SourceLabel = "Tony Hawk’s Underground 2";
            _header.PlatformLabel = "PS2";
            workspace.BrowserHeader = Label("Character skeleton", "BodyStrongTextBlockStyle");
            workspace.BrowserContent = rig.Browser;
            workspace.PreviewHeader = rig.Title;
            workspace.PreviewContent = rig.Preview;
            workspace.InspectorHeader = Label("Animations", "BodyStrongTextBlockStyle");
            workspace.InspectorContent = rig.Inspector;
        }
    }

    private sealed record RigJoint(string Label, int Parent, double[] Position);
    private sealed record RigSource(string File, int Tracks, string? Error, int[]? Mapping);
    private sealed record RigClip(string Name, double Seconds, int Tracks);
    private sealed record RigBank(string Name, RigClip[] Clips);
    private sealed record RigCatalog(string Target, RigJoint[] Joints, RigSource[] Sources, RigBank[] Banks);

    private sealed class RigReview
    {
        private readonly RigCatalog _data;
        private readonly TextBlock _rig = Label("", "ExploreMetadataStyle");
        private readonly TextBlock _summary = Label("", "ExploreMetadataStyle");
        private readonly TextBlock _message = Label("", "ExploreMetadataStyle");
        private readonly TextBlock _status = Label("", "BodyStrongTextBlockStyle");
        private readonly TextBlock _detail = Label("");
        private readonly TextBlock _checks = Label("", "ExploreMetadataStyle");
        private readonly ListView _bones = new() { SelectionMode = ListViewSelectionMode.Single };
        private readonly Canvas _pose = new() { Width = 600, Height = 560 };
        private readonly TextBox _jointQuery = new() { PlaceholderText = "Find a joint" };
        private readonly TextBox _query = new() { PlaceholderText = "Find a clip" };
        private readonly CheckBox _show = ToolCheck("Show all", false);
        private readonly Button _reset, _all, _none;
        private readonly StackPanel _clips = new() { Spacing = 3 };
        private readonly HashSet<RigClip> _excluded = [];
        private readonly bool[] _banks = [true, false, true];
        private RigSource? _source;
        private int[] _reverse = [];
        private int _joint = 4;
        private double _angle = 18;
        private int _page;
        private bool _refreshing;

        public FrameworkElement Browser { get; }
        public FrameworkElement Preview { get; }
        public FrameworkElement Title { get; }
        public FrameworkElement Inspector { get; }

        public RigReview(RigCatalog data)
        {
            _data = data;
            Id(_jointQuery, "SearchJoints");
            Id(_bones, "Joints");
            Id(_summary, "Mapping");
            Id(_detail, "Joint");
            Id(_rig, "Source");
            Id(_message, "Message");
            Id(_status, "Matches");
            Id(_checks, "Checked");
            Id(_query, "Find");
            Id(_show, "ShowAll");
            _jointQuery.TextChanged += (_, _) => RefreshBones();
            _bones.SelectionChanged += (_, _) =>
            {
                if (!_refreshing && _bones.SelectedItem is ListViewItem { Tag: int id }) SelectJoint(id);
            };
            Browser = WithToolbar(_jointQuery, _bones);
            Title = Column(Label(data.Target, "ExploreSectionHeadingStyle"), _summary);
            var orbit = new Slider { Minimum = -180, Maximum = 180, Value = _angle, StepFrequency = 1 };
            Id(orbit, "Angle");
            orbit.ValueChanged += (_, e) => { _angle = e.NewValue; Draw(); };
            var view = new Border
            {
                Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 41, 43, 45)),
                BorderBrush = new SolidColorBrush(Colors.DimGray), BorderThickness = new Thickness(1),
                Child = new Viewbox { Child = _pose, Stretch = Stretch.Uniform }
            };
            Id(view, "BindPose");
            var body = new Grid { RowSpacing = 8 };
            body.RowDefinitions.Add(new RowDefinition());
            body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var footer = Column(_detail, AssetInspectorView.Option("Orbit", orbit),
                ToolBar(Command("Front", () => orbit.Value = 0), Command("Side", () => orbit.Value = 90),
                    Command("Reset view", () => orbit.Value = 18)),
                Label("Bind pose · Select a joint to inspect its source track.", "ExploreMetadataStyle"));
            Grid.SetRow(footer, 1);
            body.Children.Add(view);
            body.Children.Add(footer);
            Preview = body;

            var file = RigPicker("Choose file…", false);
            var archive = RigPicker("Choose from archive…", true);
            _reset = Command("Use character rig", () => Choose(null, false));
            Id(_reset, "Reset");
            _reset.HorizontalAlignment = HorizontalAlignment.Stretch;
            _message.Visibility = Visibility.Collapsed;
            var pane = Column(Label("Animation source rig", "BodyStrongTextBlockStyle"), _rig,
                ToolBar(file, archive), _reset, _message, Label("Animation banks", "BodyStrongTextBlockStyle"));
            var names = new[] { "Flip tricks", "Basics", "Skater select" };
            for (int i = 0; i < data.Banks.Length; i++)
            {
                var index = i;
                var bank = data.Banks[i];
                var toggle = ToolCheck($"{names[i]} · {bank.Clips.Length}", _banks[i]);
                Id(toggle, "Bank." + i);
                ToolTipService.SetToolTip(toggle, bank.Name);
                toggle.Click += (_, _) => { _banks[index] = toggle.IsChecked == true; FilterClips(); };
                pane.Children.Add(toggle);
            }
            _query.TextChanged += (_, _) => FilterClips();
            _show.Click += (_, _) => FilterClips();
            _all = Command("Select all", () => CheckVisible(true));
            _none = Command("Select none", () => CheckVisible(false));
            Id(_all, "All");
            Id(_none, "None");
            pane.Children.Add(Column(_status, _query, _show, ToolBar(_all, _none), _checks, _clips));
            Inspector = Scroll(pane);
            Choose(null, false);
        }

        private static void Id(DependencyObject item, string id) =>
            AutomationProperties.SetAutomationId(item, "NMT.Rig." + id);

        private Button RigPicker(string title, bool archive)
        {
            var picker = new Button { Content = Label(title), MinWidth = 0 };
            Id(picker, archive ? "Archive" : "File");
            AutomationProperties.SetName(picker, title);
            picker.Click += (_, _) =>
            {
                var menu = new MenuFlyout();
                if (archive)
                    menu.Items.Add(new MenuFlyoutItem { Text = "global_s.apk.ngc", IsEnabled = false });
                foreach (var source in _data.Sources.Where(s => archive || s.File == "thps7_human.ske.ngc"))
                {
                    var item = new MenuFlyoutItem { Text = $"{source.File} · {source.Tracks} bones" };
                    Id(item, (archive ? "Entry." : "Loose.") + source.File);
                    item.Click += (_, _) => Choose(source, archive);
                    menu.Items.Add(item);
                }
                menu.ShowAt(picker);
            };
            return picker;
        }

        private void Choose(RigSource? rig, bool archive)
        {
            if (rig?.Error is { } reason)
            {
                _message.Text = rig.File + " · " + reason + " The previous rig is still active.";
                _message.Visibility = Visibility.Visible;
                return;
            }
            _message.Visibility = Visibility.Collapsed;
            _source = rig;
            _reset.IsEnabled = rig != null;
            _rig.Text = rig == null ? "Use character skeleton" :
                (archive ? "global_s.apk.ngc::" : "") + $"{rig.File} · {rig.Tracks} bones";
            _reverse = Enumerable.Range(0, _data.Joints.Length)
                .Select(i => rig?.Mapping is { } map ? Array.IndexOf(map, i) : i).ToArray();
            int matched = _reverse.Count(i => i >= 0);
            _summary.Text = $"{matched} of {Tracks} source tracks mapped · {_data.Joints.Length} target joints";
            RefreshBones();
            Draw();
            FilterClips();
        }

        private void RefreshBones()
        {
            _refreshing = true;
            try
            {
                _bones.Items.Clear();
                foreach (var (joint, i) in _data.Joints.Select((joint, i) => (joint, i)))
                {
                    var track = _reverse[i] < 0 ? "Unmapped" : $"Track {_reverse[i]}";
                    if (!($"{i} {joint.Label} {track}").Contains(_jointQuery.Text.Trim(), StringComparison.OrdinalIgnoreCase)) continue;
                    var item = new ListViewItem { Tag = i, HorizontalContentAlignment = HorizontalAlignment.Stretch,
                        Content = ExplorePropertyRow.Text(joint.Label, track) };
                    AutomationProperties.SetName(item, joint.Label + " · " + track);
                    _bones.Items.Add(item);
                    if (i == _joint) _bones.SelectedItem = item;
                }
            }
            finally { _refreshing = false; }
        }

        private void SelectJoint(int joint)
        {
            _joint = joint;
            Draw();
        }

        private void Draw()
        {
            _pose.Children.Clear();
            var joints = _data.Joints;
            var selected = joints[_joint];
            var track = _reverse[_joint];
            _detail.Text = $"{selected.Label} · Joint {_joint} · " + (track < 0 ? "No source track" : $"Track {track}");
            double a = _angle * Math.PI / 180, cosine = Math.Cos(a), sine = Math.Sin(a);
            var points = joints.Select(j =>
            {
                var p = j.Position;
                return (X: 300 + 7.15 * (p[0] * cosine + p[2] * sine), Y: 520 - 7.15 * p[1]);
            }).ToArray();
            var accent = new SolidColorBrush(Colors.DeepSkyBlue);
            var line = new SolidColorBrush(Colors.LightSteelBlue);
            var missing = new SolidColorBrush(Colors.Goldenrod);
            for (int i = 0; i < points.Length; i++)
            {
                int parent = joints[i].Parent;
                if (parent < 0) continue;
                var from = points[parent];
                var to = points[i];
                _pose.Children.Add(new Line { X1 = from.X, Y1 = from.Y, X2 = to.X, Y2 = to.Y,
                    Stroke = i == _joint ? accent : _reverse[i] < 0 ? missing : line, StrokeThickness = i == _joint ? 5 : 2.5 });
            }
            foreach (int i in Enumerable.Range(0, points.Length).OrderBy(i => i == _joint))
            {
                double size = i == _joint ? 17 : 10;
                var dot = new Ellipse { Width = size, Height = size, Fill = i == _joint ? accent : _reverse[i] < 0 ? missing : line };
                Canvas.SetLeft(dot, points[i].X - size / 2);
                Canvas.SetTop(dot, points[i].Y - size / 2);
                ToolTipService.SetToolTip(dot, joints[i].Label);
                dot.Tapped += (_, _) =>
                {
                    _jointQuery.Text = "";
                    SelectJoint(i);
                    RefreshBones();
                    if (_bones.SelectedItem != null) _bones.ScrollIntoView(_bones.SelectedItem);
                };
                _pose.Children.Add(dot);
            }
        }

        private int Tracks => _source?.Tracks ?? _data.Joints.Length;
        private IEnumerable<RigClip> Clips => _data.Banks.Where((_, i) => _banks[i]).SelectMany(b => b.Clips);
        private IEnumerable<RigClip> Filtered => Clips.Where(c => (_show.IsChecked == true || c.Tracks == Tracks) &&
            c.Name.Contains(_query.Text.Trim(), StringComparison.OrdinalIgnoreCase));

        private void CheckVisible(bool value)
        {
            foreach (var clip in Filtered.Where(c => c.Tracks == Tracks))
            {
                if (value) _excluded.Remove(clip);
                else _excluded.Add(clip);
            }
            RefreshClips();
        }

        private void FilterClips()
        {
            _page = 0;
            RefreshClips();
        }

        private void RefreshClips()
        {
            int matching = Clips.Count(c => c.Tracks == Tracks);
            int incompatible = Clips.Count() - matching;
            _status.Text = $"{matching} matching · {incompatible} " + (_show.IsChecked == true ? "incompatible" : "hidden");
            _checks.Text = $"{Clips.Count(c => c.Tracks == Tracks && !_excluded.Contains(c))} checked";
            var visible = Filtered.ToArray();
            _all.IsEnabled = visible.Any(c => c.Tracks == Tracks);
            _none.IsEnabled = visible.Any(c => c.Tracks == Tracks && !_excluded.Contains(c));
            _clips.Children.Clear();
            const int size = 24;
            if (visible.Length > size)
            {
                var previous = Command("Previous", () => { _page--; RefreshClips(); });
                var next = Command("Next", () => { _page++; RefreshClips(); });
                previous.IsEnabled = _page > 0;
                next.IsEnabled = (_page + 1) * size < visible.Length;
                _clips.Children.Add(ToolBar(previous, next));
                _clips.Children.Add(Label($"{_page * size + 1}–{Math.Min(visible.Length, (_page + 1) * size)} of {visible.Length}"));
            }
            if (visible.Length == 0) _clips.Children.Add(Label("No matching clips."));
            foreach (var clip in visible.Skip(size * _page).Take(size))
            {
                bool valid = clip.Tracks == Tracks;
                var box = ToolCheck($"{clip.Name.Split('.')[0]} · {clip.Seconds:0.##} s", valid && !_excluded.Contains(clip));
                box.IsEnabled = valid;
                ToolTipService.SetToolTip(box, $"{clip.Name} · {clip.Tracks} tracks");
                box.Click += (_, _) =>
                {
                    if (box.IsChecked == true) _excluded.Remove(clip);
                    else _excluded.Add(clip);
                    RefreshClips();
                };
                _clips.Children.Add(box);
            }
        }
    }
}
