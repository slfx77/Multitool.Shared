# Native checkbox display state

`CheckBoxState.Value` is a small display bridge for native `CheckBox` controls whose selection belongs to an application controller. Bind the attached value one way, and keep `Click` as the route to the selection command. The command's committed state updates the bound model; the bridge copies that nullable value directly into native `IsChecked`.

A binding directly on `IsChecked` has two separate concerns: native toggles can replace a one-way expression, and a null binding value can become the Boolean property's default false. The attached property has an object type and null default, so native toggles leave its binding alone and a model's mixed value stays null when copied into `IsChecked`.

Initialize `IsChecked` from the current bound row on `Loaded`, including when a recycled or remounted control starts mixed: an initial null equals the attached property's default and need not raise a change callback. After a user command, restore its final committed state for idempotent commands too. The application must admit only nodes belonging to its current source before running a selection command; this property does not infer source ownership or tree topology.

The bridge holds no row references, subscribes to no row or native events, and implements no recursive selection policy. Its getters, setter and callback take constant time and constant auxiliary space apart from the native dependency-property operation and any binding/event work that operation invokes.
