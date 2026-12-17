# Native window workflow services provenance

`WindowWorkflowServices.cs` adapts AWE's owned native picker setup and status
forwarding. `IWindowWorkflowServices.cs` is a newly authored borrowed-service
contract. The donor checkpoint is
`ef8e9791d7916dc609c4e321a42653887f310487`; these SHA-256 values identify complete
immutable donor Git blobs, not a claim that every implementation in those files
was extracted:

| Donor path | SHA-256 |
| --- | --- |
| `src/AweMultitool/App/Helpers/TabChrome.cs` | `034987a1261ae0ac07fa0b1dcec7d98f5ee7ef765163914c55542a25080a870f` |
| `src/AweMultitool/App/Tabs/ModelsTab.xaml.cs` | `609b8c9c55ffabe299df7ee5e1d83415021c7a2cc15207e0750975515ca890e1` |

The extracted scope is the stock WinRT folder/file picker construction,
extension filters, explicit HWND initialization, selected-path/dismissal result
and application status/diagnostic forwarding. It contains native SDK calls and
owned application glue, with no copied SDK, decoder, renderer or third-party
implementation. The accepted scoped ownership review and owner authorization
apply the repository's 0BSD license to this adaptation. No application MIT
license is copied, and no other donor or dependency licensing scope changes.

The adaptation captures the supplied window's existing HWND and dispatcher once,
checks picker thread ownership and validates service arguments. Application
callbacks replace singleton access while retaining raw status, resource keys,
argument values and exception identity. The service does not translate status,
open a source, subscribe to window events, marshal callbacks or dispose owners.
Pending picker and shutdown policy remains with the calling application.

The existing WinUI `**/NOTICE.md` rule includes this provenance in package, build
and publish output. Native HWND/picker interaction requires consumer acceptance;
source review does not establish desktop, package or publication validation.
