"""Regression for Windows child-process file locks after a player has exited."""
from pathlib import Path
import os
import subprocess
import sys
import time
import unittest

from task import packaged_workspace


class PackagedWorkspaceChecks(unittest.TestCase):
    @unittest.skipUnless(os.name == "nt", "Windows open-file deletion behavior")
    def test_waits_for_a_late_child_to_release_its_file(self):
        child = None
        try:
            with packaged_workspace("robot-hub-cleanup-regression-") as name:
                owned = Path(name)
                child = subprocess.Popen([
                    sys.executable, "-c",
                    "from pathlib import Path; import sys,time; "
                    "p=Path(sys.argv[1]); f=(p/'locked').open('wb'); "
                    "(p/'ready').write_text('ready'); time.sleep(1); f.close()",
                    name,
                ])
                deadline = time.monotonic() + 10
                while not (owned / "ready").exists():
                    if child.poll() is not None or time.monotonic() > deadline:
                        self.fail("Locking child did not become ready")
                    time.sleep(0.02)
                self.assertIsNone(child.poll())
                with self.assertRaises(PermissionError):
                    (owned / "locked").unlink()
            self.assertFalse(owned.exists())
            self.assertEqual(child.wait(timeout=2), 0)
        finally:
            if child is not None and child.poll() is None:
                child.terminate()
                child.wait(timeout=2)

    def test_an_execution_failure_is_preserved_after_cleanup(self):
        with self.assertRaisesRegex(RuntimeError, "synthetic player failure"):
            with packaged_workspace("robot-hub-cleanup-error-regression-") as name:
                owned = Path(name)
                (owned / "log.txt").write_text("synthetic output")
                raise RuntimeError("synthetic player failure")
        self.assertFalse(owned.exists())


if __name__ == "__main__":
    unittest.main()
