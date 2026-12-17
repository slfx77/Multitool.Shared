#!/usr/bin/env python3
"""Explicit peer-session notifications for the repository's canonical INTER-SESSION.md."""

import argparse
from contextlib import contextmanager
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tempfile
import time
import uuid

ROOT = Path(__file__).resolve().parents[2]
DOCUMENT = ROOT / "INTER-SESSION.md"
STATE_DIR = ROOT / "TestOutput" / "inter-session"
ROLE_FILE = Path(__file__).resolve().with_name("inter-session-roles.json")
ROLE_NAME = re.compile(r"^[a-z][a-z0-9-]{1,31}$")


def load_roles(path):
    """Read the owner-approved role roster: unique lowercase slugs in canonical order."""
    data = json.loads(Path(path).read_text("utf-8"))
    roles = data.get("roles") if isinstance(data, dict) else None
    if not isinstance(roles, list) or not roles:
        raise ValueError("The role roster must list at least one role")
    if any(not isinstance(role, str) or not ROLE_NAME.match(role) for role in roles):
        raise ValueError("Roles must be lowercase slugs of 2-32 letters, digits or hyphens")
    if len(set(roles)) != len(roles):
        raise ValueError("The role roster contains a duplicate role")
    return tuple(roles)


ROLES = load_roles(ROLE_FILE)


def role_pattern():
    """Match any rostered role name, longest first so a prefix cannot shadow a longer role."""
    return "|".join(re.escape(role) for role in sorted(ROLES, key=len, reverse=True))
DELIVERY_MODES = ("codex", "external")
ROUTING = "peer-v1"
OUTSTANDING = ("attempting", "queued", "uncertain")


class QueueDeliveryNotStarted(RuntimeError):
    """Report a transport failure known to precede starting a queue process."""


class QueueDeliveryUncertain(RuntimeError):
    """Report a launched queue command whose acceptance cannot be established."""


def notification_hashes(content):
    """Hash peer and common text for each role, excluding its own update and checkpoint row.

    Section ownership follows the canonical level-two Foundation/Bethesda update
    headings. Unowned text reaches both roles; publish supplies explicit authorship
    for changes to that text. Blank lines and platform line endings are immaterial.
    """
    lines = {role: [] for role in ROLES}
    owner = None
    for line in content.decode("utf-8-sig").splitlines():
        heading = re.match(r"^##\s+(.+?)\s*$", line)
        if heading:
            update = re.match(rf"^({role_pattern()}) update(?:\s|$)", heading[1], re.IGNORECASE)
            owner = update[1].lower() if update else None
        row = re.match(rf"^\|\s*`({role_pattern()})`\s*\|", line, re.IGNORECASE)
        line_owner = row[1].lower() if row else owner
        if line.strip():
            for role in ROLES:
                if role != line_owner:
                    lines[role].append(line)
    return {role: hashlib.sha256("\n".join(parts).encode("utf-8")).hexdigest()
            for role, parts in lines.items()}


def publication_structure(content):
    """Collect coordination sections, prose and populated role rows without freezing their wording."""
    sections = {"preamble": []}
    rows = {}
    section = "preamble"
    title = False
    for line in content.decode("utf-8-sig").splitlines():
        heading = re.match(r"^##\s+(.+?)\s*$", line)
        if heading:
            update = re.match(rf"^({role_pattern()}) update(?:\s|$)", heading[1], re.IGNORECASE)
            section = "role:" + update[1].lower() if update else "shared:" + heading[1].casefold()
            if section in sections:
                raise ValueError("Coordination draft contains a duplicate section: " + heading[1])
            sections[section] = []
        elif re.match(r"^#\s+\S", line):
            title = True
        else:
            row = re.match(rf"^\|\s*`({role_pattern()})`\s*\|", line, re.IGNORECASE)
            if row:
                role = row[1].lower()
                if role in rows:
                    raise ValueError("Coordination draft contains a duplicate ownership row: " + role)
                rows[role] = any(cell.strip() for cell in line[row.end():].split("|"))
            if line.strip() and not line.lstrip().startswith(("#", "|")):
                sections[section].append(line)
    return sections, rows, title


