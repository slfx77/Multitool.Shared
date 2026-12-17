"""Exercise the peer-session relay without contacting any real session."""
from __future__ import annotations

import importlib.util
import hashlib
import json
import os
import sys
import tempfile
import unittest
from contextlib import contextmanager
from pathlib import Path
from unittest.mock import patch

SPEC = importlib.util.spec_from_file_location("inter_session", Path(__file__).with_name("inter_session.py"))
relay = importlib.util.module_from_spec(SPEC)
sys.modules[SPEC.name] = relay
SPEC.loader.exec_module(relay)

THREADS = ("11111111-1111-4111-8111-111111111111", "22222222-2222-4222-8222-222222222222")
PAIR = ("foundation", "bethesda")


def role_document(foundation_row="Foundation owns shared work", bethesda_row="Bethesda owns app work",
                  foundation_update="Foundation is ready", bethesda_update="Bethesda is ready",
                  shared="Use the current canonical handoff"):
    """Represent the actual role table, independent update sections and shared protocol."""
    return ("# Inter-session coordination\n\n"
            "Use this canonical document across checkouts.\n\n"
            "| Role | Ownership |\n| --- | --- |\n"
            f"| `foundation` | {foundation_row} |\n"
            f"| `bethesda` | {bethesda_row} |\n\n"
            "## Foundation update — current\n"
            f"{foundation_update}\n"
            "### Foundation detail\nFoundation details remain owned by Foundation.\n\n"
            "## Bethesda update — current\n"
            f"{bethesda_update}\n"
            "### Bethesda detail\nBethesda details remain owned by Bethesda.\n\n"
            f"## Shared protocol\n{shared}\n")


