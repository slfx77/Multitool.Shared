The shared responsive section selector passes its native gallery gate at `18e711538cec13eb8355b04c9ce7d653b5196adb`: **13 cases, 119 assertions**, including 48 assertions for wrapping and retained selection/focus. The owned process exited normally with code 0 after completing, releasing its owners and closing. [The compact evidence record](validation/responsive-selector-native-20260914.json) binds source, build, payload, native receipts and all earlier attempts.

`ResponsiveSelectorBar` contains a literal native WinUI `SelectorBar`; its items, selected item and events forward directly. `NativeSectionWrapLayout` measures whole native items and wraps them without squeezing captions, using each row’s tallest item. This small nonvirtualizing layout performs O(N) work with O(1) authored auxiliary state and is intended for section headers. Existing item objects, native fonts and selection behavior remain retained.

| Observed presentation | Inspector / header width | Rows / header height |
| --- | --- | --- |
| Light, English and pseudo text at 14 DIP | 500 / 458 DIP | 1 / 47 DIP |
| Light, pseudo text at 14 DIP | 300 / 258 DIP | 2 / 86 DIP |
| Dark, pseudo text at 21 DIP, before and after collapse | 300 / 258 DIP | 3 / 152 DIP |

The probe compares actual native text with independent unrounded native measurement, then checks full text/item/header containment and that the header stays above its body. Clipped automation rectangles alone cannot pass it. All 15 measured captions were untrimmed. Resizing and language changes preserved item identity and selection without extra selection events; native selection providers and collapse/expand preserved the expected event counts and actual focus.

The locked Release gallery build completed in 45.22 SDK seconds with 30 existing warning emissions and zero errors. No diagnostics named the changed selector/layout/probe files; this is not warning remediation. Six assembly/PDB pairs correspond to the recorded source. All 605 runtime files, totaling 240,610,847 bytes, matched their recorded hashes during this documentation check. Source and payload remained unchanged through the native run.

| Earlier attempt | Actual outcome and correction |
| --- | --- |
| Probe1, `b0b03e4` | Startup crashed before assertions: native stock style saw Control instead of the managed SelectorBar subclass. |
| Probe2, `b94ba86` | Generated exposure declarations did not fix that startup failure. Native composition replaced inheritance. |
| Probe3, `6b5bbc1` | Composition started; 12 existing cases passed. A rounded measurement 89 differed from rendered text 88.484375 DIP. The measurement clone now disables rounding; the 0.5-DIP tolerance stayed unchanged. |
| Probe4, `e33f517` | Wide measurement passed; narrow LinedFlowLayout squeezed a section into 87 DIP and failed actual containment. Whole-item native wrapping replaced that layout. |

The control retains one narrow **SDK 2.3.6 internal template dependency**, `PART_ItemsView`. Missing that part raises an explicit error; changing the SDK or template requires repeating compatibility and native checks. No Microsoft template was copied. New owned code uses the repository’s 0BSD license; imported dependency terms remain intact. Microsoft documents custom [NonVirtualizingLayout](https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.controls.nonvirtualizinglayout?view=windows-app-sdk-1.8) implementations and notes that the stock [SelectorBar](https://learn.microsoft.com/en-us/windows/apps/develop/ui/controls/selector-bar) does not automatically rearrange its items.

AWE’s reported adoption checkpoint is `8b8791a`, pinned to this Shared commit; its build and actual consumer header verification remain separate pending gates here. This gallery result does not claim physical keyboard-arrow navigation, full DPI/system-text-scale coverage, arbitrary oversized items, other platforms, publishing or complete application migration. Hosts must allow the widest individual section and the required multirow height.