def validate_publication(current, content):
    """Reject truncated structured handoffs before changing the document or acknowledgement state.

    Existing shared sections and their prose must remain present, as must every role
    update and ownership row already in the document. A newly rostered role joins by
    publishing its own nonempty update and row; until then it cannot block its peers.
    Wording, dates and additional sections may change; this is a completeness check,
    not a restriction on who may edit their contents. Legacy unstructured documents
    retain their existing publication behavior.
    """
    previous, previous_rows, had_title = publication_structure(current)
    if not any("role:" + role in previous for role in ROLES):
        return
    proposed, rows, has_title = publication_structure(content)
    required = set(previous)
    missing = sorted(required - set(proposed))
    empty = sorted(section for section in set(proposed)
                   if not proposed[section] and (previous.get(section) or section.startswith("role:")))
    absent_rows = [role for role in ROLES if (role in previous_rows or role in rows) and not rows.get(role)]
    if missing or empty or absent_rows or (had_title and not has_title):
        details = []
        if missing:
            details.append("missing sections: " + ", ".join(missing))
        if empty:
            details.append("empty sections: " + ", ".join(empty))
        if absent_rows:
            details.append("missing or empty ownership rows: " + ", ".join(absent_rows))
        if had_title and not has_title:
            details.append("missing document title")
        raise ValueError("Publish requires the complete canonical handoff; " + "; ".join(details))


@contextmanager
def locked(path, wait=True):
    """Hold an OS-owned lock, automatically released even if the process crashes."""
    path.parent.mkdir(parents=True, exist_ok=True)
    with path.open("a+b") as handle:
        if handle.seek(0, 2) == 0:
            handle.write(b"0")
            handle.flush()
        deadline = time.monotonic() + (45 if wait else 0)
        while True:
            try:
                handle.seek(0)
                if os.name == "nt":
                    import msvcrt
                    msvcrt.locking(handle.fileno(), msvcrt.LK_NBLCK, 1)
                else:
                    import fcntl
                    fcntl.flock(handle.fileno(), fcntl.LOCK_EX | fcntl.LOCK_NB)
                break
            except OSError as error:
                if time.monotonic() >= deadline:
                    raise BlockingIOError(f"Lock busy: {path.name}") from error
                time.sleep(.05)
        try:
            yield
        finally:
            handle.seek(0)
            if os.name == "nt":
                msvcrt.locking(handle.fileno(), msvcrt.LK_UNLCK, 1)
            else:
                fcntl.flock(handle.fileno(), fcntl.LOCK_UN)


