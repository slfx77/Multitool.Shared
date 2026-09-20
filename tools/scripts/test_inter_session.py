"""Exercise the two-session relay without contacting any real session."""
from __future__ import annotations

import importlib.util
import os
import sys
import tempfile
import unittest
from pathlib import Path

SPEC = importlib.util.spec_from_file_location("inter_session", Path(__file__).with_name("inter_session.py"))
relay = importlib.util.module_from_spec(SPEC)
sys.modules[SPEC.name] = relay
SPEC.loader.exec_module(relay)

THREADS = ("11111111-1111-4111-8111-111111111111", "22222222-2222-4222-8222-222222222222")


class RelayTests(unittest.TestCase):
    def setUp(self):
        temporary = tempfile.TemporaryDirectory()
        self.addCleanup(temporary.cleanup)
        self.root = Path(temporary.name)
        self.document = self.root / "INTER_SESSION.md"
        self.document.write_text("Initial coordination contents.\n", encoding="utf-8")
        self.now = 100.0
        self.messages = []
        self.attempts = []
        self.failures = set()
        self.relay = relay.Relay(self.document, self.root / "state", self.queue,
                                 clock=lambda: self.now, debounce=2.0)

    def queue(self, thread, message):
        self.attempts.append((thread, message))
        if thread in self.failures:
            raise RuntimeError("Simulated queue outage")
        self.messages.append((thread, message))

    def register_both(self):
        for role, thread in zip(relay.ROLES, THREADS):
            self.assertEqual(self.relay.register(role, thread),
                             self.document.read_bytes().decode("utf-8"))

    def change(self, contents="Private updated canonical contents.\n", replace=False):
        destination = self.document.with_suffix(".tmp") if replace else self.document
        destination.write_bytes(contents.encode("utf-8"))
        if replace:
            destination.replace(self.document)
        self.relay.dispatch()

    def test_exact_roles_and_registration_validation(self):
        self.assertEqual(relay.ROLES, ("foundation", "bethesda"))
        with self.assertRaises(ValueError):
            self.relay.register("unexpected", THREADS[0])
        with self.assertRaises(ValueError):
            self.relay.register("foundation", "not-a-uuid")
        self.relay.register("foundation", THREADS[0])
        with self.assertRaises(ValueError):
            self.relay.register("bethesda", THREADS[0])
        self.assertIsInstance(self.relay.status(), dict)
        self.assertEqual(self.messages, [])

    def test_single_role_receives_changes_and_later_registration_baselines(self):
        self.assertEqual(self.relay.register("foundation", THREADS[0]),
                         self.document.read_bytes().decode("utf-8"))
        self.change()
        self.now += 3
        self.relay.dispatch()
        self.assertEqual([thread for thread, _ in self.messages], [THREADS[0]])
        self.assertEqual(self.relay.register("bethesda", THREADS[1]),
                         self.document.read_bytes().decode("utf-8"))
        self.now += 3
        self.relay.dispatch()
        self.assertEqual(len(self.messages), 1)
        self.change("A change after both roles register.\n")
        self.now += 2
        self.relay.dispatch()
        self.assertCountEqual([thread for thread, _ in self.messages[1:]], THREADS)

    def test_initial_baseline_and_unchanged_contents_are_suppressed(self):
        self.register_both()
        self.relay.dispatch()
        self.now += 3
        self.relay.dispatch()
        self.change(self.document.read_bytes().decode("utf-8"), replace=True)
        self.now += 3
        self.relay.dispatch()
        self.assertEqual(self.attempts, [])

    def test_idle_dispatch_and_status_do_not_rewrite_state(self):
        self.register_both()
        state_file = self.root / "state" / "state.json"
        os.utime(state_file, (1, 1))
        unchanged_mtime = state_file.stat().st_mtime_ns
        self.relay.dispatch()
        self.relay.status()
        self.assertEqual(state_file.stat().st_mtime_ns, unchanged_mtime)

    def test_change_debounces_and_notifies_exactly_two_recipients(self):
        self.register_both()
        self.change()
        self.now += 1
        self.relay.dispatch()
        self.assertEqual(self.messages, [])
        self.now += 1
        self.relay.dispatch()
        self.assertCountEqual([thread for thread, _ in self.messages], THREADS)
        for _, message in self.messages:
            self.assertIn(str(self.document.resolve()), message)
            self.assertNotIn(self.document.read_bytes().decode("utf-8"), message)
        self.now += 10
        self.relay.dispatch()
        self.assertEqual(len(self.attempts), 2)

    def test_atomic_replacement_burst_restarts_debounce(self):
        self.register_both()
        self.change("First replacement.\n", replace=True)
        self.now += 1
        self.change("Final replacement.\n", replace=True)
        self.now += 1
        self.relay.dispatch()
        self.assertEqual(self.messages, [])
        self.now += 1
        self.relay.dispatch()
        self.assertCountEqual([thread for thread, _ in self.messages], THREADS)

    def test_queue_failure_retries_only_the_failed_recipient(self):
        self.register_both()
        self.failures.add(THREADS[1])
        self.change()
        self.now += 2
        self.relay.dispatch()
        self.assertEqual([thread for thread, _ in self.messages], [THREADS[0]])
        self.failures.clear()
        self.relay.dispatch()
        self.assertEqual(len(self.attempts), 2)
        self.now += 30
        self.relay.dispatch()
        self.assertCountEqual([thread for thread, _ in self.messages], THREADS)
        self.assertEqual([thread for thread, _ in self.attempts].count(THREADS[0]), 1)
        self.assertEqual([thread for thread, _ in self.attempts].count(THREADS[1]), 2)
        self.relay.dispatch()
        self.assertEqual(len(self.attempts), 3)


if __name__ == "__main__":
    unittest.main()