class RelayTests(unittest.TestCase):
    """Two-role behavior, independent of how many roles the committed roster lists."""

    roles = ("foundation", "bethesda")

    def setUp(self):
        roster = patch.object(relay, "ROLES", self.roles)
        roster.start()
        self.addCleanup(roster.stop)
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
            raise relay.QueueDeliveryNotStarted("Simulated queue outage before launch")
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

    def register_structured(self):
        """Baseline both recipients against a small real-shaped coordination document."""
        self.document.write_bytes(role_document().encode("utf-8"))
        self.register_both()
        self.messages.clear()
        self.attempts.clear()

    def settle(self):
        """Advance the injected clock to the debounce boundary without sleeping."""
        self.now += 2
        self.relay.dispatch()

    def test_exact_roles_and_registration_validation(self):
        self.assertEqual(relay.load_roles(relay.ROLE_FILE), ("foundation", "bethesda", "documents", "mobile", "neversoft",
                                                              "foundation-aux", "feedback"))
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
        self.relay.acknowledge(THREADS[0], hashlib.sha256(self.document.read_bytes()).hexdigest())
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

    def test_own_publish_preserves_failed_delivery_until_later_peer_delivery(self):
        """An author's acknowledgement suppresses self-notification without claiming queue recovery."""
        self.register_structured()
        self.failures.add(THREADS[0])
        self.change(role_document(bethesda_update="First peer update"))
        self.settle()
        failed = self.relay.status()["recipients"]["foundation"]
        self.assertIn("error", failed)
        self.assertIn("attempted_at", failed)
        self.assertNotIn("delivered_at", failed)

        content = role_document(foundation_update="Author publishes its own work",
                                bethesda_update="First peer update").encode("utf-8")
        expected = hashlib.sha256(self.document.read_bytes()).hexdigest()
        self.relay.publish(THREADS[0], content, expected)
        acknowledged = self.relay.status()["recipients"]["foundation"]
        self.assertEqual(acknowledged["error"], failed["error"])
        self.assertEqual(acknowledged["attempted_at"], failed["attempted_at"])
        self.assertEqual(acknowledged["document_hash"], hashlib.sha256(content).hexdigest())
        self.assertIn("acknowledged_at", acknowledged)
        self.assertNotIn("delivered_at", acknowledged)
        self.settle()
        self.now += 31
        self.relay.dispatch()
        self.assertEqual([thread for thread, _ in self.attempts].count(THREADS[0]), 1)
        self.assertNotIn(THREADS[0], [thread for thread, _ in self.messages])

        self.failures.clear()
        self.change(role_document(foundation_update="Author publishes its own work",
                                  bethesda_update="Later peer update"))
        self.settle()
        delivered = self.relay.status()["recipients"]["foundation"]
        self.assertEqual([thread for thread, _ in self.attempts].count(THREADS[0]), 2)
        self.assertIn(THREADS[0], [thread for thread, _ in self.messages])
        self.assertNotIn("error", delivered)
        self.assertNotIn("retry_at", delivered)
        self.assertGreater(delivered["delivered_at"], acknowledged["acknowledged_at"])
        self.assertEqual(delivered["document_hash"], hashlib.sha256(self.document.read_bytes()).hexdigest())

    def test_external_registration_preserves_author_identity_and_only_codex_receives_updates(self):
        """Independent file watchers never receive a Codex queue attempt or a delivery receipt."""
        self.relay.register("foundation", THREADS[0])
        self.relay.register("bethesda", THREADS[1], "external")
        external = self.relay.status()["recipients"]["bethesda"]
        self.change()
        self.settle()
        self.assertEqual([thread for thread, _ in self.attempts], [THREADS[0]])
        self.assertEqual(self.relay.status()["recipients"]["bethesda"], external)
        self.assertEqual(self.relay.dispatch(), "external updates pending")
        state_file = self.root / "state" / "state.json"
        os.utime(state_file, (1, 1))
        self.now += 30
        self.relay.dispatch()
        self.assertEqual(state_file.stat().st_mtime_ns, 1000000000)
        self.assertEqual(len(self.attempts), 1)

    def test_old_registrations_without_delivery_mode_still_queue_normally(self):
        """Previously recorded registrations remain Codex recipients without rewriting their identity."""
        self.register_both()
        with self.relay.state() as data:
            for recipient in data["recipients"].values():
                self.assertEqual(recipient.pop("delivery"), "codex")
        self.change()
        self.settle()
        self.assertCountEqual([thread for thread, _ in self.messages], THREADS)

    def test_delivery_change_rejects_invalid_modes_and_unknown_roles_without_state_mutation(self):
        """A transport change requires an existing role and a supported mode, never a new UUID."""
        self.relay.register("foundation", THREADS[0])
        state_file = self.root / "state" / "state.json"
        before = state_file.read_bytes()
        for role, mode in (("bethesda", "external"), ("unknown", "external"), ("foundation", "invalid")):
            with self.subTest(role=role, mode=mode):
                with self.assertRaises(ValueError):
                    self.relay.set_delivery(role, mode)
                self.assertEqual(state_file.read_bytes(), before)
        with self.assertRaises(ValueError):
            self.relay.register("bethesda", THREADS[1], "invalid")
        self.assertEqual(state_file.read_bytes(), before)
        self.assertEqual(self.attempts, [])

    def test_external_mode_clears_failed_queue_retry_without_acknowledging_pending_update(self):
        """A failed Codex lookup is retired when the same author switches to external delivery."""
        self.register_structured()
        self.failures.add(THREADS[1])
        self.change(role_document(foundation_update="Foundation first update"))
        self.settle()
        failed = self.relay.status()["recipients"]["bethesda"]
        self.assertIn("error", failed)
        self.assertIn("retry_at", failed)

        external = self.relay.set_delivery("bethesda", "external")

        self.assertEqual(external["thread"], THREADS[1])
        self.assertEqual(external["hash"], failed["hash"])
        self.assertEqual(external["document_hash"], failed["document_hash"])
        self.assertNotIn("error", external)
        self.assertNotIn("retry_at", external)
        self.assertNotIn("delivered_at", external)
        self.now += 30
        self.assertEqual(self.relay.dispatch(), "external updates pending")
        self.assertEqual(len(self.attempts), 1)

        self.change(role_document(foundation_update="Foundation latest update"))
        self.settle()
        self.failures.clear()
        self.relay.set_delivery("bethesda", "codex")
        self.assertEqual(self.relay.dispatch(), "queued")
        self.assertEqual([thread for thread, _ in self.messages], [THREADS[1]])
        digest = hashlib.sha256(self.document.read_bytes()).hexdigest()
        self.assertIn(digest, self.messages[0][1])
        self.assertEqual(self.relay.status()["recipients"]["bethesda"]["document_hash"], digest)

    def test_external_author_can_publish_shared_updates_without_self_notification(self):
        """External identities remain registered authors and their publications still notify Codex peers."""
        self.register_structured()
        self.relay.set_delivery("bethesda", "external")
        expected = hashlib.sha256(self.document.read_bytes()).hexdigest()
        content = role_document(shared="Protocol updated from Claude Code").encode("utf-8")
        self.relay.publish(THREADS[1], content, expected)
        self.settle()
        self.assertEqual([thread for thread, _ in self.messages], [THREADS[0]])
        external = self.relay.status()["recipients"]["bethesda"]
        self.assertEqual(external["delivery"], "external")
        self.assertIn("acknowledged_at", external)
        self.assertNotIn("delivered_at", external)
        self.relay.set_delivery("bethesda", "codex")
        self.assertEqual(self.relay.dispatch(), "unchanged")
        self.assertEqual(len(self.attempts), 1)

    def test_codex_publication_leaves_external_peer_pending_without_queue_attempt(self):
        """Publishing as Foundation cannot fabricate evidence that an independent watcher read its update."""
        self.register_structured()
        self.relay.set_delivery("bethesda", "external")
        expected = hashlib.sha256(self.document.read_bytes()).hexdigest()
        content = role_document(shared="Protocol updated from Foundation").encode("utf-8")
        self.relay.publish(THREADS[0], content, expected)
        self.settle()
        self.assertEqual(self.attempts, [])
        self.assertEqual(self.relay.dispatch(), "external updates pending")
        self.relay.set_delivery("bethesda", "codex")
        self.assertEqual(self.relay.dispatch(), "queued")
        self.assertEqual([thread for thread, _ in self.messages], [THREADS[1]])

    def test_set_delivery_cli_preserves_registration_and_rejects_missing_role(self):
        """The narrow CLI command changes transport without printing the mailbox or replacing its author."""
        self.relay.register("foundation", THREADS[0])
        before = self.relay.status()["recipients"]["foundation"]
        with patch.object(relay, "DOCUMENT", self.document), patch.object(relay, "STATE_DIR", self.root / "state"), \
                patch.object(relay, "queue_message") as queue, patch.object(sys, "stdout"), \
                patch.object(sys, "stderr"), patch.object(sys, "argv", ["inter_session.py", "set-delivery",
                                                                       "--role", "foundation", "--delivery", "external"]):
            self.assertEqual(relay.main(), 0)
            expected = dict(before, delivery="external")
            self.assertEqual(self.relay.status()["recipients"]["foundation"], expected)
            state_file = self.root / "state" / "state.json"
            unchanged = state_file.read_bytes()
            with patch.object(sys, "argv", ["inter_session.py", "set-delivery",
                                            "--role", "bethesda", "--delivery", "external"]):
                self.assertEqual(relay.main(), 1)
            self.assertEqual(state_file.read_bytes(), unchanged)
            queue.assert_not_called()

    def test_owned_sections_notify_only_the_peer_in_both_directions(self):
        for index, role in enumerate(PAIR):
            with self.subTest(author=role):
                self.register_structured()
                content = role_document(**{f"{role}_update": f"{role} finished another task"})
                content = content.replace(f"{role.title()} details remain owned by {role.title()}.",
                                          "An owned nested heading changed too.")
                self.change(content)
                self.assertEqual(self.messages, [])
                self.settle()
                self.assertEqual([thread for thread, _ in self.messages], [THREADS[1 - index]])
                self.settle()
                self.assertEqual(len(self.attempts), 1)

    def test_owned_table_rows_notify_only_the_peer_in_both_directions(self):
        for index, role in enumerate(PAIR):
            with self.subTest(author=role):
                self.register_structured()
                self.change(role_document(**{f"{role}_row": "Changed ownership and handoff status"}))
                self.settle()
                self.assertEqual([thread for thread, _ in self.messages], [THREADS[1 - index]])

    def test_mixed_owned_edits_restart_debounce_and_notify_both(self):
        self.register_structured()
        self.change(role_document(foundation_update="Foundation finished"), replace=True)
        self.now += 1
        self.change(role_document(foundation_update="Foundation finished", bethesda_update="Bethesda finished"),
                    replace=True)
        self.now += 1
        self.relay.dispatch()
        self.assertEqual(self.messages, [])
        self.now += 1
        self.relay.dispatch()
        self.assertCountEqual([thread for thread, _ in self.messages], THREADS)
        self.settle()
        self.assertEqual(len(self.attempts), 2)

    def test_shared_protocol_after_owned_sections_notifies_both(self):
        self.register_structured()
        self.change(role_document(shared="The common handoff protocol changed"))
        self.settle()
        self.assertCountEqual([thread for thread, _ in self.messages], THREADS)

    def test_failed_peer_retry_survives_followup_updates_from_both_roles(self):
        self.register_structured()
        self.failures.add(THREADS[1])
        self.change(role_document(foundation_update="Foundation first update"))
        self.settle()
        self.assertEqual([thread for thread, _ in self.attempts], [THREADS[1]])
        self.assertEqual(self.messages, [])

        self.now += 1
        self.change(role_document(foundation_update="Foundation second update"))
        self.settle()
        self.assertEqual(len(self.attempts), 1)
        self.change(role_document(foundation_update="Foundation second update", bethesda_update="Bethesda own update"))
        self.settle()
        self.assertEqual([thread for thread, _ in self.messages], [THREADS[0]])
        self.failures.clear()
        self.now += 30
        self.relay.dispatch()
        self.assertCountEqual([thread for thread, _ in self.messages], THREADS)
        self.assertEqual([thread for thread, _ in self.attempts].count(THREADS[0]), 1)
        self.assertEqual([thread for thread, _ in self.attempts].count(THREADS[1]), 2)
        self.settle()
        self.assertEqual(len(self.attempts), 3)

    def test_line_endings_and_blank_lines_do_not_notify(self):
        self.register_structured()
        self.change(role_document().replace("\n", "\r\n"), replace=True)
        self.settle()
        self.assertEqual(self.attempts, [])
        self.change("\n\n" + role_document().replace("\n", "\n\n") + "\n", replace=True)
        self.settle()
        self.assertEqual(self.attempts, [])
        self.change(role_document(shared="A real common change after formatting"))
        self.settle()
        self.assertCountEqual([thread for thread, _ in self.messages], THREADS)

    def test_legacy_matching_hash_migrates_without_notifying_and_mismatch_stays_pending(self):
        self.document.write_bytes(role_document().encode("utf-8"))
        digest = hashlib.sha256(self.document.read_bytes()).hexdigest()
        stale = hashlib.sha256(b"An older unowned canonical document").hexdigest()
        with self.relay.state() as data:
            data.update(recipients={
                "foundation": {"thread": THREADS[0], "hash": digest},
                "bethesda": {"thread": THREADS[1], "hash": stale}},
                observed_hash=digest, observed_at=self.now)
        self.relay.dispatch()
        self.assertEqual(self.attempts, [])
        self.assertIn("routing", self.relay.status()["recipients"]["foundation"])
        self.settle()
        self.assertEqual([thread for thread, _ in self.messages], [THREADS[1]])
        self.assertIn("routing", self.relay.status()["recipients"]["bethesda"])
        self.relay.acknowledge(THREADS[1], digest)
        self.change(role_document(foundation_update="Foundation after migration"))
        self.settle()
        self.assertEqual([thread for thread, _ in self.messages], [THREADS[1], THREADS[1]])

    def test_outstanding_notice_coalesces_updates_until_current_snapshot_is_acknowledged(self):
        """One wake-up covers successive peer releases; a later release after reading wakes again."""
        self.register_structured()
        self.change(role_document(bethesda_update="First release"))
        self.settle()
        first = self.relay.status()["recipients"]["foundation"]["notification"].copy()
        self.assertEqual(first["state"], "queued")
        self.assertIn(first["id"], self.messages[0][1])
        self.assertIn("acknowledge --thread " + THREADS[0], self.messages[0][1])
        for release in ("Second release", "Third release"):
            self.change(role_document(bethesda_update=release))
            self.settle()
            self.assertEqual(self.relay.dispatch(), "updates coalesced")
        self.assertEqual(len(self.attempts), 1)
        self.assertEqual(self.relay.status()["recipients"]["foundation"]["notification"], first)
        before_document = self.document.read_bytes()
        before_peer = self.relay.status()["recipients"]["bethesda"].copy()
        current = hashlib.sha256(before_document).hexdigest()
        self.assertNotEqual(first["document_hash"], current)
        self.assertEqual(self.relay.acknowledge(THREADS[0], current), current)
        after = self.relay.status()["recipients"]
        self.assertEqual(after["foundation"]["notification"]["state"], "acknowledged")
        self.assertEqual(after["foundation"]["document_hash"], current)
        self.assertEqual(after["foundation"]["thread"], THREADS[0])
        self.assertEqual(after["bethesda"], before_peer)
        self.assertEqual(self.document.read_bytes(), before_document)
        self.assertEqual(self.relay.dispatch(), "unchanged")
        self.change(role_document(bethesda_update="A later actual release"))
        self.settle()
        self.assertEqual([thread for thread, _ in self.messages], [THREADS[0], THREADS[0]])
        self.assertNotEqual(self.relay.status()["recipients"]["foundation"]["notification"]["id"], first["id"])

    def test_acknowledge_rejects_stale_snapshot_and_unknown_identity_without_mutation(self):
        """An old notice digest cannot stand in for reading the latest canonical document."""
        self.register_structured()
        old_hash = hashlib.sha256(self.document.read_bytes()).hexdigest()
        self.change(role_document(bethesda_update="New release"))
        self.settle()
        state_file = self.root / "state" / "state.json"
        before_state = state_file.read_bytes()
        before_document = self.document.read_bytes()
        current_hash = hashlib.sha256(before_document).hexdigest()
        for thread, digest in ((THREADS[0], old_hash),
                               ("44444444-4444-4444-8444-444444444444", current_hash)):
            with self.subTest(thread=thread):
                with self.assertRaises(ValueError):
                    self.relay.acknowledge(thread, digest)
                self.assertEqual(state_file.read_bytes(), before_state)
                self.assertEqual(self.document.read_bytes(), before_document)
        self.assertEqual(len(self.attempts), 1)

    def test_acknowledge_rejects_peer_save_during_hashing_without_losing_the_release(self):
        """A raw writer outside the relay lock must not be hidden by a concurrent read receipt."""
        self.register_structured()
        self.change(role_document(bethesda_update="First release"))
        self.settle()
        state_file = self.root / "state" / "state.json"
        before_state = state_file.read_bytes()
        current = hashlib.sha256(self.document.read_bytes()).hexdigest()
        peer_content = role_document(bethesda_update="Concurrent later release").encode("utf-8")
        original_hashes = relay.notification_hashes

        def save_peer_during_hashing(content):
            """Return real semantic hashes while simulating an uncoordinated peer save."""
            result = original_hashes(content)
            self.document.write_bytes(peer_content)
            return result

        with patch.object(relay, "notification_hashes", side_effect=save_peer_during_hashing):
            with self.assertRaisesRegex(ValueError, "reread"):
                self.relay.acknowledge(THREADS[0], current)
        self.assertEqual(state_file.read_bytes(), before_state)
        self.assertEqual(self.document.read_bytes(), peer_content)
        self.relay.acknowledge(THREADS[0], hashlib.sha256(peer_content).hexdigest())
        self.change(role_document(bethesda_update="Another release after the read"))
        self.settle()
        self.assertEqual([thread for thread, _ in self.messages], [THREADS[0], THREADS[0]])

    def test_author_publish_acknowledges_outstanding_notice_without_self_notification(self):
        """An owning publication is also a current read, allowing later peer releases through."""
        self.register_structured()
        self.change(role_document(bethesda_update="Peer release"))
        self.settle()
        digest = hashlib.sha256(self.document.read_bytes()).hexdigest()
        content = role_document(foundation_update="Author read and updated",
                                bethesda_update="Peer release").encode("utf-8")
        self.relay.publish(THREADS[0], content, digest)
        self.assertEqual(self.relay.status()["recipients"]["foundation"]["notification"]["state"],
                         "acknowledged")
        self.settle()
        self.assertEqual([thread for thread, _ in self.messages], [THREADS[0], THREADS[1]])
        self.change(role_document(foundation_update="Author read and updated", bethesda_update="Next peer release"))
        self.settle()
        self.assertEqual([thread for thread, _ in self.messages].count(THREADS[0]), 2)

    def test_uncertain_acceptance_coalesces_without_retry_and_can_be_explicitly_reconciled(self):
        """A possibly accepted command is never automatically repeated, even after later edits."""
        self.register_structured()
        accepted_queue = self.queue

        def accept_then_timeout(thread, message):
            """Simulate the transport accepting a message before losing its reply."""
            accepted_queue(thread, message)
            raise relay.QueueDeliveryUncertain("Reply lost after possible acceptance")

        self.relay.queue = accept_then_timeout
        self.change(role_document(bethesda_update="First peer release"))
        self.settle()
        failed = self.relay.status()["recipients"]["foundation"]
        notification = failed["notification"].copy()
        self.assertEqual(notification["state"], "uncertain")
        self.assertNotIn("retry_at", failed)
        self.assertNotIn("delivered_at", failed)
        self.now += 300
        self.change(role_document(bethesda_update="Latest peer release"))
        self.settle()
        self.assertEqual(self.relay.dispatch(), "delivery uncertain")
        self.assertEqual(len(self.attempts), 1)
        self.assertEqual(self.relay.status()["recipients"]["foundation"]["notification"], notification)
        state_file = self.root / "state" / "state.json"
        before_retry = state_file.read_bytes()
        with self.assertRaises(ValueError):
            self.relay.retry_delivery(THREADS[0], "an-older-notification")
        self.assertEqual(state_file.read_bytes(), before_retry)
        self.relay.retry_delivery(THREADS[0], notification["id"])
        self.assertEqual(len(self.attempts), 1)
        self.relay.queue = accepted_queue
        self.assertEqual(self.relay.dispatch(), "queued")
        self.assertEqual(len(self.attempts), 2)
        self.assertIn(hashlib.sha256(self.document.read_bytes()).hexdigest(), self.messages[-1][1])
        self.assertNotIn("error", self.relay.status()["recipients"]["foundation"])

    def test_unknown_transport_error_is_uncertain_and_acknowledgement_preserves_diagnostics(self):
        """Only proven non-launch failures retry; a current read resolves uncertain delivery safely."""
        self.register_structured()

        def unknown_failure(thread, message):
            """Expose an unexpected callback failure without asserting whether acceptance occurred."""
            self.attempts.append((thread, message))
            raise RuntimeError("Unexpected transport failure")

        self.relay.queue = unknown_failure
        self.change(role_document(bethesda_update="Peer release"))
        self.settle()
        failed = self.relay.status()["recipients"]["foundation"]
        self.assertEqual(failed["notification"]["state"], "uncertain")
        self.relay.set_delivery("foundation", "external")
        self.assertEqual(self.relay.status()["recipients"]["foundation"]["error"], failed["error"])
        self.relay.acknowledge(THREADS[0], hashlib.sha256(self.document.read_bytes()).hexdigest())
        resolved = self.relay.status()["recipients"]["foundation"]
        self.assertEqual(resolved["notification"]["state"], "acknowledged")
        self.assertEqual(resolved["error"], failed["error"])
        self.assertEqual(resolved["attempted_at"], failed["attempted_at"])
        self.assertEqual(resolved["delivery"], "external")
        self.assertEqual(resolved["thread"], THREADS[0])
        self.relay.set_delivery("foundation", "codex")
        self.assertEqual(self.relay.dispatch(), "unchanged")
        self.assertEqual(len(self.attempts), 1)

    def test_uncertain_result_is_not_hidden_by_another_recipients_success(self):
        """A later successful recipient must not mask a possibly accepted earlier send."""
        self.register_structured()

        def uncertain_for_foundation(thread, message):
            """Let the second recipient succeed after the first loses its acceptance reply."""
            self.queue(thread, message)
            if thread == THREADS[0]:
                raise relay.QueueDeliveryUncertain("Acceptance reply unavailable")

        self.relay.queue = uncertain_for_foundation
        self.change(role_document(shared="Shared release for both recipients"))
        self.settle()
        state = self.relay.status()
        self.assertEqual(state["last_check"]["result"], "delivery uncertain")
        self.assertEqual(state["recipients"]["foundation"]["notification"]["state"], "uncertain")
        self.assertEqual(state["recipients"]["bethesda"]["notification"]["state"], "queued")
        self.assertCountEqual([thread for thread, _ in self.attempts], THREADS)

    def test_crash_after_persisted_intent_does_not_repeat_on_reopen(self):
        """A process interruption cannot erase intent saved before a possibly accepted command."""
        self.register_structured()
        state_file = self.root / "state" / "state.json"

        def interrupt_after_acceptance(thread, message):
            """Inspect the real on-disk intent before simulating a process interruption."""
            state = json.loads(state_file.read_text("utf-8"))
            intent = state["recipients"]["foundation"]["notification"]
            self.assertEqual(intent["state"], "attempting")
            self.assertIn(intent["id"], message)
            self.queue(thread, message)
            raise SystemExit("Simulated watcher interruption")

        self.relay.queue = interrupt_after_acceptance
        self.change(role_document(bethesda_update="Peer release"))
        with self.assertRaises(SystemExit):
            self.settle()
        self.relay = relay.Relay(self.document, self.root / "state", self.queue,
                                 clock=lambda: self.now, debounce=2.0)
        self.now += 300
        self.assertEqual(self.relay.dispatch(), "delivery uncertain")
        self.assertEqual(len(self.attempts), 1)
        intent = self.relay.status()["recipients"]["foundation"]["notification"]
        self.assertEqual(intent["state"], "attempting")
        self.relay.acknowledge(THREADS[0], hashlib.sha256(self.document.read_bytes()).hexdigest())
        self.assertEqual(self.relay.dispatch(), "unchanged")

    def test_retry_requires_same_identity_and_uncertain_intent_without_mutation(self):
        """An old intent or another recipient cannot release a healthy outstanding wake-up."""
        self.register_structured()
        self.change(role_document(bethesda_update="Peer release"))
        self.settle()
        notification = self.relay.status()["recipients"]["foundation"]["notification"]
        state_file = self.root / "state" / "state.json"
        before = state_file.read_bytes()
        for thread, identity in ((THREADS[0], notification["id"]), (THREADS[0], "old-id"),
                                 (THREADS[1], notification["id"]),
                                 ("44444444-4444-4444-8444-444444444444", notification["id"])):
            with self.subTest(thread=thread, identity=identity):
                with self.assertRaises(ValueError):
                    self.relay.retry_delivery(thread, identity)
                self.assertEqual(state_file.read_bytes(), before)
        self.assertEqual(len(self.attempts), 1)

    def test_acknowledge_and_retry_cli_use_only_registered_temporary_state(self):
        """Both new commands require identity and operate without invoking the transport."""
        self.register_structured()
        with self.relay.state() as data:
            data["recipients"]["foundation"]["notification"] = {"id": "uncertain-fixture", "state": "uncertain"}
        digest = hashlib.sha256(self.document.read_bytes()).hexdigest()
        with patch.object(relay, "DOCUMENT", self.document), patch.object(relay, "STATE_DIR", self.root / "state"), \
                patch.object(relay, "queue_message") as queue, patch.object(sys, "stdout"), \
                patch.object(sys, "stderr"), patch.object(sys, "argv", ["inter_session.py", "retry-delivery",
                    "--thread", THREADS[0], "--notification-id", "uncertain-fixture"]):
            self.assertEqual(relay.main(), 0)
            with patch.object(sys, "argv", ["inter_session.py", "acknowledge", "--thread", THREADS[0],
                                            "--expected-sha256", digest]):
                self.assertEqual(relay.main(), 0)
            self.assertEqual(self.relay.status()["recipients"]["foundation"]["notification"]["state"],
                             "acknowledged")
            queue.assert_not_called()

    def test_publish_acknowledges_origin_even_for_shared_changes(self):
        for index, role in enumerate(PAIR):
            with self.subTest(author=role):
                self.register_structured()
                expected_hash = hashlib.sha256(self.document.read_bytes()).hexdigest()
                content = role_document(shared=f"Common protocol updated by {role}").encode("utf-8")

                published = self.relay.publish(THREADS[index], content, expected_hash)

                self.assertEqual(published, hashlib.sha256(content).hexdigest())
                self.assertEqual(self.document.read_bytes(), content)
                self.assertEqual(self.attempts, [])
                self.relay.dispatch()
                self.assertEqual(self.messages, [])
                self.settle()
                self.assertEqual([thread for thread, _ in self.messages], [THREADS[1 - index]])
                self.settle()
                self.assertEqual(len(self.attempts), 1)

    def test_publish_conflict_preserves_document_and_state_including_raw_byte_identity(self):
        self.register_structured()
        stale_hash = hashlib.sha256(self.document.read_bytes()).hexdigest()
        self.change(role_document().replace("\n", "\r\n"), replace=True)
        before_document = self.document.read_bytes()
        state_file = self.root / "state" / "state.json"
        before_state = state_file.read_bytes()
        with self.assertRaises(ValueError):
            self.relay.publish(THREADS[0], role_document(shared="Stale overwrite").encode("utf-8"), stale_hash)
        self.assertEqual(self.document.read_bytes(), before_document)
        self.assertEqual(state_file.read_bytes(), before_state)
        self.assertEqual(self.attempts, [])

    def test_publish_rejects_partial_handoffs_without_writing_document_state_or_temporary(self):
        """A valid author and hash cannot authorize an accidentally truncated coordination draft."""
        complete = role_document()
        foundation_start = complete.index("## Foundation update")
        bethesda_start = complete.index("## Bethesda update")
        shared_start = complete.index("## Shared protocol")
        drafts = {
            "peer section only": complete[bethesda_start:shared_start],
            "missing peer update": complete[:bethesda_start] + complete[shared_start:],
            "missing own update": complete[:foundation_start] + complete[bethesda_start:],
            "empty peer update": complete[:bethesda_start] + "## Bethesda update — next\n\n" + complete[shared_start:],
            "missing ownership row": complete.replace("| `bethesda` | Bethesda owns app work |\n", ""),
            "empty ownership row": complete.replace("Bethesda owns app work", ""),
            "missing preamble": complete.replace("Use this canonical document across checkouts.\n", ""),
            "missing title": complete.replace("# Inter-session coordination\n", ""),
            "missing common protocol": complete[:shared_start],
            "empty common protocol": complete[:shared_start] + "## Shared protocol\n",
            "duplicate role section": complete + "\n## Bethesda update — duplicate\nExtra update.\n",
            "duplicate ownership row": complete + "\n| `foundation` | Duplicate ownership |\n",
        }
        for label, draft in drafts.items():
            for thread in THREADS:
                with self.subTest(draft=label, author=thread):
                    self.register_structured()
                    before_document = self.document.read_bytes()
                    state_file = self.root / "state" / "state.json"
                    before_state = state_file.read_bytes()
                    digest = hashlib.sha256(before_document).hexdigest()
                    with patch.object(relay.tempfile, "NamedTemporaryFile") as temporary:
                        with self.assertRaisesRegex(ValueError, "complete canonical handoff|duplicate"):
                            self.relay.publish(thread, draft.encode("utf-8"), digest)
                        temporary.assert_not_called()
                    self.assertEqual(self.document.read_bytes(), before_document)
                    self.assertEqual(state_file.read_bytes(), before_state)
                    self.assertEqual(self.attempts, [])
                    self.assertEqual(list(self.root.glob(self.document.name + ".*.tmp")), [])

    def test_publish_accepts_complete_reworded_handoff_in_both_directions(self):
        """Completeness permits refreshed dates, shared wording, peer content and new common sections."""
        for index, role in enumerate(PAIR):
            with self.subTest(author=role):
                self.register_structured()
                expected_hash = hashlib.sha256(self.document.read_bytes()).hexdigest()
                content = role_document(
                    foundation_row="Current shared checkpoint", bethesda_row="Current application checkpoint",
                    foundation_update="Updated shared work", bethesda_update="Updated application work",
                    shared="An agreed revised protocol")
                content = content.replace("update — current", "update — tomorrow")
                content = content.replace("Use this canonical document across checkouts.", "Read this current handoff.")
                content += "\n## Additional shared context\nNew shared information.\n"
                encoded = content.replace("\n", "\r\n").encode("utf-8-sig")

                published = self.relay.publish(THREADS[index], encoded, expected_hash)

                self.assertEqual(published, hashlib.sha256(encoded).hexdigest())
                self.assertEqual(self.document.read_bytes(), encoded)
                self.assertEqual(self.attempts, [])
                self.settle()
                self.assertEqual([thread for thread, _ in self.messages], [THREADS[1 - index]])

    def test_publish_requires_registered_thread_without_mutating_document_or_state(self):
        self.register_structured()
        before_document = self.document.read_bytes()
        state_file = self.root / "state" / "state.json"
        before_state = state_file.read_bytes()
        digest = hashlib.sha256(before_document).hexdigest()
        with self.assertRaises(ValueError):
            self.relay.publish("33333333-3333-4333-8333-333333333333", b"Unregistered change\n", digest)
        self.assertEqual(self.document.read_bytes(), before_document)
        self.assertEqual(state_file.read_bytes(), before_state)
        self.assertEqual(self.attempts, [])

    def test_publish_preserves_peer_save_during_temporary_write_and_cleans_temporary(self):
        self.register_structured()
        expected_hash = hashlib.sha256(self.document.read_bytes()).hexdigest()
        state_file = self.root / "state" / "state.json"
        before_state = state_file.read_bytes()
        peer_content = role_document(bethesda_update="Peer saved while publication was being prepared").encode("utf-8")
        author_content = role_document(foundation_update="Author's now-conflicting update").encode("utf-8")
        original_temporary = relay.tempfile.NamedTemporaryFile
        temporary_paths = []

        @contextmanager
        def save_peer_after_temporary_close(*args, **kwargs):
            """Insert a raw peer save after the real temporary content has been written and closed."""
            with original_temporary(*args, **kwargs) as output:
                temporary_paths.append(Path(output.name))
                yield output
            self.document.write_bytes(peer_content)

        with patch.object(relay.tempfile, "NamedTemporaryFile", save_peer_after_temporary_close):
            with self.assertRaises(ValueError):
                self.relay.publish(THREADS[0], author_content, expected_hash)

        self.assertEqual(self.document.read_bytes(), peer_content)
        self.assertEqual(state_file.read_bytes(), before_state)
        self.assertEqual(len(temporary_paths), 1)
        self.assertFalse(temporary_paths[0].exists())
        self.assertEqual(list(self.root.glob(self.document.name + ".*.tmp")), [])
        self.assertEqual(self.attempts, [])