class Relay:
    """Keep registered author identities separate from their notification delivery mode."""

    def __init__(self, document, state_dir, queue, clock=time.time, debounce=2.0):
        self.document = Path(document).resolve()
        self.state_dir = Path(state_dir)
        self.queue, self.clock, self.debounce = queue, clock, debounce

    @contextmanager
    def state(self):
        """Serialize registration and delivery so a replaced registration cannot race a send."""
        with locked(self.state_dir / "state.lock"):
            path = self.state_dir / "state.json"
            if path.exists() and path.stat().st_size > 65536:
                raise ValueError("Local state exceeds its 64 KiB bound")
            original = path.read_text("utf-8") if path.exists() else ""
            data = json.loads(original) if original else {"recipients": {}}
            recipients = data["recipients"]
            if set(recipients) - set(ROLES):
                raise ValueError("Local state contains an unrecognized role")
            threads = [str(uuid.UUID(item["thread"])) for item in recipients.values()]
            if len(set(threads)) != len(threads):
                raise ValueError("Each role must name a distinct session")
            if any(item.get("delivery", "codex") not in DELIVERY_MODES for item in recipients.values()):
                raise ValueError("Local state contains an unrecognized delivery mode")
            yield data
            encoded = json.dumps(data, indent=2) + "\n"
            if encoded != original:
                self._store_state(data)

    def _store_state(self, data):
        """Atomically persist under the existing state lock, including intent before delivery."""
        path = self.state_dir / "state.json"
        temporary = path.with_suffix(".tmp")
        temporary.write_text(json.dumps(data, indent=2) + "\n", encoding="utf-8")
        temporary.replace(path)

    def register(self, role, thread, delivery="codex"):
        """Return current canonical text and baseline only the explicitly registered recipient."""
        if role not in ROLES:
            raise ValueError("Role must be one of: " + ", ".join(ROLES))
        if delivery not in DELIVERY_MODES:
            raise ValueError("Delivery must be codex or external")
        thread = str(uuid.UUID(thread))
        with self.state() as data:
            if any(item["thread"] == thread for name, item in data["recipients"].items() if name != role):
                raise ValueError("Each role must name a distinct session")
            content = self.document.read_bytes()
            digest = hashlib.sha256(content).hexdigest()
            hashes = notification_hashes(content)
            self.migrate(data, digest, hashes)
            data["recipients"][role] = {"thread": thread, "hash": hashes[role],
                                        "document_hash": digest, "routing": ROUTING, "delivery": delivery}
            if data.get("observed_hash") != digest:
                data.update(observed_hash=digest, observed_at=self.clock())
            if all(item["hash"] == hashes[name] for name, item in data["recipients"].items()):
                data["last_check"] = {"at": self.clock(), "result": "unchanged", "hash": digest}
        return content.decode("utf-8-sig")

    def set_delivery(self, role, delivery):
        """Change an existing role's transport without replacing its identity or acknowledging updates.

        External recipients watch the canonical file independently. Clear obsolete
        queue failures when disabling Codex delivery, but retain the acknowledged
        hash so returning to Codex still delivers meaningful pending changes.
        """
        if role not in ROLES:
            raise ValueError("Role must be one of: " + ", ".join(ROLES))
        if delivery not in DELIVERY_MODES:
            raise ValueError("Delivery must be codex or external")
        with self.state() as data:
            if role not in data["recipients"]:
                raise ValueError("Role must already be registered")
            recipient = data["recipients"][role]
            recipient["delivery"] = delivery
            if delivery == "external":
                if recipient.get("notification", {}).get("state") not in OUTSTANDING:
                    recipient.pop("error", None)
                recipient.pop("retry_at", None)
            return dict(recipient)

    @staticmethod
    def migrate(data, digest, hashes):
        """Upgrade acknowledged legacy receipts without replaying old notifications.

        An older, unmatched receipt remains pending because its original contents
        cannot be reconstructed safely from a digest.
        """
        for role, recipient in data["recipients"].items():
            if recipient.get("routing") != ROUTING:
                if recipient["hash"] == digest:
                    recipient.update(hash=hashes[role], document_hash=digest)
                recipient["routing"] = ROUTING

    def publish(self, thread, content, expected_hash):
        """Atomically publish a registered author's edit and acknowledge only that author.

        The expected full-document digest prevents replacing a newer peer update.
        Invalid UTF-8, an unknown session, a stale digest or a truncated structured
        handoff leaves the file and acknowledgement state unchanged.
        The watcher retains normal debounce and retry handling for the other role.
        """
        thread = str(uuid.UUID(thread))
        hashes = notification_hashes(content)
        digest = hashlib.sha256(content).hexdigest()
        with self.state() as data:
            role = next((name for name, item in data["recipients"].items()
                         if item["thread"] == thread), None)
            if role is None:
                raise ValueError("Only a registered root session may publish")
            current = self.document.read_bytes()
            current_hash = hashlib.sha256(current).hexdigest()
            if current_hash != expected_hash:
                raise ValueError("Canonical handoff changed; reread it and reapply your edit")
            validate_publication(current, content)
            self.migrate(data, current_hash, notification_hashes(current))
            if current != content:
                temporary = None
                try:
                    with tempfile.NamedTemporaryFile(dir=self.document.parent,
                                                     prefix=self.document.name + ".", suffix=".tmp",
                                                     delete=False) as output:
                        temporary = Path(output.name)
                        output.write(content)
                    if self.document.read_bytes() != current:
                        raise ValueError("Canonical handoff changed; reread it and reapply your edit")
                    temporary.replace(self.document)
                finally:
                    if temporary is not None:
                        temporary.unlink(missing_ok=True)
            recipient = data["recipients"][role]
            recipient.update(hash=hashes[role], document_hash=digest, acknowledged_at=self.clock())
            if "notification" in recipient:
                recipient["notification"].update(state="acknowledged", acknowledged_at=self.clock())
            # Reading and publishing acknowledges content, not a repaired queue transport.
            # Retain the last delivery failure until an actual queue attempt succeeds.
            recipient.pop("retry_at", None)
            if data.get("observed_hash") != digest:
                data.update(observed_hash=digest, observed_at=self.clock())
        return digest

    def acknowledge(self, thread, expected_hash):
        """Acknowledge a registered reader's current canonical snapshot without publishing.

        A stale digest or a raw save during hashing leaves acknowledgement state
        unchanged. A later raw save remains different from this stored snapshot and
        is pending on the next check. Other recipients and delivery history survive.
        """
        thread = str(uuid.UUID(thread))
        with self.state() as data:
            role = next((name for name, item in data["recipients"].items()
                         if item["thread"] == thread), None)
            if role is None:
                raise ValueError("Only a registered root session may acknowledge")
            content = self.document.read_bytes()
            digest = hashlib.sha256(content).hexdigest()
            if digest != expected_hash:
                raise ValueError("Canonical handoff changed; reread it before acknowledging")
            hashes = notification_hashes(content)
            if self.document.read_bytes() != content:
                raise ValueError("Canonical handoff changed; reread it before acknowledging")
            recipient = data["recipients"][role]
            recipient.update(hash=hashes[role], document_hash=digest, routing=ROUTING,
                             acknowledged_at=self.clock())
            if "notification" in recipient:
                recipient["notification"].update(state="acknowledged", acknowledged_at=self.clock())
            recipient.pop("retry_at", None)
        return digest

    def retry_delivery(self, thread, notification_id):
        """Explicitly reconcile one uncertain intent, permitting a later latest-state attempt.

        This does not send a message. An earlier uncertain command may have been
        accepted, so an operator-requested retry can still duplicate a notification.
        Matching the registered identity and intent prevents retiring a newer send.
        """
        thread = str(uuid.UUID(thread))
        with self.state() as data:
            recipient = next((item for item in data["recipients"].values()
                              if item["thread"] == thread), None)
            if recipient is None:
                raise ValueError("Only a registered root session may reconcile delivery")
            notification = recipient.get("notification", {})
            if (notification.get("id") != notification_id or
                    notification.get("state") not in ("attempting", "uncertain")):
                raise ValueError("Retry requires the current uncertain notification ID")
            notification.update(state="retry-requested", reconciled_at=self.clock())
            recipient.pop("retry_at", None)
        return notification_id

    def dispatch(self):
        """Queue Codex recipients only; leave external recipients' pending hashes unacknowledged."""
        with self.state() as data:
            now = self.clock()
            try:
                content = self.document.read_bytes()
                digest = hashlib.sha256(content).hexdigest()
                hashes = notification_hashes(content)
            except (OSError, UnicodeError) as error:
                description = str(error)[:300]
                if data.get("last_check", {}).get("error") != description:
                    data["last_check"] = {"at": now, "result": "file unavailable", "error": description}
                    data.pop("observed_hash", None)
                return "file unavailable"
            self.migrate(data, digest, hashes)
            if digest != data.get("observed_hash"):
                data.update(observed_hash=digest, observed_at=now)
            result = "unchanged"
            attempted = False
            pending = {role: item for role, item in data["recipients"].items()
                       if item["hash"] != hashes[role]}
            queue_pending = {role: item for role, item in pending.items()
                             if item.get("delivery", "codex") == "codex"}
            if not data["recipients"]:
                result = "no recipients registered"
            elif not queue_pending:
                if pending:
                    result = "external updates pending"
            elif now - data["observed_at"] < self.debounce:
                result = "debouncing"
            else:
                uncertain = retrying = coalesced = queued = False
                for role in ROLES:
                    if role not in queue_pending:
                        continue
                    recipient = queue_pending[role]
                    notification = recipient.get("notification", {})
                    if notification.get("state") in OUTSTANDING:
                        if notification["state"] == "queued":
                            coalesced = True
                        else:
                            uncertain = True
                        continue
                    if now < recipient.get("retry_at", 0):
                        retrying = True
                        continue
                    notification = {"id": uuid.uuid4().hex, "state": "attempting", "hash": hashes[role],
                                    "document_hash": digest, "attempted_at": now}
                    recipient["notification"] = notification
                    # A crash after acceptance must leave a visible outstanding intent,
                    # rather than automatically repeating a possibly accepted command.
                    self._store_state(data)
                    message = (f"INTER-SESSION.md has a peer or shared update (sha256 {digest}). "
                               f"Read the canonical handoff at {self.document}. "
                               f"You are the registered {role} session; use the current file contents. "
                               f"Notification {notification['id']} coalesces later updates until you read and "
                               "acknowledge the current canonical SHA (not an older notice SHA): "
                               f'python "{Path(__file__).resolve()}" acknowledge --thread {recipient["thread"]} '
                               "--expected-sha256 CURRENT_CANONICAL_SHA256")
                    try:
                        attempted = True
                        self.queue(recipient["thread"], message)
                    except QueueDeliveryNotStarted as error:
                        notification["state"] = "not-started"
                        recipient.update(error=str(error)[:300], attempted_at=now, retry_at=now + 30)
                        retrying = True
                    except Exception as error:
                        # Unknown exceptions are also uncertain: only a proven launch
                        # failure is safe for an unattended retry.
                        notification["state"] = "uncertain"
                        recipient.update(error=str(error)[:300], attempted_at=now)
                        recipient.pop("retry_at", None)
                        uncertain = True
                    else:
                        notification.update(state="queued", queued_at=now)
                        recipient.update(hash=hashes[role], document_hash=digest, delivered_at=now)
                        recipient.pop("error", None)
                        recipient.pop("retry_at", None)
                        queued = True
                if uncertain:
                    result = "delivery uncertain"
                elif retrying:
                    result = "retry pending"
                elif coalesced:
                    result = "updates coalesced"
                elif queued:
                    result = "queued"
            previous = data.get("last_check", {})
            if attempted or previous.get("hash") != digest or (result != "unchanged" and previous.get("result") != result):
                data["last_check"] = {"at": now, "result": result, "hash": digest}
            return result

    def status(self):
        """Read registered recipients and the most recent meaningful check without idle disk writes."""
        with self.state() as data:
            return data


