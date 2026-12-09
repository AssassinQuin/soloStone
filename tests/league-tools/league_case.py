import tempfile
import unittest
from pathlib import Path
from unittest import mock


class _MonkeyPatch:
    """Stand-in for pytest's monkeypatch: every patch is undone when the case ends."""

    def __init__(self, case):
        self._case = case

    def setattr(self, obj, name, value):
        patcher = mock.patch.object(obj, name, value)
        patcher.start()
        self._case.addCleanup(patcher.stop)


class LeagueCase(unittest.TestCase):
    """Each test gets its own empty folder (`self.tmp_path`) and its own patcher (`self.monkeypatch`)."""

    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.tmp_path = Path(tmp.name)
        self.monkeypatch = _MonkeyPatch(self)
