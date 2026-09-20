# Local session coordination

The owner authorized a foundation session and a separate Bethesda session.
Both use the single live file
`C:/dev/Multitool/Multitool.Shared/INTER-SESSION.md`, regardless of their checkout
or pinned Shared version. Commit the coordination document with meaningful
checkpoints; do not copy it into each consumer as a second live mailbox.

## Start or resume a participating session

Read `INTER-SESSION.md` and the applicable handoff, then register the root session:

```powershell
python C:/dev/Multitool/Multitool.Shared/tools/scripts/inter_session.py register --role bethesda
python C:/dev/Multitool/Multitool.Shared/tools/scripts/inter_session.py start
```

The foundation session uses `--role foundation`. Registration uses the current
`CODEX_THREAD_ID`, prints the current coordination file, and records that initial
content as seen. A replacement session registers the same role; subagents must
not replace their parent. An explicit `--thread UUID` is available when the caller
does not inherit the session environment. Register only a session the owner has
authorized to participate.

## Delivery

The helper watches the file by content hash, debounces editor saves and queues a
short notification through the installed `codex queue --thread UUID --message TEXT`
command. Only the two explicitly registered roles receive messages. Repeated
checks of unchanged content do not queue anything. A failed queue request remains
eligible for retry; a successful command records queue acceptance, not proof that
the recipient read the file.

Notifications do not interrupt an in-flight tool. Codex may deliver a queued
message at a session boundary or when the session resumes. The helper does not
invoke `codex exec`/`resume` or create sessions. Codex controls prompt consumption;
processing a queued notification can use normal session tokens. Read the file before changing shared
contracts even if a notification has not appeared yet. Do not automatically edit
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

State is small, overwritten JSON under ignored `TestOutput/inter-session/`.
No transcripts, model payloads, corpora or backup generations are copied.
The maintained implementation and its focused tests are under `tools/scripts/`;
run the tests with:

```powershell
python -m unittest discover -s C:/dev/Multitool/Multitool.Shared/tools/scripts -p test_inter_session.py
```

The command shape was checked against installed `codex-cli 0.154.0-alpha.6.2`.
A live queue smoke test for the existing foundation thread was accepted during
setup. Seven focused tests pass for registration, two-recipient delivery,
deduplication, debounce, replacement and failed-recipient retry. Live startup,
duplicate-start suppression, one actual mailbox change queued to the foundation
thread, and graceful shutdown were checked. The watcher is restarted after that
check and remains running. Its current state is available through `status`.
The Bethesda recipient cannot be registered or verified until that new
session exists; its handoff instructs it to register itself.