def _recent_executables(directory, pattern):
    """List existing binaries in one known installation layout, newest first without recursive search.

    Updating applications may remove directories between enumeration and metadata reads.
    An unavailable candidate or installation root must not hide later fallback locations.
    Equal modification times use the absolute path for deterministic ordering.
    """
    candidates = []
    try:
        for executable in directory.glob(pattern):
            try:
                if executable.is_file():
                    candidates.append((executable.stat().st_mtime_ns, str(executable.absolute())))
            except OSError:
                continue
    except OSError:
        pass
    return [path for _, path in sorted(candidates, key=lambda item: (-item[0], item[1].casefold()))]


def codex_executables():
    """Resolve PATH and known per-user Windows installs anew for every delivery attempt.

    PATH retains precedence. A long-lived watcher may inherit a removed versioned
    PATH directory after an update, so Windows falls back to the VS Code extension,
    its Insiders equivalent, then the desktop application's versioned bin directory.
    No session database, registry entry, network source or executable cache is used.
    """
    seen = set()
    executable = shutil.which("codex")
    if executable:
        path = str(Path(executable).absolute())
        seen.add(path.casefold() if sys.platform == "win32" else path)
        yield path
    if sys.platform != "win32":
        return
    home = Path.home()
    locations = [(home / editor / "extensions", "openai.chatgpt-*/bin/windows-x86_64/codex.exe")
                 for editor in (".vscode", ".vscode-insiders")]
    local_app_data = os.environ.get("LOCALAPPDATA")
    if local_app_data:
        locations.append((Path(local_app_data) / "OpenAI" / "Codex" / "bin", "*/codex.exe"))
    for directory, pattern in locations:
        for path in _recent_executables(directory, pattern):
            identity = path.casefold()
            if identity not in seen:
                seen.add(identity)
                yield path


