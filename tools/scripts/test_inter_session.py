"""Exercise the two-session relay without contacting any real session."""
from __future__ import annotations

import importlib.util
import hashlib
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
        for index, role in enumerate(relay.ROLES):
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
        for index, role in enumerate(relay.ROLES):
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
        self.change(role_document(foundation_update="Foundation after migration"))
        self.settle()
        self.assertEqual([thread for thread, _ in self.messages], [THREADS[1], THREADS[1]])

    def test_publish_acknowledges_origin_even_for_shared_changes(self):
        for index, role in enumerate(relay.ROLES):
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
        for index, role in enumerate(relay.ROLES):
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


if __name__ == "__main__":
    unittest.main()
