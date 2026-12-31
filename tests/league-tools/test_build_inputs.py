"""构建不能只比较工程文件，也不能漏掉依赖 DLL 的变化。"""
import os
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest


class BuildInputs(unittest.TestCase):
    def test_content_and_reference_chain(self):
        helper = Path(__file__).resolve().parents[2] / "tools/league/build_inputs.py"
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            for name in ("core", "sim", "proof", "other"):
                (root / name).mkdir()
            for name, dependency in (("core", '<EmbeddedResource Include="../facts/*.json"/>'),
                                     ("sim", '<ProjectReference Include="../core/core.csproj"/>'),
                                     ("proof", '<ProjectReference Include="../sim/sim.csproj"/>'),
                                     ("other", "")):
                (root / name / (name + ".csproj")).write_text(f"<Project>{dependency}</Project>")
            def hashes():
                output = subprocess.check_output([sys.executable, "-I", "-B", str(helper)], cwd=root,
                                                 input="proof/proof.csproj\nother/other.csproj\n", text=True)
                return {Path(path).stem: value for value, path in
                        (line.split("\t") for line in output.splitlines())}

            source = root / "core/Engine.cs"
            source.write_text("aaa")
            old = hashes()
            self.assertEqual(list(old), ["core", "sim", "proof", "other"])
            stamp = source.stat().st_mtime_ns
            source.write_text("bbb")
            os.utime(source, ns=(stamp, stamp))
            new = hashes()
            self.assertEqual({k for k in old if old[k] != new[k]}, {"core", "sim", "proof"})
            (root / "facts").mkdir()
            (root / "facts/data.json").write_text("{}")
            embedded = hashes()
            self.assertNotEqual(new["proof"], embedded["proof"])
            (root / "sim/obj").mkdir()
            (root / "sim/obj/Generated.cs").write_text("generated")
            self.assertEqual(hashes(), embedded)
