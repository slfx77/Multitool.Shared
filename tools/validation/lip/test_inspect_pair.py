"""Synthetic malformed-input checks for the independent pair decoder; no game files or external tools required."""

from pathlib import Path
import struct
import tempfile
import unittest

from inspect_pair import decode_lip


class PairDecoderTests(unittest.TestCase):
    """Verify exact byte consumption, signed fields and malformed-run rejection."""

    def decode(self, data):
        """Write one owned temporary fixture and ensure decoding never rewrites it."""
        with tempfile.TemporaryDirectory(prefix="multitool-lip-test-") as directory:
            path = Path(directory) / "fixture.lip"
            path.write_bytes(data)
            try:
                return decode_lip(path)
            finally:
                self.assertEqual(data, path.read_bytes())

    def test_valid_signed_start_and_sample(self):
        """Preserve a signed start and nonzero IEEE sample in an independently encoded row."""
        body = struct.pack("<Ii33f", 1, -37, .75, *([0] * 32))
        encoded = b"".join(bytes([value]) if value else b"\0\1\0" for value in body)
        rows, start, declared = self.decode(struct.pack("<III", 1, len(body) + 16, 1) + encoded)
        self.assertEqual((-37, 156), (start, declared))
        self.assertEqual(.75, rows[0][0])

    def test_truncated_header(self):
        """Fail before reading header words from a short input."""
        with self.assertRaises(ValueError):
            self.decode(b"\1\0\0")

    def test_truncated_run(self):
        """Reject a zero marker without its complete ushort count."""
        with self.assertRaisesRegex(ValueError, "truncated"):
            self.decode(struct.pack("<III", 1, 24, 1) + b"\0\1")

    def test_zero_run(self):
        """A zero-length run cannot silently advance the source."""
        with self.assertRaisesRegex(ValueError, "invalid"):
            self.decode(struct.pack("<III", 1, 24, 1) + b"\0\0\0")

    def test_excess_run(self):
        """Reject expansion beyond the declared exact size."""
        with self.assertRaisesRegex(ValueError, "invalid"):
            self.decode(struct.pack("<III", 1, 24, 1) + b"\0\11\0")

    def test_nonfinite_sample(self):
        """A finite row contract excludes NaN before activity calculations."""
        body = struct.pack("<Ii33f", 1, 0, float("nan"), *([0] * 32))
        encoded = b"".join(bytes([value]) if value else b"\0\1\0" for value in body)
        with self.assertRaisesRegex(ValueError, "nonfinite"):
            self.decode(struct.pack("<III", 1, len(body) + 16, 1) + encoded)


if __name__ == "__main__":
    unittest.main()
