# Local session coordination

The owner authorizes each participating session; the current roles are listed in
`tools/scripts/inter-session-roles.json`. Every session uses the single live file
`C:/dev/Multitool/Multitool.Shared/INTER-SESSION.md`, regardless of their checkout
or pinned Shared version. Commit the coordination document with meaningful
checkpoints; do not copy it into each consumer as a second live mailbox.

## Start or resume a participating session

Read `INTER-SESSION.md` and the applicable handoff. For a Codex root session:

```powershell
python C:/dev/Multitool/Multitool.Shared/tools/scripts/inter_session.py register --role foundation
python C:/dev/Multitool/Multitool.Shared/tools/scripts/inter_session.py start
```

Codex registration defaults to `--delivery codex` and uses the current
`CODEX_THREAD_ID`, prints the current coordination file, and records that initial
content as seen. A replacement session registers the same role; subagents must
not replace their parent. An explicit `--thread UUID` is available when the caller
does not inherit the session environment. Register only a session the owner has
authorized to participate.

Bethesda currently uses **Claude Code**, with its registered UUID serving as an
author identity rather than a Codex thread. It uses `--delivery external`; its
independent watcher reads the canonical file. The relay neither starts that
watcher nor verifies that it has consumed an update. A new authorized external
session registers with an explicit `--thread UUID --delivery external`.

To correct the delivery mode of an already registered role, preserve its identity
and pending updates with `set-delivery` instead of registering it again:

```powershell
python C:/dev/Multitool/Multitool.Shared/tools/scripts/inter_session.py set-delivery --role bethesda --delivery external
```

The command requires an existing role and changes no acknowledgement hash. It
clears retry deadlines and obsolete pre-launch errors for that recipient, while
preserving outstanding delivery intent and any uncertain acceptance diagnostic.
`--delivery codex` switches back without silently acknowledging pending content.
Unknown roles and invalid modes are rejected without changing stored state.

## Role roster

`tools/scripts/inter-session-roles.json` lists the owner-approved roles in order.
Role names are unique lowercase slugs of 2 to 32 letters, digits or hyphens; the
relay rejects any other roster at startup. Ownership routing is unchanged for any
number of roles: a role's `## <Role> update` section and its backtick-delimited row
in the checkpoint table belong to that role, and everything else is shared text.
Owned text is relevant to every other registered role; shared text is relevant to all.

Adding a role to the roster does not change the notification hashes of existing
roles, because text that a new role owns is peer text to them either way. A newly
rostered role joins by registering and then publishing its own nonempty update
section and ownership row. Until it has done so, publications by other roles are
not required to contain them. Once present, they are kept like every other role's.

An already-running watcher holds the roster it loaded, and an older watcher rejects
any registered role it does not know. After changing the roster, gracefully `stop`
the watcher and `start` it again from an environment where `codex` is available,
confirm with `status` that existing registrations are intact, and only then
register the new role. Removing a role from the roster makes the relay reject local
state that still names it; retire that registration deliberately rather than
editing the state file.

## Delivery

The helper watches the file by content hash and debounces editor saves. For
recipients using `codex` delivery, it queues a short notification through the
installed `codex queue --thread UUID --message TEXT` command. For each role,
relevant changes include the **other role's update and checkpoint row**, excluding
its own. Keep the level-two `Foundation update` and `Bethesda
update` headings and the backtick-delimited role names in the checkpoint table;
these identify ownership even when a session edits the file directly. Dates in
the headings may change. Blank-line and line-ending changes do not notify anyone.

Each attempted delivery resolves the executable again. PATH has precedence. On
Windows, missing or unlaunchable candidates fall back to per-user VS Code
`openai.chatgpt-*/bin/windows-x86_64/codex.exe` installations, then VS Code
Insiders, then `%LOCALAPPDATA%/OpenAI/Codex/bin/*/codex.exe`. Each installation
family is tried newest binary first. This does not rely on the watcher's inherited
versioned PATH surviving a Codex update. Only a proven process-launch failure
retries automatically. A launched command's nonzero exit or timeout has uncertain
acceptance and requires acknowledgement or explicit reconciliation below.

Shared text outside those sections has no identifiable author when edited
directly, so it is relevant to both roles. Use the publication command below for these
edits to avoid notifying the author. Only explicitly registered Codex recipients
receive queued messages. Repeated checks of unchanged relevant content do not queue
anything. One outstanding wake-up coalesces later relevant edits until the
recipient acknowledges reading the current canonical contents. A successful
command records queue acceptance, not proof that the recipient read the file.