def queue_message(thread, message):
    """Use an installed CLI, falling back only when process launch fails before queue acceptance.

    A nonzero queue result or timeout is not retried through another installation:
    the process ran, and another queue attempt could duplicate the notification.
    The relay retains uncertain intent for explicit acknowledgement or reconciliation.
    """
    launch_error = None
    for executable in codex_executables():
        try:
            result = subprocess.run([executable, "queue", "--thread", thread, "--message", message],
                                    capture_output=True, text=True, encoding="utf-8", errors="replace", timeout=20, cwd=ROOT,
                                    creationflags=subprocess.CREATE_NO_WINDOW if os.name == "nt" else 0)
        except OSError as error:
            launch_error = error
            continue
        except subprocess.TimeoutExpired as error:
            raise QueueDeliveryUncertain("codex queue timed out; acceptance is unknown") from error
        if result.returncode:
            raise QueueDeliveryUncertain(result.stderr.strip()[:300] or
                                         f"codex queue exited {result.returncode}; acceptance is unknown")
        return
    description = "codex executable was not found on PATH or in known installed locations"
    if launch_error is not None:
        description = "No discovered codex executable could be launched: " + str(launch_error)[:200]
    raise QueueDeliveryNotStarted(description) from launch_error


def running(state_dir):
    """Probe the live watcher lock without trusting or signaling a stale process identifier."""
    try:
        with locked(state_dir / "watch.lock", wait=False):
            return False
    except BlockingIOError:
        return True


