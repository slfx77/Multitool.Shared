#!/usr/bin/env python3
"""Explicit two-session notifications for the repository's canonical INTER-SESSION.md."""

import argparse
from contextlib import contextmanager
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import time
import uuid

ROOT = Path(__file__).resolve().parents[2]
DOCUMENT = ROOT / "INTER-SESSION.md"
STATE_DIR = ROOT / "TestOutput" / "inter-session"
ROLES = ("foundation", "bethesda")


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
    """Keep a bounded local state; queue only explicitly registered role UUIDs."""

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
                raise ValueError("The two roles must name distinct sessions")
            yield data
            encoded = json.dumps(data, indent=2) + "\n"
            if encoded != original:
                temporary = path.with_suffix(".tmp")
                temporary.write_text(encoded, encoding="utf-8")
                temporary.replace(path)

    def register(self, role, thread):
        """Return current canonical text and baseline only the explicitly registered recipient."""
        if role not in ROLES:
            raise ValueError("Role must be foundation or bethesda")
        thread = str(uuid.UUID(thread))
        with self.state() as data:
            if any(item["thread"] == thread for name, item in data["recipients"].items() if name != role):
                raise ValueError("The two roles must name distinct sessions")
            content = self.document.read_bytes()
            digest = hashlib.sha256(content).hexdigest()
            data["recipients"][role] = {"thread": thread, "hash": digest}
            if data.get("observed_hash") != digest:
                data.update(observed_hash=digest, observed_at=self.clock())
            if all(item["hash"] == digest for item in data["recipients"].values()):
                data["last_check"] = {"at": self.clock(), "result": "unchanged", "hash": digest}
        return content.decode("utf-8-sig")

    def dispatch(self):
        """Debounce changed contents and advance each recipient's hash only after a successful queue."""
        with self.state() as data:
            now = self.clock()
            try:
                digest = hashlib.sha256(self.document.read_bytes()).hexdigest()
            except OSError as error:
                description = str(error)[:300]
                if data.get("last_check", {}).get("error") != description:
                    data["last_check"] = {"at": now, "result": "file unavailable", "error": description}
                    data.pop("observed_hash", None)
                return "file unavailable"
            if digest != data.get("observed_hash"):
                data.update(observed_hash=digest, observed_at=now)
            result = "unchanged"
            attempted = False
            if not data["recipients"]:
                result = "no recipients registered"
            elif all(item["hash"] == digest for item in data["recipients"].values()):
                pass
            elif now - data["observed_at"] < self.debounce:
                result = "debouncing"
            else:
                for role in ROLES:
                    if role not in data["recipients"]:
                        continue
                    recipient = data["recipients"][role]
                    if recipient["hash"] == digest:
                        continue
                    if now < recipient.get("retry_at", 0):
                        result = "retry pending"
                        continue
                    message = (f"INTER-SESSION.md changed (sha256 {digest}). "
                               f"Read the canonical handoff at {self.document}. "
                               f"You are the registered {role} session; use the current file contents.")
                    try:
                        attempted = True
                        self.queue(recipient["thread"], message)
                    except Exception as error:  # A failed queue remains pending for the next check.
                        recipient.update(error=str(error)[:300], attempted_at=now, retry_at=now + 30)
                        result = "retry pending"
                    else:
                        recipient.update(hash=digest, delivered_at=now)
                        recipient.pop("error", None)
                        recipient.pop("retry_at", None)
                        if result != "retry pending":
                            result = "queued"
            previous = data.get("last_check", {})
            if attempted or previous.get("hash") != digest or (result != "unchanged" and previous.get("result") != result):
                data["last_check"] = {"at": now, "result": result, "hash": digest}
            return result

    def status(self):
        """Read registered recipients and the most recent meaningful check without idle disk writes."""
        with self.state() as data:
            return data


def queue_message(thread, message):
    """Use only the installed supported CLI, without shell expansion or session database access."""
    executable = shutil.which("codex")
    if not executable:
        raise RuntimeError("codex executable was not found on PATH")
    result = subprocess.run([executable, "queue", "--thread", thread, "--message", message],
                            capture_output=True, text=True, encoding="utf-8", errors="replace", timeout=20, cwd=ROOT,
                            creationflags=subprocess.CREATE_NO_WINDOW if os.name == "nt" else 0)
    if result.returncode:
        raise RuntimeError(result.stderr.strip()[:300] or f"codex queue exited {result.returncode}")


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
    """Expose only the canonical mailbox and explicitly registered foundation/bethesda roles."""
    sys.stdout.reconfigure(encoding="utf-8")
    sys.stderr.reconfigure(encoding="utf-8")
    parser = argparse.ArgumentParser(description=__doc__)
    commands = parser.add_subparsers(dest="command", required=True)
    registration = commands.add_parser("register", help="Register one role and print the current canonical handoff")
    registration.add_argument("--role", choices=ROLES, required=True)
    registration.add_argument("--thread", default=os.environ.get("CODEX_THREAD_ID"))
    for command in ("start", "stop", "status", "check", "dispatch", "watch"):
        commands.add_parser(command)
    args = parser.parse_args()
    relay = Relay(DOCUMENT, STATE_DIR, queue_message)
    try:
        if args.command == "register":
            if not args.thread:
                parser.error("--thread or CODEX_THREAD_ID is required")
            print(relay.register(args.role, args.thread), end="")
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