THREE_THREADS = THREADS + ("33333333-3333-4333-8333-333333333333",)
DOCUMENTS_ROW = "| `documents` | Documents owns its application work |\n"


def three_role_document(documents_row="Documents owns its application work",
                        documents_update="Documents is ready", **kwargs):
    """Add a third role's ownership row and update section to the two-role document."""
    content = role_document(**kwargs)
    content = content.replace("| `bethesda` |", f"| `documents` | {documents_row} |\n| `bethesda` |", 1)
    return content.replace("## Shared protocol",
                           f"## Documents update — current\n{documents_update}\n\n## Shared protocol", 1)


class ExecutableDiscoveryTests(unittest.TestCase):
    """Resolve fake installations on each attempt without starting a process or reading user installations."""

    def setUp(self):
        """Isolate installation discovery from the real home, app data, PATH and platform."""
        temporary = tempfile.TemporaryDirectory()
        self.addCleanup(temporary.cleanup)
        self.root = Path(temporary.name)
        self.home = self.root / "home"
        self.appdata = self.root / "local-app-data"
        self.home.mkdir()
        self.appdata.mkdir()
        for mocked in (patch.object(relay.sys, "platform", "win32"),
                       patch.object(relay.Path, "home", return_value=self.home),
                       patch.dict(relay.os.environ, {"LOCALAPPDATA": str(self.appdata)})):
            mocked.start()
            self.addCleanup(mocked.stop)
        which = patch.object(relay.shutil, "which", return_value=None)
        self.which = which.start()
        self.addCleanup(which.stop)

    def fake_executable(self, relative, stamp):
        """Write an inert fixture file and set a reproducible installation timestamp."""
        path = self.root / relative
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(b"This is a test fixture, never an executable.")
        os.utime(path, ns=(stamp * 1_000_000_000, stamp * 1_000_000_000))
        return path

    def candidates(self):
        """Materialize only discovered path names so either Path or string yields are accepted."""
        return [Path(value) for value in relay.codex_executables()]

    def test_path_is_first_and_is_resolved_again_on_each_discovery(self):
        """A PATH installation wins even when an editor fallback is newer; no executable is cached."""
        first = self.fake_executable("path-first/codex.exe", 1)
        second = self.fake_executable("path-second/codex.exe", 2)
        extension = self.fake_executable("home/.vscode/extensions/openai.chatgpt-99/bin/windows-x86_64/codex.exe", 99)
        self.which.side_effect = [str(first), str(second)]
        self.assertEqual(self.candidates(), [first, extension])
        self.assertEqual(self.candidates(), [second, extension])
        self.assertEqual(self.which.call_count, 2)
        self.which.assert_called_with("codex")

    def test_known_families_sort_by_timestamp_with_deterministic_ties(self):
        """Editor and desktop installations include only the expected executable paths, newest first per family."""
        older = self.fake_executable("home/.vscode/extensions/openai.chatgpt-9/bin/windows-x86_64/codex.exe", 1)
        tied_b = self.fake_executable("home/.vscode/extensions/openai.chatgpt-b/bin/windows-x86_64/codex.exe", 9)
        tied_a = self.fake_executable("home/.vscode/extensions/openai.chatgpt-a/bin/windows-x86_64/codex.exe", 9)
        insider = self.fake_executable("home/.vscode-insiders/extensions/openai.chatgpt-3/bin/windows-x86_64/codex.exe", 4)
        package_old = self.fake_executable("local-app-data/OpenAI/Codex/bin/old/codex.exe", 3)
        package_new = self.fake_executable("local-app-data/OpenAI/Codex/bin/new/codex.exe", 99)
        self.fake_executable("home/.vscode/extensions/other.extension/bin/windows-x86_64/codex.exe", 100)
        self.fake_executable("home/.vscode/extensions/openai.chatgpt-other/bin/linux-x86_64/codex", 100)
        found = self.candidates()
        self.assertEqual(set(found), {older, tied_b, tied_a, insider, package_old, package_new})
        editor = [path for path in found if ".vscode" in path.parts]
        self.assertEqual(editor, [tied_a, tied_b, older])
        self.assertEqual(found[-2:], [package_new, package_old])

    def test_windows_discovery_deduplicates_path_case_insensitively(self):
        """An editor executable found through differently cased PATH spelling is attempted only once."""
        extension = self.fake_executable("home/.vscode/extensions/openai.chatgpt-1/bin/windows-x86_64/codex.exe", 1)
        self.which.return_value = str(extension).upper()
        found = [str(path).casefold() for path in self.candidates()]
        self.assertEqual(found, [str(extension).casefold()])

    def test_non_windows_discovery_uses_path_without_windows_fallbacks(self):
        """Windows installation scanning is not applied to portable relay hosts."""
        self.fake_executable("home/.vscode/extensions/openai.chatgpt-1/bin/windows-x86_64/codex.exe", 1)
        executable = self.fake_executable("path/codex", 1)
        self.which.return_value = str(executable)
        with patch.object(relay.sys, "platform", "linux"):
            self.assertEqual(self.candidates(), [executable])
            self.which.return_value = None
            self.assertEqual(self.candidates(), [])