def watch(relay):
    """One foreground worker; start launches this command without a visible Windows console."""
    try:
        with locked(relay.state_dir / "watch.lock", wait=False):
            stop = relay.state_dir / "stop"
            with relay.state() as data:
                data["watcher"] = {"pid": os.getpid(), "started_at": time.time()}
            try:
                while not stop.exists():
                    relay.dispatch()
                    time.sleep(2)
            except KeyboardInterrupt:
                pass
            finally:
                with relay.state() as data:
                    data["watcher"]["stopped_at"] = time.time()
                stop.unlink(missing_ok=True)
    except BlockingIOError:
        return "already running"
    return "stopped"


def start(relay):
    """Start at most one hidden worker, without installing a service or startup entry."""
    with locked(relay.state_dir / "launch.lock"):
        if running(relay.state_dir):
            return "already running"
        (relay.state_dir / "stop").unlink(missing_ok=True)
        flags = (subprocess.CREATE_NO_WINDOW | subprocess.CREATE_NEW_PROCESS_GROUP) if os.name == "nt" else 0
        child = subprocess.Popen([sys.executable, str(Path(__file__).resolve()), "watch"], cwd=ROOT,
                                 stdin=subprocess.DEVNULL, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL,
                                 creationflags=flags, start_new_session=os.name != "nt")
        for _ in range(60):
            if running(relay.state_dir):
                return "started"
            if child.poll() is not None:
                raise RuntimeError("Watcher exited during startup; run watch to inspect the error")
            time.sleep(.05)
        raise RuntimeError("Watcher startup has not completed; inspect status before retrying")


