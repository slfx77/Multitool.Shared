# Shared runtime localization and preferences

Each application window owns a `DisplayLanguage` and `LocalizationController`. The controller is constructed before `InitializeComponent`, then attached to the existing content root through `Localization.SetContext`. `DisplayLanguage` retains the selected catalog without changing process or thread cultures. Its API and publication semantics are unchanged from the accepted `.11` service.

`LocalizationController` is the single property-binding implementation. It accepts explicit resource keys, pure presentation formatters, semicolon-separated `Property=Resource` declarations, and BMT's existing MRT UID prefixes. Properties are resolved through a typed display-property whitelist. No reflection, page replacement, visual-tree rebuild, source reload, or viewer reinitialization is part of a language refresh. One catalog snapshot is used per refresh pass.

Bindings retain argument-array snapshots and weak target references. `DisplayMessageState` stops refreshing a property after an external producer replaces its value. `SetRaw` explicitly releases ownership even when a source value happens to equal the former translated placeholder. `Resolve` can retrieve a caption for existing sort-label matching without taking ownership back. Ordinary strings remain untranslated data; nested resource arguments must use the explicit `ResourceArgument` type. Hosts and formatters must not capture mutable source state when a scalar snapshot is sufficient.

`Localization.GetContext` searches the target and visual ancestors for an explicitly attached owner; it does not depend on WinUI automatically inheriting custom dependency properties. Detached controls can receive an owner directly. The app adapters prefer the existing target's owner and use their current window only during initial XAML construction, which also registers unopened flyout objects. The controller is used and disposed on the window's UI thread, after outstanding source and settings work drains.

`ThemeLanguageSettings` supplies the actual common theme/language view, language availability note, accessible selectors, immediate updates, error presentation, and ordered preference saves. It retains each application's existing preferences directory. An unknown but valid saved culture remains selectable with an explicit English-text fallback label. English is the only shipped translation; pseudo-localization is labeled as a layout test. App-specific settings links can occupy `AdditionalContent` without duplicating the common selectors or persistence flow.

Common Settings, Image and Playback captions reside in `Core/Resources/en-US.json`. `SharedStrings` parses that resource once into frozen dictionaries, then creates lightweight culture/pseudo wrappers per window or component. App-specific game and operation catalogs remain app-owned; BMT still uses an explicitly qualified MRT resource context and embedded English fallback.

The application adapters retain existing call sites and resource declarations, but no longer own binding registries:

- BMT `RuntimeLocalization` forwards UID/key/raw bindings; `ApplicationSettingsTab` only mounts the common control. The app-local `LocalizedPropertyBinding` and `LocalizedTextValue` implementations were retired.
- NMT `LiveText` forwards bindings and invariant caption lookup; `ExploreWorkspace` mounts common settings. `LocalizedControl` and `LocalizedProperty` were retired.
- AWT `UiText` forwards bindings and raw assignments; `UiTextArgument` aliases the shared explicit marker. `UiTextBinding` and the MainWindow preferences implementation were retired.
- OTV MainWindow and BatchConverterPage forward retained messages to the common controller. The immutable `LocalizedMessage` value object remains as a caller-facing message representation; it owns no refresh registry.

The pre-extraction App/Core source backup and hashes are recorded under `TestOutput/pending-shared-localization/baseline.json`. The BMT resource-reader tests remain app-local; ownership/culture tests moved to `Core.Tests/DisplayMessageStateTests`, with additional cases for decorated captions and independent window catalogs.

The combined final Shared build, app builds against the committed submodule revision, and native language-switch acceptance are required before claiming this extraction accepted. Required native checks include live captions and automation names, unopened flyouts, controls created after a language change, source/checked-selection/record identity retention, player and camera continuity, return to English, and exact restoration of the user's original preferences. Pure message tests cannot establish WinUI callback or renderer lifetime behavior by themselves.