### Read acknowledgement and uncertain delivery

After reading the complete current canonical file, acknowledge its actual SHA-256
using the registered root identity, without editing the mailbox:

```powershell
python C:/dev/Multitool/Multitool.Shared/tools/scripts/inter_session.py acknowledge --thread REGISTERED_UUID --expected-sha256 HASH_OF_CURRENT_DOCUMENT_YOU_READ
```

Use the current file hash, not an older notification's snapshot hash. A stale hash
or a concurrent save during validation is rejected. Publication also acknowledges
the author's current read. Neither operation alters other recipients or claims
that a previous transport failure has recovered. Subsequent peer changes remain
eligible for a new wake-up. Existing author filtering is unchanged.

Before starting a queue command, the relay atomically records one notification
ID and intent under its existing state lock. A timeout, nonzero exit, unexpected
transport exception, or process interruption after that point leaves visible
`uncertain` or `attempting` intent in `status`; unattended checks do not resend it.
Reading and acknowledging the current file safely resolves the outstanding
wake-up. If delivery must instead be retried after inspection, reconcile the
exact registered UUID and current uncertain notification ID:

```powershell
python C:/dev/Multitool/Multitool.Shared/tools/scripts/inter_session.py retry-delivery --thread REGISTERED_UUID --notification-id CURRENT_UNCERTAIN_NOTIFICATION_ID
```

This command sends nothing; the next normal check may deliver the latest relevant
state. An uncertain command might already have been accepted, so explicit retry
can duplicate it. The CLI has no delivery idempotency key: this protocol does not
claim exactly-once delivery or retract already queued older notices. A healthy
queued notice cannot be released with `retry-delivery`.

Updating the source alone does not change an already-running watcher. Activate
deliberately with a graceful restart, preserve existing registrations/state, then
have each participating session read and acknowledge the current canonical file.
Legacy receipts are retained conservatively; no outstanding intent is invented
for historical queue receipts, and pending updates are not silently cleared.

External recipients receive no Codex queue attempts. `external updates pending`
means their relevant file content changed; it does not claim their independent
watcher was notified or read the file. The relay leaves their hashes and delivery
receipts untouched. An explicit publication still acknowledges its registered
author, regardless of delivery mode. If a recipient returns to Codex delivery,
its unacknowledged relevant content remains eligible for the normal notification.
Registrations created before delivery modes were added retain Codex behavior.

### Publish a change with explicit authorship

Read the current canonical document and record its SHA-256. Prepare the complete
updated text in a small temporary draft, preserving the other role's latest work,
then publish using the registered root session's `CODEX_THREAD_ID`:

```powershell
python C:/dev/Multitool/Multitool.Shared/tools/scripts/inter_session.py publish --input PATH_TO_DRAFT --expected-sha256 HASH_OF_DOCUMENT_YOU_READ
```

`--thread UUID` is available if the registered root's environment is not inherited;
Claude Code supplies its registered author UUID explicitly. This parameter does
not imply that the author is a Codex thread.
Publication rejects unregistered sessions and stale hashes. If the canonical file
has changed, reread it and reapply the edit; do not substitute a newer hash without
merging the newer contents. The command atomically replaces the document and
acknowledges its contents for the author. Only the other role remains eligible for
notification through its configured delivery mode, including edits to shared
protocol text. External publication continues to notify the Codex foundation
session when its relevant content changes. The watcher and publication
command share the same state lock. Remove the temporary draft after publication.
Use this command for all session-authored updates when practical; direct edits to
owned rows and sections remain supported for existing sessions.
Publication also rejects truncated structured drafts: keep the document title,
preamble, existing shared sections, and every nonempty role update and populated
ownership row already in the document. Dates and section contents may change. A rejected draft leaves
the canonical file and acknowledgement state unchanged. Always supply the complete
document, even when editing only one role's section.
Concurrent publication commands are serialized. Direct editors do not take the
state lock: a final recheck detects saves during draft preparation, but cannot
make an arbitrary external editor participate in the atomic publication protocol.

Notifications do not interrupt an in-flight tool. Codex may deliver a queued
message at a session boundary or when the session resumes. The helper does not
invoke `codex exec`/`resume` or create sessions. Codex controls prompt consumption;
processing a queued notification can use normal session tokens. Read the canonical file between
source/build work batches and before changing shared contracts, even if no notification has appeared
in the active turn. During long builds, use ordinary progress-check boundaries to check for peer
updates. Acknowledge the current canonical SHA after reading; do not depend on the owner promoting
queued messages. Do not automatically edit
the mailbox to acknowledge every notification; that creates a message loop.