def stop(relay):
    """Request a graceful exit and allow in-flight queue commands to complete."""
    with locked(relay.state_dir / "launch.lock"):
        if not running(relay.state_dir):
            return "already stopped"
        (relay.state_dir / "stop").touch()
        for _ in range(100):
            if not running(relay.state_dir):
                return "stopped"
            time.sleep(.05)
        return "stop requested; an in-flight queue is allowed to finish"


def main():
    """Expose only the canonical mailbox and explicitly registered roles from the roster."""
    sys.stdout.reconfigure(encoding="utf-8")
    sys.stderr.reconfigure(encoding="utf-8")
    parser = argparse.ArgumentParser(description=__doc__)
    commands = parser.add_subparsers(dest="command", required=True)
    registration = commands.add_parser("register", help="Register one role and print the current canonical handoff")
    registration.add_argument("--role", choices=ROLES, required=True)
    registration.add_argument("--thread", default=os.environ.get("CODEX_THREAD_ID"))
    registration.add_argument("--delivery", choices=DELIVERY_MODES, default="codex")
    delivery = commands.add_parser("set-delivery", help="Change a registered role's delivery without acknowledging updates")
    delivery.add_argument("--role", choices=ROLES, required=True)
    delivery.add_argument("--delivery", choices=DELIVERY_MODES, required=True)
    publication = commands.add_parser("publish", help="Publish an edit without notifying its registered author")
    publication.add_argument("--input", type=Path, required=True)
    publication.add_argument("--expected-sha256", required=True)
    publication.add_argument("--thread", default=os.environ.get("CODEX_THREAD_ID"))
    acknowledgement = commands.add_parser("acknowledge", help="Acknowledge reading the current canonical SHA")
    acknowledgement.add_argument("--expected-sha256", required=True)
    acknowledgement.add_argument("--thread", default=os.environ.get("CODEX_THREAD_ID"))
    retry = commands.add_parser("retry-delivery", help="Reconcile an uncertain intent; may duplicate an accepted notice")
    retry.add_argument("--notification-id", required=True)
    retry.add_argument("--thread", default=os.environ.get("CODEX_THREAD_ID"))
    for command in ("start", "stop", "status", "check", "dispatch", "watch"):
        commands.add_parser(command)
    args = parser.parse_args()
    relay = Relay(DOCUMENT, STATE_DIR, queue_message)
    try:
        if args.command == "register":
            if not args.thread:
                parser.error("--thread or CODEX_THREAD_ID is required")
            print(relay.register(args.role, args.thread, args.delivery), end="")
        elif args.command == "set-delivery":
            print(json.dumps(relay.set_delivery(args.role, args.delivery), indent=2))
        elif args.command == "publish":
            if not args.thread:
                parser.error("--thread or CODEX_THREAD_ID is required")
            if args.input.resolve() == DOCUMENT.resolve():
                parser.error("--input must be a draft file, not the canonical handoff")
            print(relay.publish(args.thread, args.input.read_bytes(), args.expected_sha256))
        elif args.command in ("acknowledge", "retry-delivery"):
            if not args.thread:
                parser.error("--thread or CODEX_THREAD_ID is required")
            if args.command == "acknowledge":
                print(relay.acknowledge(args.thread, args.expected_sha256))
            else:
                print(relay.retry_delivery(args.thread, args.notification_id))
        elif args.command == "status":
            print(json.dumps({"document": str(DOCUMENT), "running": running(STATE_DIR), **relay.status()}, indent=2))
        elif args.command in ("check", "dispatch"):
            print(relay.dispatch())
        else:
            print({"start": start, "stop": stop, "watch": watch}[args.command](relay))
    except (OSError, ValueError, KeyError, RuntimeError) as error:
        print(f"inter-session: {error}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