class QueueMessageTests(unittest.TestCase):
    """Launch fallback is isolated from actual queue delivery by mocking subprocess.run."""

    def test_launch_os_errors_try_next_candidate_without_shell_expansion(self):
        """Missing, denied and invalid binaries fall through while argument boundaries remain literal."""
        message = 'A message with "quotes", spaces, & symbols.'
        for failure in (FileNotFoundError("removed"), PermissionError("denied"), OSError(193, "invalid binary")):
            with self.subTest(failure=type(failure).__name__):
                result = relay.subprocess.CompletedProcess([], 0, stdout="queued", stderr="")
                with patch.object(relay, "codex_executables", return_value=iter(["old.exe", "new.exe"])), \
                        patch.object(relay.subprocess, "run", side_effect=[failure, result]) as run:
                    relay.queue_message(THREADS[0], message)
                self.assertEqual(run.call_count, 2)
                for call, executable in zip(run.call_args_list, ("old.exe", "new.exe")):
                    self.assertEqual([str(value) for value in call.args[0]],
                                     [executable, "queue", "--thread", THREADS[0], "--message", message])
                    self.assertIs(call.kwargs.get("shell", False), False)
                    self.assertEqual(call.kwargs["timeout"], 20)
                    self.assertEqual(call.kwargs["cwd"], relay.ROOT)

    def test_nonzero_exit_is_not_retried_with_another_binary(self):
        """A launched command's failure is surfaced once rather than risking duplicate delivery."""
        result = relay.subprocess.CompletedProcess([], 7, stdout="", stderr="session not available")
        with patch.object(relay, "codex_executables", return_value=iter(["first.exe", "second.exe"])), \
                patch.object(relay.subprocess, "run", return_value=result) as run:
            with self.assertRaisesRegex(relay.QueueDeliveryUncertain, "session not available"):
                relay.queue_message(THREADS[0], "message")
        self.assertEqual(run.call_count, 1)

    def test_timeout_is_not_retried_with_another_binary(self):
        """An uncertain timed-out delivery remains one attempt, without launching a fallback."""
        with patch.object(relay, "codex_executables", return_value=iter(["first.exe", "second.exe"])), \
                patch.object(relay.subprocess, "run", side_effect=relay.subprocess.TimeoutExpired("codex", 20)) as run:
            with self.assertRaises(relay.QueueDeliveryUncertain) as raised:
                relay.queue_message(THREADS[0], "message")
            self.assertIsInstance(raised.exception.__cause__, relay.subprocess.TimeoutExpired)
        self.assertEqual(run.call_count, 1)

    def test_discovery_or_launch_exhaustion_reports_codex_without_live_execution(self):
        """No candidate and all-unlaunchable candidates both produce actionable failures."""
        for candidates in ([], ["first.exe", "second.exe"]):
            with self.subTest(candidates=candidates), \
                    patch.object(relay, "codex_executables", return_value=iter(candidates)), \
                    patch.object(relay.subprocess, "run", side_effect=FileNotFoundError("removed")) as run:
                with self.assertRaises(relay.QueueDeliveryNotStarted) as raised:
                    relay.queue_message(THREADS[0], "message")
                self.assertIn("codex", str(raised.exception).lower())
                self.assertEqual(run.call_count, len(candidates))


