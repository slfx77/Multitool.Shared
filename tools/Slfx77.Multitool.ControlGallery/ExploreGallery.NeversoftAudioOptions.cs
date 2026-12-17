// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed partial class NeversoftFilesPane
    {
        private readonly StackPanel _bankMembers = Column();
        private readonly HashSet<(string Path, string Sound)> _omittedSounds = [];
        private bool _validBanks = true;

        private IEnumerable<CdSound> IncludedSounds(CdEntry row) =>
            row.Sounds!.Where(sound => !_omittedSounds.Contains((row.Path, sound.Name)));

        private void RefreshBanks(CdEntry[] files)
        {
            _bankMembers.Children.Clear();
            _validBanks = true;
            if (_convertSounds.IsChecked != true)
            {
                return;
            }
            foreach (var file in files.Where(f => f.Sounds is { Length: > 0 }))
            {
                var rows = Column();
                var count = Label("", "ExploreMetadataStyle");
                var all = Command("Select all", () =>
                {
                    _omittedSounds.RemoveWhere(key => key.Path == file.Path);
                    Sync();
                });
                var panel = new Expander
                {
                    Header = file.Name,
                    Content = Column(count, all, rows),
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Stretch
                };
                AutomationProperties.SetAutomationId(panel, "Nmt.Files.Export.Members." + file.Name);
                _bankMembers.Children.Add(panel);
                foreach (var sound in file.Sounds!)
                {
                    var key = (file.Path, sound.Name);
                    var box = new CheckBox { Content = sound.Name, IsChecked = !_omittedSounds.Contains(key), MinWidth = 0 };
                    box.Click += (_, _) =>
                    {
                        if (box.IsChecked == true)
                        {
                            _omittedSounds.Remove(key);
                        }
                        else
                        {
                            _omittedSounds.Add(key);
                        }
                        UpdateCount();
                    };
                    rows.Children.Add(box);
                }
                UpdateCount();

                void UpdateCount()
                {
                    int n = IncludedSounds(file).Count();
                    count.Text = n == 0 ? "Choose a member or uncheck this bank." : $"{n} of {file.Sounds!.Length} members";
                    panel.Header = $"{file.Name} · {n} of {file.Sounds!.Length}";
                    _validBanks = files.All(row => row.Sounds is not { Length: > 0 } || IncludedSounds(row).Any());
                    _extract.IsEnabled = _job == null && _checked.Count > 0 && _validBanks;
                }
            }
        }

        // These two context examples are visual only. They never access a ROM, library, or MIDI file.
        private StackPanel AudioExamples(FrameworkElement bank, Action reload)
        {
            var source = Options("Nmt.Files.Audio.Context", "Audio example",
                ["Selected VAB bank", "MIDI settings example", "N64 reference example"]);
            source.Header = "Audio example";
            var font = Options("Nmt.Files.Audio.SoundFont", "SoundFont bank", ["Choose SF2 bank…", "Example bank.sf2"]);
            var library = Options("Nmt.Files.Audio.FluidSynth", "FluidSynth library", ["Choose library…", "Example FluidSynth DLL"]);
            font.Header = "SoundFont bank";
            library.Header = "FluidSynth library";
            var midiStatus = Label("", "ExploreMetadataStyle");
            var midi = Column(Label("MIDI · Silent example", "BodyStrongTextBlockStyle"), font, library,
                Command("Clear choices", () => font.SelectedIndex = library.SelectedIndex = 0), midiStatus);
            var reference = Options("Nmt.Files.Audio.Reference", "N64 reference", ["Effect", "Playable silent cue", "No-play cue"]);
            var rom = new CheckBox { Content = "Complete ROM available", MinWidth = 0 };
            var context = Label("", "ExploreMetadataStyle");
            var n64 = Column(Label("Nintendo 64 · Silent example", "BodyStrongTextBlockStyle"), reference, rom, context);
            var review = Command("Review WAV extraction", () =>
            {
                if (source.SelectedIndex == 1)
                {
                    midiStatus.Text = "Example plan · MIDI → WAV using the chosen bank and library.";
                }
                else
                {
                    context.Text = reference.SelectedIndex == 1
                        ? "Example plan · Render the playable cue as a silent reference WAV."
                        : "Example plan · Export the effect reference from its complete ROM as WAV.";
                }
            });
            AutomationProperties.SetAutomationId(review, "Nmt.Files.Audio.Review");
            source.SelectionChanged += (_, _) =>
            {
                if (source.SelectedIndex == 0)
                {
                    reload();
                }
                else
                {
                    StopSound();
                }
                Update();
            };
            font.SelectionChanged += (_, _) => Update();
            library.SelectionChanged += (_, _) => Update();
            reference.SelectionChanged += (_, _) => Update();
            rom.Click += (_, _) => Update();
            Update();
            return Column(source, bank, midi, n64, review);

            void Update()
            {
                bool isMidi = source.SelectedIndex == 1, isN64 = source.SelectedIndex == 2;
                bank.Visibility = isMidi || isN64 ? Visibility.Collapsed : Visibility.Visible;
                midi.Visibility = isMidi ? Visibility.Visible : Visibility.Collapsed;
                n64.Visibility = isN64 ? Visibility.Visible : Visibility.Collapsed;
                review.Visibility = isMidi || isN64 ? Visibility.Visible : Visibility.Collapsed;
                bool ready = font.SelectedIndex == 1 && library.SelectedIndex == 1;
                bool playable = rom.IsChecked == true && reference.SelectedIndex is 0 or 1;
                review.IsEnabled = isMidi ? ready : playable;
                midiStatus.Text = ready ? "Preview and WAV export share these settings."
                    : "Choose a SoundFont and FluidSynth 2.x (2.2 or later) for MIDI preview and WAV export.";
                context.Text = rom.IsChecked != true ? "Open the complete ROM to inspect its bank."
                    : !playable ? "No-play cue · No preview or WAV output."
                    : reference.SelectedIndex == 1 ? "Playable cue · Reference output is silent."
                    : "Reference effect · Preview and WAV export require the original ROM.";
            }
        }
    }
}
