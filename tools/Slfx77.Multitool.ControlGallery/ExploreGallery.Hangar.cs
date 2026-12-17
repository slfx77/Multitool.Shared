// SPDX-License-Identifier: 0BSD
using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Operations;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.WinUI.Browsing;
using Slfx77.Multitool.WinUI.Direct3D12;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Slfx77.Multitool.WinUI.Images;
using Windows.Graphics.Imaging;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private HangarPane? _hangar;
    private sealed record HangarVariant(int Length, string Sha256, string Patch);
    private sealed record HangarIndex(string BaseSha256, Dictionary<string, HangarVariant> Variants);
    private sealed class HangarPane : IAsyncDisposable
    {
        private readonly ExploreGallery _gallery;
        private readonly HangarIndex _map;
        private readonly string _models;
        private readonly NmtFile _file;
        private readonly NmtMeshRow _row;
        private readonly NativeScenePreview _preview = new() { AutomationPrefix = "Maps.Hangar" };
        private readonly SurfacePlayback _surfaces;
        private readonly Direct3D12Graphics _graphics = new();
        private readonly NativeScenePresenter _presenter;
        private readonly ThumbnailLoader<string> _images;
        private readonly CheckBox _objects = new() { Content = "Include level objects", IsChecked = true };
        private readonly CheckBox _collision = new() { Content = "Show collision overlay" };
        private readonly CheckBox _point = new() { Content = "Faithful texture filtering", IsChecked = true };
        private readonly CheckBox _distant = new() { Content = "Filter distant textures" };
        private readonly CheckBox _outObjects = new() { Content = "Include level objects", IsChecked = true };
        private readonly CheckBox _outCollision = new() { Content = "Include collision overlay" };
        private readonly CheckBox _glb = new() { Content = "glTF (.glb)", IsChecked = true };
        private readonly CheckBox _blend = new() { Content = "Blender (.blend)" };
        private readonly Button _convert = new() { Content = "Convert selected" }, _render = new() { Content = "Export render as PNG" };
        private readonly TextBlock _count = Label(""), _message = Label(""), _result = Label(""),
            _blendScope = Label("This Blender sample includes level objects with collision off. Use GLB for the selected combination.");
        private readonly LevelRenderOptions _options = new("Maps.Hangar");
        private readonly CancellationTokenSource _lifetime = new();
        private CancellationTokenSource? _selection;
        private Task _drawing = Task.CompletedTask, _saving = Task.CompletedTask;
        private readonly Task _initialized;
        private bool _checked, _visible = true, _busy;
        public GalleryBrowserView View { get; } = new();

        public HangarPane(ExploreGallery gallery, NmtFile file, HangarIndex map)
        {
            _gallery = gallery;
            _map = map;
            _file = file;
            _models = Path.Combine(gallery._artwork!, "demo", "models");
            _presenter = new NativeScenePresenter(_preview, _graphics, gallery._picker);
            _surfaces = new SurfacePlayback(_preview.View, "Maps.Hangar");
            const string thumbnail = "thps2-hangar-skhan-psx.png";
            _row = new NmtMeshRow { Reference = file.Id, File = file, DisplayName = file.Name, Art = new NmtArt(thumbnail, null) };
            _row.BindExportCheck(() => _checked, Mark);
            _images = new ThumbnailLoader<string>(View.DispatcherQueue, 192, 1);
            _images.BeginSession((_, size, token) =>
            {
                using var input = File.OpenRead(Path.Combine(_models,"neversoft-mesh-art",thumbnail));
                return ImageThumbnailFitter.Fit(ImageThumbnailDecoder.Decode(input,4096*4096,4096,token),size,token);
            });
            View.Gallery.ThumbnailRequested += (_, item) => { if (item == _row) _images.Request(_row); };
            View.Toolbar.SelectionCommandsVisible = true;
            View.Toolbar.SelectAllRequested += (_, _) => { if (_visible) Mark(true); };
            View.Toolbar.SelectNoneRequested += (_, _) => Mark(false);
            View.Toolbar.SearchChanged += (_, _) => Filter();
            View.BrowserFooter = _count;
            View.Workspace.PreviewHeader = Label("The Hangar · 3D", "ExploreSectionHeadingStyle");
            View.Workspace.PreviewContent = ColumnFill(_preview, _message);

            var inspector = new SelectorBar();
            var display = new SelectorBarItem { Text = "Display" };
            var export = new SelectorBarItem { Text = "Export" };
            inspector.Items.Add(display); inspector.Items.Add(export);
            var displayPanel = Column(_objects,_collision,_point,_distant,_surfaces.Panel,Label("Visibility","ExploreSectionHeadingStyle"),
                Label("No visibility groups in this level."),Label("skhan.psx · skhan_o.psx · skhan_t.trg"));
            var outputPanel = Column(Label("Convert","ExploreSectionHeadingStyle"),_outObjects,_outCollision,_glb,_blend,
                _blendScope,_convert,_options.Panel,_render,_result);
            var body = new ScrollViewer();
            View.Workspace.InspectorHeader = inspector;
            View.Workspace.InspectorContent = body;
            inspector.SelectionChanged += (_, _) => body.Content = inspector.SelectedItem == export ? outputPanel : displayPanel;
            inspector.SelectedItem = display;
            body.Content = displayPanel;
            foreach (var control in new[] { _objects, _collision, _point, _distant })
                control.Click += (_, _) => Load();
            foreach (var control in new[] { _outObjects, _outCollision, _glb, _blend })
                control.Click += (_, _) => Sync();
            _options.Changed += Sync;
            _convert.Click += (_, _) => _saving = SaveAsync(render:false);
            _render.Click += (_, _) => _saving = SaveAsync(render:true);
            _initialized = View.InitializeAsync(gallery._localization, "Gallery.Levels", "SceneInspection.Details", "Maps.Hangar");
            Filter();
            View.Loaded += (_, _) => { if (_selection is null && !_lifetime.IsCancellationRequested) Load(); };
        }

        private static Grid ColumnFill(FrameworkElement scene, FrameworkElement footer)
        {
            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition());
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetRow(footer,1);
            grid.Children.Add(scene);
            grid.Children.Add(footer);
            return grid;
        }

        private void Mark(bool chosen)
        {
            _checked = chosen;
            _row.RefreshExportCheck();
            Sync();
        }
        private void Filter()
        {
            _visible = (_file.Name + " PSX PlayStation").Contains(View.Toolbar.Query.Trim(),StringComparison.OrdinalIgnoreCase);
            View.Gallery.ItemsView.ItemsSource = _visible ? new[] { _row } : Array.Empty<NmtMeshRow>();
            if (_visible) View.Gallery.ItemsView.SelectedItem = _row;
            Sync();
        }
        private void Sync()
        {
            _count.Text = $"{(_visible ? 1 : 0)} visible · {(_checked ? 1 : 0)} checked";
            _blend.IsEnabled = _outObjects.IsChecked == true && _outCollision.IsChecked != true;
            _blendScope.Visibility = _blend.IsEnabled ? Visibility.Collapsed : Visibility.Visible;
            _convert.IsEnabled = !_busy && _checked && (_glb.IsChecked == true || _blend.IsEnabled && _blend.IsChecked == true);
            _render.IsEnabled = !_busy && _options.Valid;
        }

        private static string Variant(bool objects,bool collision) => (objects,collision) switch
        {
            (true,true) => "all-collision", (false,true) => "park-collision", (false,false) => "park", _ => "all"
        };
        private static async Task<byte[]> Inflate(string path,CancellationToken token)
        {
            using var file = File.OpenRead(path);
            using var gzip = new GZipStream(file,CompressionMode.Decompress);
            using var buffer = new MemoryStream();
            await gzip.CopyToAsync(buffer,token);
            return buffer.ToArray();
        }
        private async Task<byte[]> ReadScene(string key,CancellationToken token)
        {
            var original = await Inflate(Path.Combine(_models,"neversoft-mesh",_file.Outputs["glb"].Path!),token);
            Verify(original,_map.BaseSha256);
            if (key == "all") return original;
            var recipe = _map.Variants[key];
            var patch = await Inflate(Path.Combine(_models,"neversoft-levels",recipe.Patch),token);
            var bytes = new byte[recipe.Length];
            using var commands = new BinaryReader(new MemoryStream(patch));
            int position = 0;
            while (commands.BaseStream.Position < patch.Length)
            {
                token.ThrowIfCancellationRequested();
                int n = commands.ReadInt32();
                if (n == 0) throw new InvalidDataException("Empty Hangar patch command.");
                if (n > 0)
                    Array.Copy(original,commands.ReadInt32(),bytes,position,n);
                else
                    commands.BaseStream.ReadExactly(bytes,position,checked(-n));
                position = checked(position + Math.Abs(n));
            }
            if (position != bytes.Length) throw new InvalidDataException("Incomplete Hangar scene.");
            Verify(bytes,recipe.Sha256);
            return bytes;
        }
        private static void Verify(byte[] bytes,string expected)
        {
            if (!Convert.ToHexString(SHA256.HashData(bytes)).Equals(expected,StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("The Hangar sample does not match its reference.");
        }
        private static byte[] SampleTextures(byte[] glb,bool point,bool distant)
        {
            int length = BinaryPrimitives.ReadInt32LittleEndian(glb.AsSpan(12));
            var header = JsonNode.Parse(glb.AsSpan(20,length))!.AsObject();
            foreach (var item in header["samplers"]!.AsArray())
            {
                item!["magFilter"] = point ? 9728 : 9729;
                item["minFilter"] = distant ? 9987 : point ? 9728 : 9729;
            }
            var json = JsonSerializer.SerializeToUtf8Bytes(header);
            var padded = (json.Length+3)&~3;
            var result = new byte[glb.Length-length+padded];
            Array.Copy(glb,result,20);
            BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(8),result.Length);
            BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(12),padded);
            json.CopyTo(result,20);
            result.AsSpan(20+json.Length,padded-json.Length).Fill(0x20);
            Array.Copy(glb,20+length,result,20+padded,glb.Length-20-length);
            return result;
        }
        private void Load()
        {
            _selection?.Cancel();
            var owner = _selection = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
            string key = Variant(_objects.IsChecked == true,_collision.IsChecked == true);
            _drawing = DrawAsync(_drawing,key,_point.IsChecked == true,_distant.IsChecked == true,owner);
        }
        private async Task DrawAsync(Task previous,string key,bool point,bool distant,CancellationTokenSource owner)
        {
            try
            {
                await previous;
                owner.Token.ThrowIfCancellationRequested();
                PsxSurfaces? surfaces = null;
                bool ok = await _presenter.TryShowAsync(cancel => Task.Run<NativeScenePresentation?>(async () =>
                {
                    var bytes = SampleTextures(await ReadScene(key,cancel),point,distant);
                    surfaces = PsxSurfaces.Read(bytes, "skhan.psx", cancel);
                    var doc = surfaces.Document;
                    return new NativeScenePresentation(doc,doc,(b,a)=>FrameReviewModel(b,a,[-.8f,.65f,.85f]),doc.DefaultSceneIndex)
                    {
                        SurfaceAnimation = _surfaces.Animation(surfaces), AnimationTimeline = surfaces.Timeline
                    };
                },cancel),snapshot:null,preserveCamera:true,cancellationToken:owner.Token);
                owner.Token.ThrowIfCancellationRequested();
                _surfaces.Bind(ok ? surfaces : null);
                _message.Text = ok ? "skhan.psx · PlayStation" : "The scene could not be displayed.";
            }
            catch (OperationCanceledException) when (owner.IsCancellationRequested) { }
            catch (Exception e) { if (!owner.IsCancellationRequested) _message.Text = e.Message; }
            finally
            {
                if (ReferenceEquals(_selection,owner)) _selection = null;
                owner.Dispose();
            }
        }
        private async Task SaveAsync(bool render)
        {
            if (_busy) return;
            _busy = true;
            Sync();
            var token = _lifetime.Token;
            var key = Variant(_outObjects.IsChecked == true, _outCollision.IsChecked == true);
            bool glb = _glb.IsChecked == true, blend = _blend.IsEnabled && _blend.IsChecked == true;
            var view = _options.View;
            try
            {
                if (render)
                {
                    var name = await _gallery._picker.PickSaveFileAsync("skhan" + view.Suffix + ".png","PNG image",[".png"],token);
                    if (name is null) return;
                    await WritePng(name,key,view,token);
                }
                else
                {
                    var formats = new List<string>();
                    if (glb) formats.Add("glb");
                    if (blend) formats.Add("blend");
                    string? folder = formats.Count > 1 ? await _gallery._picker.PickFolderAsync() : null;
                    if (formats.Count > 1 && folder is null) return;
                    foreach (string format in formats)
                    {
                        string file = "skhan."+format;
                        string? name = folder is null ? await _gallery._picker.PickSaveFileAsync(file,format.ToUpperInvariant(),["."+format],token) : Path.Combine(folder,file);
                        if (name is null) return;
                        var bytes = format=="glb" ? await ReadScene(key,token) :
                            await Inflate(Path.Combine(_models,"neversoft-mesh",_file.Outputs["blend"].Path!),token);
                        await StagedStreamExport.WriteGeneratedAsync(name,(output,cancel)=>output.WriteAsync(bytes,cancel).AsTask(),overwrite:folder is null,cancellationToken:token);
                    }
                }
                _result.Text = "Saved.";
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            catch (Exception e) { _result.Text=e.Message; }
            finally { _busy=false; Sync(); }
        }
        private async Task WritePng(string file,string key,LevelRenderView view,CancellationToken token)
        {
            var bytes=await ReadScene(key,token);
            var surfaces = await Task.Run(() => PsxSurfaces.Read(bytes, "skhan.psx", token), token);
            var doc = surfaces.Document;
            var animation = _surfaces.Freeze(surfaces);
            double seconds = _preview.View.Snapshot.PresentationTimeSeconds;
            var request = await Task.Run(() => view.Frame(doc, token, seconds), token);
            int width = request.Width, height = request.Height;
            await using var capture = new NativeSceneCapture();
            var image = await capture.CaptureAsync(_ => Task.FromResult(new NativeSceneInput(doc, doc.DefaultSceneIndex)
            {
                SurfaceAnimation = animation
            }), request, token);
            await StagedStreamExport.WriteGeneratedAsync(file,async (output,cancel)=>
            {
                using var temp=new Windows.Storage.Streams.InMemoryRandomAccessStream();
                var encoder=await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId,temp);
                encoder.SetPixelData(BitmapPixelFormat.Rgba8,BitmapAlphaMode.Straight,(uint)width,(uint)height,96,96,image.Pixels.ToArray());
                await encoder.FlushAsync();
                temp.Seek(0);
                using var input=temp.AsStreamForRead();
                await input.CopyToAsync(output,cancel);
            },overwrite:true,cancellationToken:token);
        }
        public void SetActive(bool active)
        {
            _presenter.SetPresentationActive(active);
            _surfaces.SetActive(active);
        }
        public async ValueTask DisposeAsync()
        {
            _lifetime.Cancel();
            _surfaces.Bind(null);
            await Task.WhenAll(_drawing,_saving,_initialized);
            await _images.DisposeAsync();
            await _presenter.DisposeAsync();
            _graphics.Dispose();
            await View.DisposeAsync();
            _lifetime.Dispose();
        }
    }
}
