"""Exercise text-only delivery binding with tiny declared fixtures, never real native payloads."""
from __future__ import annotations

import copy
import hashlib
import importlib.util
import io
import json
import os
from pathlib import Path
import sys
import tempfile
import unittest
from unittest.mock import patch


SPEC = importlib.util.spec_from_file_location("native_image_delivery", Path(__file__).with_name("native_image_delivery.py"))
delivery = importlib.util.module_from_spec(SPEC)
sys.modules[SPEC.name] = delivery
SPEC.loader.exec_module(delivery)


def identity(path: str, payload: bytes) -> dict:
    """Describe known fixture bytes independently of the binder's file reader."""
    return {"path": path, "bytes": len(payload), "sha256": hashlib.sha256(payload).hexdigest()}


class NativeImageDeliveryTests(unittest.TestCase):
    """Check immutable inputs, current/historical binding and movable recipient links."""

    def setUp(self):
        self.temporary = tempfile.TemporaryDirectory(prefix="multitool-native-delivery-tests-")
        self.owner = Path(self.temporary.name).resolve()
        self.root = self.owner / "delivery"
        self.root.mkdir()
        self.addCleanup(self.cleanup_owned_fixture)
        self.native = {"win-x64": b"fixture stock Windows native", "linux-x64": b"fixture stock Linux native"}
        self.notice = b"fixture original notice"
        stock = {platform: (delivery.STOCK[platform][0], len(data), hashlib.sha256(data).hexdigest())
                 for platform, data in self.native.items()}
        self.enterContext(patch.object(delivery, "STOCK", stock))
        self.enterContext(patch.object(delivery, "NOTICE", (len(self.notice), hashlib.sha256(self.notice).hexdigest())))
        inputs = []
        for role, families in delivery.SOURCE_FAMILIES.items():
            for family in sorted(families):
                name = f"sources/{family}.zip"
                data = f"fixture {role}: {family}".encode()
                self.write(f"{delivery.MATERIALS}/{name}", data)
                inputs.append(identity(name, data) | {"role": role, "family": family})
        for name in sorted(delivery.REQUIRED_PATHS):
            data = self.notice if name == "notices/Magick.NET/Notice.txt" else f"fixture {name}".encode()
            self.write(f"{delivery.MATERIALS}/{name}", data)
            inputs.append(identity(name, data))
        declarations = [
            {"role": "selected-stock-native", "packageId": delivery.PACKAGE["id"],
             "packageVersion": delivery.PACKAGE["version"], "packageRelativePath": f"runtimes/{platform}/native/{name}",
             "bytes": size, "sha256": sha, "localPath": "C:\\historical-cache\\unused", "recipientAccessPath": False}
            for platform, (name, size, sha) in stock.items()
        ]
        self.original = {"schemaVersion": 1, "inputs": inputs, "retainedCacheProvenanceOnly": declarations,
                         "historicalEvidence": {"unchanged": ["old receipt", {"scope": "bounded"}]},
                         "remaining": ["Linux reconstructed commands remain unverified."],
                         "qualificationRecords": [identity("optional-old-log.txt", b"not required for recovery")]}
        self.manifest = self.root / delivery.MATERIALS / delivery.INVENTORY
        self.save_inventory(self.original)

    def cleanup_owned_fixture(self):
        """Remove only the verified test-owned temporary root and its small generated fixture files."""
        self.assertEqual(self.owner.parent, Path(tempfile.gettempdir()).resolve())
        self.assertTrue(self.owner.name.startswith("multitool-native-delivery-tests-"))
        self.assertFalse(self.owner.is_symlink())
        self.temporary.cleanup()

    def write(self, name: str, data: bytes):
        """Create one named fixture file under the owned delivery directory."""
        target = self.root / name
        self.assertTrue(target.resolve().is_relative_to(self.owner))
        target.parent.mkdir(parents=True, exist_ok=True)
        target.write_bytes(data)

    def save_inventory(self, value: dict):
        self.manifest.write_text(json.dumps(value, indent=2) + "\n", encoding="utf-8")

    def digest(self) -> str:
        return hashlib.sha256(self.manifest.read_bytes()).hexdigest()

    def app(self, name="First", platform="win-x64") -> list[str]:
        """Stage only tiny fake application/native bytes; nothing is executable or loaded."""
        directory = f"{name}/{platform}"
        executable = f"{directory}/{name}.exe"
        native = f"{directory}/runtimes/{platform}/native/{delivery.STOCK[platform][0]}"
        self.write(executable, f"fixture executable {name}".encode())
        self.write(native, self.native[platform])
        self.write(f"{directory}/notices/Magick.NET/Notice.txt", self.notice)
        return [name, platform, "a" * 40, executable, native]

    def bind(self, *specs: list[str]) -> dict:
        return delivery.bind_delivery(self.root, self.digest(), list(specs))

    def assert_refuses_without_text_writes(self, specs):
        """Validation failure must leave the selected manifest and any sidecars unchanged."""
        before = self.manifest.read_bytes()
        sidecars = {p: p.read_bytes() for p in self.root.rglob(delivery.SIDECAR)}
        with self.assertRaises(delivery.DeliveryError):
            delivery.bind_delivery(self.root, self.digest(), specs)
        self.assertEqual(before, self.manifest.read_bytes())
        self.assertEqual(sidecars, {p: p.read_bytes() for p in self.root.rglob(delivery.SIDECAR)})

    def test_multiple_apps_move_with_one_final_manifest_and_unchanged_inputs(self):
        first, second = self.app(), self.app("Second", "linux-x64")
        before = {p.relative_to(self.root): p.read_bytes() for p in self.root.rglob("*") if p.is_file() and p != self.manifest}
        result = self.bind(first, second)
        self.assertEqual(2, result["applications"])
        self.assertEqual(result, delivery.check_delivery(self.root, result["inventorySha256"]))
        for name, data in before.items():
            self.assertEqual(data, (self.root / name).read_bytes())
        for sidecar in self.root.rglob(delivery.SIDECAR):
            text = sidecar.read_text()
            self.assertIn(result["inventorySha256"], text)
            self.assertIn("../../native-image-source/inventory-provenance.json", text)
            self.assertNotIn(str(self.owner), text)
        inventory = json.loads(self.manifest.read_bytes())
        for key, value in self.original.items():
            self.assertEqual(value, inventory[key])
        moved = self.owner / "recipient moved directory"
        self.assertTrue(self.root.resolve().is_relative_to(self.owner))
        self.assertTrue(moved.resolve().is_relative_to(self.owner))
        self.root.rename(moved)
        self.assertEqual(result, delivery.check_delivery(moved, result["inventorySha256"]))

    def test_missing_and_mismatched_material_refuse_before_writes(self):
        spec = self.app()
        target = self.root / delivery.MATERIALS / "sources/lqr.zip"
        original = target.read_bytes()
        target.unlink()
        self.assert_refuses_without_text_writes([spec])
        target.write_bytes(original + b"changed")
        self.assert_refuses_without_text_writes([spec])

    def test_missing_required_entry_is_not_hidden_by_extra_input(self):
        spec = self.app()
        bad = copy.deepcopy(self.original)
        bad["inputs"] = [row for row in bad["inputs"] if row["path"] != "receiver-windows-x64.md"]
        self.write(f"{delivery.MATERIALS}/unrelated.txt", b"extra")
        bad["inputs"].append(identity("unrelated.txt", b"extra"))
        self.save_inventory(bad)
        self.assert_refuses_without_text_writes([spec])

    def test_absolute_and_escaping_material_paths_are_rejected(self):
        spec = self.app()
        for path in ("C:/cache/input.zip", "/tmp/input.zip", "../input.zip", "sources/../../input.zip",
                     "https://host/input.zip", "sources\\input.zip", "sources//input.zip", "sources/./input.zip"):
            with self.subTest(path=path):
                bad = copy.deepcopy(self.original)
                bad["inputs"][0]["path"] = path
                self.save_inventory(bad)
                self.assert_refuses_without_text_writes([spec])

    def test_application_path_escape_and_duplicate_selection_refuse(self):
        spec = self.app()
        for native in ("../outside.dll", str(self.owner / "outside.dll"), "Other/win-x64/Magick.Native-Q16-x64.dll"):
            with self.subTest(native=native):
                bad = spec.copy()
                bad[4] = native
                self.assert_refuses_without_text_writes([bad])
        self.assert_refuses_without_text_writes([spec, spec])

    def test_diagnostic_native_and_changed_application_notice_refuse(self):
        spec = self.app()
        self.write(spec[4], b"diagnostic initializer receiver")
        self.assert_refuses_without_text_writes([spec])
        self.write(spec[4], self.native["win-x64"])
        self.write("First/win-x64/notices/Magick.NET/Notice.txt", b"shortened notice")
        self.assert_refuses_without_text_writes([spec])

    def test_manifest_cannot_redeclare_diagnostic_binary_as_stock(self):
        spec = self.app()
        bad = copy.deepcopy(self.original)
        bad["retainedCacheProvenanceOnly"][0]["sha256"] = "0" * 64
        self.save_inventory(bad)
        self.assert_refuses_without_text_writes([spec])

    def test_stale_sidecar_or_changed_manifest_fails_observational_check(self):
        self.bind(self.app())
        sidecar = self.root / "First/win-x64" / delivery.SIDECAR
        good = sidecar.read_bytes()
        sidecar.write_bytes(good.replace(b"Inventory SHA-256:", b"Stale inventory SHA-256:"))
        with self.assertRaisesRegex(delivery.DeliveryError, "stale"):
            delivery.check_delivery(self.root)
        sidecar.write_bytes(good)
        changed = json.loads(self.manifest.read_bytes())
        changed["historicalEvidence"]["newNote"] = "retained provenance update"
        self.save_inventory(changed)
        with self.assertRaisesRegex(delivery.DeliveryError, "stale"):
            delivery.check_delivery(self.root)

    def test_rebinding_preserves_history_and_refreshes_every_retained_sidecar(self):
        first, second = self.app(), self.app("Second")
        initial = self.bind(first, second)
        old = json.loads(self.manifest.read_bytes())["deliveryBindings"]
        self.write(first[3], b"changed selected application")
        first[2] = "b" * 40
        result = self.bind(first)
        current = json.loads(self.manifest.read_bytes())
        self.assertEqual([{"inventorySha256": initial["inventorySha256"], "applications": old}], current["deliveryBindingHistory"])
        self.assertEqual(2, result["applications"])
        self.assertEqual(result, delivery.check_delivery(self.root))
        self.assertEqual(result, self.bind(first))

    def test_changed_unselected_application_requires_explicit_new_selection(self):
        first, second = self.app(), self.app("Second")
        self.bind(first, second)
        self.write(second[3], b"unreviewed replacement")
        self.assert_refuses_without_text_writes([first])

    def test_unowned_historical_sidecar_is_not_overwritten(self):
        spec = self.app()
        self.write("First/win-x64/" + delivery.SIDECAR, b"Prior authored release attachment")
        self.assert_refuses_without_text_writes([spec])

    def test_checkout_cache_and_reparse_roots_are_rejected(self):
        spec = self.app()
        (self.owner / ".git").mkdir()
        self.assert_refuses_without_text_writes([spec])
        (self.owner / ".git").rmdir()
        with patch.dict(os.environ, {"NUGET_PACKAGES": str(self.owner)}):
            self.assert_refuses_without_text_writes([spec])
        original = delivery.reparse
        with patch.object(delivery, "reparse", side_effect=lambda p: p == self.root / delivery.MATERIALS or original(p)):
            self.assert_refuses_without_text_writes([spec])

    def test_trusted_manifest_hash_and_duplicate_json_keys_are_required(self):
        spec = self.app()
        before = self.manifest.read_bytes()
        with self.assertRaisesRegex(delivery.DeliveryError, "SHA-256"):
            delivery.bind_delivery(self.root, "0" * 64, [spec])
        self.assertEqual(before, self.manifest.read_bytes())
        self.manifest.write_bytes(b'{"schemaVersion":1,"schemaVersion":1}')
        self.assert_refuses_without_text_writes([spec])

    def test_observed_external_inventory_history_survives_before_and_after_staging(self):
        spec = self.app()
        verify = delivery.verify_materials
        mkstemp = delivery.tempfile.mkstemp
        for phase in ("before-staging", "after-staging"):
            with self.subTest(phase=phase):
                self.save_inventory(self.original)
                external = copy.deepcopy(self.original)
                external["historicalEvidence"]["externalOwnerEntry"] = phase
                staged = []
                def verify_with_edit(root, inventory):
                    """Simulate a provenance edit while the binder is validating its original snapshot."""
                    verify(root, inventory)
                    if phase == "before-staging":
                        self.save_inventory(external)
                def stage_with_edit(*args, **kwargs):
                    """Simulate another provenance edit after both replacement text files were staged."""
                    result = mkstemp(*args, **kwargs)
                    staged.append(result[1])
                    if phase == "after-staging" and len(staged) == 2:
                        self.save_inventory(external)
                    return result
                with patch.object(delivery, "verify_materials", side_effect=verify_with_edit), \
                        patch.object(delivery.tempfile, "mkstemp", side_effect=stage_with_edit), \
                        patch.object(delivery.os, "replace", wraps=os.replace) as replace:
                    with self.assertRaisesRegex(delivery.DeliveryError, "inventory changed"):
                        self.bind(spec)
                    replace.assert_not_called()
                self.assertEqual(external, json.loads(self.manifest.read_bytes()))
                self.assertEqual(0 if phase == "before-staging" else 2, len(staged))
                self.assertEqual([], list(self.root.rglob(delivery.SIDECAR)))
                self.assertEqual([], list(self.root.rglob(".multitool-native-image-*")))

    def test_interrupted_text_publication_is_detectable_and_repairable(self):
        spec = self.app()
        replace = os.replace
        calls = 0
        def fail_after_manifest(source, target):
            """Permit the manifest commit, then simulate one sidecar write failure."""
            nonlocal calls
            calls += 1
            if calls == 2:
                raise OSError("fixture interruption")
            replace(source, target)
        with patch.object(delivery.os, "replace", side_effect=fail_after_manifest):
            with self.assertRaisesRegex(OSError, "fixture interruption"):
                self.bind(spec)
        with self.assertRaises(delivery.DeliveryError):
            delivery.check_delivery(self.root)
        self.assertEqual([], list(self.root.rglob(".multitool-native-image-*")))
        result = self.bind(spec)
        self.assertEqual(result, delivery.check_delivery(self.root))

    def test_cli_bind_and_check_use_the_same_contract(self):
        spec = self.app()
        args = ["native_image_delivery.py", "bind", "--root", str(self.root), "--inventory-sha256", self.digest(), "--application", *spec]
        with patch.object(sys, "argv", args), patch("sys.stdout", new_callable=io.StringIO) as output:
            self.assertEqual(0, delivery.main())
            digest = json.loads(output.getvalue())["inventorySha256"]
        with patch.object(sys, "argv", ["native_image_delivery.py", "check", "--root", str(self.root), "--inventory-sha256", digest]), patch("sys.stdout", new_callable=io.StringIO):
            self.assertEqual(0, delivery.main())


if __name__ == "__main__":
    unittest.main()