class RosterTests(unittest.TestCase):
    def test_invalid_rosters_are_rejected(self):
        with tempfile.TemporaryDirectory() as folder:
            path = Path(folder) / "roles.json"
            for label, text in {
                "empty": '{"roles": []}', "not a list": '{"roles": "foundation"}',
                "not an object": '["foundation"]', "uppercase": '{"roles": ["Foundation"]}',
                "too short": '{"roles": ["a"]}', "space": '{"roles": ["peer role"]}',
                "leading digit": '{"roles": ["1role"]}', "duplicate": '{"roles": ["foundation", "foundation"]}',
            }.items():
                with self.subTest(roster=label):
                    path.write_text(text, encoding="utf-8")
                    with self.assertRaises(ValueError):
                        relay.load_roles(path)
            path.write_text('{"roles": ["foundation", "corpus-tool"]}', encoding="utf-8")
            self.assertEqual(relay.load_roles(path), ("foundation", "corpus-tool"))

    def test_adding_a_role_keeps_existing_notification_hashes(self):
        """Existing receipts stay valid: a new role's text reaches the original roles either way."""
        for content in (role_document(), three_role_document()):
            encoded = content.encode("utf-8")
            with patch.object(relay, "ROLES", ("foundation", "bethesda")):
                before = relay.notification_hashes(encoded)
            with patch.object(relay, "ROLES", ("foundation", "bethesda", "documents")):
                after = relay.notification_hashes(encoded)
            self.assertEqual(before, {role: after[role] for role in before})

    def test_longer_role_is_not_shadowed_by_its_prefix(self):
        content = ("# Coordination\n\n| Role | Ownership |\n| --- | --- |\n"
                   "| `doc` | Short role |\n| `docs` | Long role |\n\n"
                   "## Doc update\nShort.\n\n## Docs update\nLong.\n").encode("utf-8")
        with patch.object(relay, "ROLES", ("doc", "docs")):
            sections, rows, _ = relay.publication_structure(content)
        self.assertIn("role:doc", sections)
        self.assertIn("role:docs", sections)
        self.assertEqual(rows, {"doc": True, "docs": True})