Codex's native hooks run at conversation lifecycle events, as described in the
[official hooks documentation](https://learn.chatgpt.com/docs/hooks). This helper
is a local file-change hook using the installed queue command. It does not modify
Codex configuration, hook trust, session databases, application pins or Git hooks.

## Lifecycle and storage

```powershell
python C:/dev/Multitool/Multitool.Shared/tools/scripts/inter_session.py status
python C:/dev/Multitool/Multitool.Shared/tools/scripts/inter_session.py check
python C:/dev/Multitool/Multitool.Shared/tools/scripts/inter_session.py stop
```

`start` is idempotent and runs a hidden local watcher. `check` performs a single
delivery check. `stop` requests a graceful shutdown. The helper is not installed
as a Windows service, scheduled task or startup entry. Run `start` again after
restarting Windows; registration survives in the local state directory.

A running process does not prove delivery is working. Check recipient errors in
`status`. Publishing the recipient's own update acknowledges the document but
retains its last queue error and attempt time: reading the file does not establish
that delivery works again. A later successful queue delivery clears the error.
The deliberate `set-delivery --delivery external` command clears obsolete
pre-launch errors, but preserves uncertain outstanding delivery diagnostics. A historical
error with no pending content does not cause a self-notification or extra retry.
Older watchers without runtime executable discovery can still require `stop`,
then `start` from the current IDE terminal after an update. This preserves
registrations and pending notifications. Verify that a real pending retry is
queued and its error clears; queue acceptance does not establish consumption.
An already-running watcher holds its loaded Python implementation. After updating
the relay code, gracefully `stop` it before changing delivery modes, then `start`
and inspect `status`. A mode change itself does not require restarting a watcher
that already supports delivery modes. Preserve a Claude author UUID; a failed
Codex lookup for that UUID does not establish a stale Claude session.

State is small, overwritten JSON under ignored `TestOutput/inter-session/`.
No transcripts, model payloads, corpora or backup generations are copied.
The maintained implementation and its focused tests are under `tools/scripts/`;
run the tests with:

```powershell
python -m unittest discover -s C:/dev/Multitool/Multitool.Shared/tools/scripts -p test_inter_session.py
```

The original queue setup was checked against installed `codex-cli
0.154.0-alpha.6.2`, including an accepted live notification, hidden startup,
duplicate-start suppression and graceful shutdown. Both root roles are now
registered. Focused tests cover ownership routing, explicit publication, stale
draft rejection, legacy state migration, debounce, replacement and failed-peer
retry without sending test messages to either live session. Upgrading an already
acknowledged legacy receipt does not replay notifications; an unmatched old
receipt remains pending because a digest cannot recover the old contents.
The current watcher and registration state are available through `status`.

September 22 recovery: the live watcher had an obsolete executable search path.
Graceful restart from the current IDE environment retained both roles and queued
the pending foundation notification. The focused suite then passed 20 tests,
including 24 partial-document rejection subcases and complete publication by
either role. Queue acceptance remains distinct from recipient consumption.

The subsequent mixed-tool correction preserves Bethesda's Claude author UUID and
sets its delivery to `external`. The watcher was gracefully restarted with this
implementation; status confirms both registrations and the external mode. No
artificial notification was sent. The focused suite passes 27 tests, adding mixed
delivery, legacy defaults, validation without state mutation, failed-queue cleanup,
publication in both directions, pending-update preservation and CLI identity
preservation. The external watcher's delivery or consumption is not established
by those checks.

September 24 roster generalization: the relay reads its roles from
`inter-session-roles.json` instead of a fixed pair, and adds the owner-authorized
`documents` role for the DocumentMultitool session. Publication requires only the
role sections and rows already present, so a newly rostered role cannot block its
peers before it joins. The focused suite passes 61 tests: every earlier case runs
unchanged with two roles and again with a third rostered role present, alongside
roster validation, prefix-safe role matching, stable hashes for existing roles,
routing among three roles, a new role joining through publication, and rejection
of state that names a removed role. No live notification was sent.

November 11 roster addition: the owner authorized a `mobile` role for a second
Claude Code session in BethesdaMultitool, which stages source-only packages for the
mobile titles (the Elder Scrolls Travels games). Like Bethesda it registers an
explicit author UUID with `--delivery external` and reads the canonical file
itself. The roster gained the role, the watcher was gracefully restarted to load
it, `status` confirmed the two existing registrations, and only then was the new
role registered, as the Role roster section requires.