class ThreeRoleRelayTests(RelayTests):
    """Run every two-role case with a third rostered role present, then exercise that role."""

    roles = ("foundation", "bethesda", "documents")

    def test_exact_roles_and_registration_validation(self):
        self.assertEqual(relay.ROLES, self.roles)
        self.relay.register("foundation", THREADS[0])
        with self.assertRaises(ValueError):
            self.relay.register("documents", THREADS[0])
        with self.assertRaises(ValueError):
            self.relay.register("unexpected", THREE_THREADS[2])
        self.assertEqual(list(self.relay.status()["recipients"]), ["foundation"])

    def register_three(self, content):
        self.document.write_bytes(content.encode("utf-8"))
        for role, thread in zip(self.roles, THREE_THREADS):
            self.relay.register(role, thread)
        self.messages.clear()
        self.attempts.clear()

    def test_owned_text_notifies_every_other_role(self):
        for index, role in enumerate(self.roles):
            expected = [thread for other, thread in enumerate(THREE_THREADS) if other != index]
            with self.subTest(author=role, part="update"):
                self.register_three(three_role_document())
                self.change(three_role_document(**{f"{role}_update": f"{role} finished another task"}))
                self.settle()
                self.assertCountEqual([thread for thread, _ in self.messages], expected)
            with self.subTest(author=role, part="row"):
                self.register_three(three_role_document())
                self.change(three_role_document(**{f"{role}_row": "Changed ownership"}))
                self.settle()
                self.assertCountEqual([thread for thread, _ in self.messages], expected)

    def test_shared_text_notifies_all_three_roles(self):
        self.register_three(three_role_document())
        self.change(three_role_document(shared="A common protocol change"))
        self.settle()
        self.assertCountEqual([thread for thread, _ in self.messages], THREE_THREADS)

    def test_new_role_joins_by_publishing_without_blocking_existing_roles(self):
        self.register_three(role_document())
        digest = hashlib.sha256(self.document.read_bytes()).hexdigest()
        common = "Foundation updates before the new role joins"
        shared_only = role_document(shared=common).encode("utf-8")
        digest = self.relay.publish(THREADS[0], shared_only, digest)
        for label, draft in {
            "empty update": three_role_document(documents_update="", shared=common),
            "empty row": three_role_document(documents_row="", shared=common),
        }.items():
            with self.subTest(draft=label):
                with self.assertRaisesRegex(ValueError, "complete canonical handoff"):
                    self.relay.publish(THREE_THREADS[2], draft.encode("utf-8"), digest)
        joined = three_role_document(shared=common).encode("utf-8")
        self.assertEqual(self.relay.publish(THREE_THREADS[2], joined, digest), hashlib.sha256(joined).hexdigest())
        digest = hashlib.sha256(joined).hexdigest()
        for label, draft in {
            "missing new update": role_document(shared="Later common text").replace(
                "| `bethesda` |", DOCUMENTS_ROW + "| `bethesda` |", 1),
            "missing new row": three_role_document(shared="Later common text").replace(DOCUMENTS_ROW, ""),
        }.items():
            with self.subTest(draft=label):
                with self.assertRaisesRegex(ValueError, "complete canonical handoff"):
                    self.relay.publish(THREADS[0], draft.encode("utf-8"), digest)
        self.assertEqual(self.document.read_bytes(), joined)

    def test_removed_role_in_local_state_is_rejected_without_mutation(self):
        self.register_three(three_role_document())
        state_file = self.root / "state" / "state.json"
        before = state_file.read_bytes()
        with patch.object(relay, "ROLES", ("foundation", "bethesda")):
            with self.assertRaisesRegex(ValueError, "unrecognized role"):
                self.relay.status()
            with self.assertRaisesRegex(ValueError, "unrecognized role"):
                self.relay.dispatch()
        self.assertEqual(state_file.read_bytes(), before)
        self.assertEqual(self.attempts, [])


if __name__ == "__main__":
    unittest.main()
