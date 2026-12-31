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

    @unittest.skipUnless(os.environ.get("SOLOSTONE_BUILD_CACHE") and sys.platform == "linux",
                         "run inside the SDK container")
    def test_gate_executes_changed_code_and_repairs_stale_copies(self):
        """真实 SDK 验证同时间戳、依赖副本污染、失败后恢复，产物只落临时目录。"""
        repo = Path(__file__).resolve().parents[2]
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            cache = root / "cache"
            env = dict(os.environ, SOLOSTONE_BUILD_CACHE=str(cache), SOLOSTONE_GATE_ROOTS="core proof",
                       SOLOSTONE_GATE_REQUIRED="core/core.csproj proof/proof.csproj", SOLOSTONE_NO_GATE="1")
            (root / "Directory.Build.props").write_bytes((repo / "Directory.Build.props").read_bytes())
            for project, extra in (("core", ""), ("proof", '<PropertyGroup><OutputType>Exe</OutputType>'
                                   '</PropertyGroup><ItemGroup><ProjectReference Include="../core/core.csproj"/>'
                                   '</ItemGroup>')):
                (root / project).mkdir()
                (root / project / (project + ".csproj")).write_text(
                    '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net10.0</TargetFramework>'
                    '</PropertyGroup>' + extra + '</Project>')
            (root / "proof/Program.cs").write_text('System.Console.WriteLine(Core.Value);')
            source = root / "core/Core.cs"
            source.write_text('public class Core { public static int Value => 1; }')
            output = cache / "artifacts/bin/proof/release"

            def gate(expected, rebuilt):
                result = subprocess.run(["bash", str(repo / "tools/league/build_gate.sh")], cwd=root, env=env,
                                        stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True)
                if expected is None:
                    self.assertNotEqual(result.returncode, 0, result.stdout)
                    self.assertIn("error CS", result.stdout)
                    return
                self.assertEqual(result.returncode, 0, result.stdout)
                self.assertIn(f"verified 2 projects, rebuilt {rebuilt}", result.stdout)
                self.assertEqual(subprocess.check_output(["dotnet", str(output / "proof.dll")],
                                                         cwd=root, text=True).strip(), str(expected))

            gate(1, 2)
            gate(1, 0)
            old = (output / "core.dll").read_bytes()
            timestamp = source.stat().st_mtime_ns
            source.write_text('public class Core { public static int Value => 2; }')
            os.utime(source, ns=(timestamp, timestamp))
            gate(2, 2)
            (output / "core.dll").write_bytes(old)
            gate(2, 1)
            (output / "proof.dll").write_bytes(b"bad")
            gate(2, 1)
            source.write_text("#error must fail")
            gate(None, None)
            source.write_text('public class Core { public static int Value => 3; }')
            gate(3, 2)

    @unittest.skipIf(os.name == "nt", "requires POSIX bash")
    def test_proof_wrapper_requires_real_summary_and_propagates_exit(self):
        tools = Path(__file__).resolve().parents[2] / "tools/league"
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            scripts = root / "tools/league"
            scripts.mkdir(parents=True)
            (scripts / "container_common.sh").write_text("")
            (scripts / "rc.sh").write_text(
                '[[ $1 == --fast && $2 == *LeagueProof.dll* ]] || exit 9\necho "$SUMMARY"\nexit "$RC"\n')
            subprocess.run(["git", "init", "-q"], cwd=root, check=True)
            def run(summary, rc=0):
                return subprocess.run(["bash", str(tools / "proof-run.sh"), "--all"], cwd=root,
                                      env=dict(os.environ, SUMMARY=summary, RC=str(rc)),
                                      stdout=subprocess.PIPE).returncode

            self.assertEqual(run("PASS 1 league proofs"), 0)
            self.assertEqual(run("PASS 1 league proofs", 17), 17)
            self.assertNotEqual(run("PASS a single assertion"), 0)
            self.assertNotEqual(run("PASS 0 league proofs"), 0)
            self.assertNotEqual(run("FAIL one\nPASS 1 league proofs"), 0)

    @unittest.skipIf(os.name == "nt", "requires POSIX bash")
    def test_explicit_snapshot_is_never_replaced_by_resident(self):
        tools = Path(__file__).resolve().parents[2] / "tools/league"
        with tempfile.TemporaryDirectory() as directory:
            scripts = Path(directory)
            (scripts / "rc.sh").write_bytes((tools / "rc.sh").read_bytes())
            (scripts / "container_common.sh").write_text(
                'conf_val() { echo 0; }\nresident_running() { [[ $RUNNING == 1 ]]; }\nRESIDENT_NAME=test\n')
            (scripts / "container.sh").write_text('echo "$@"')
            (scripts / "resident.sh").write_text('echo wrong-tree')
            for running in ("0", "1"):
                result = subprocess.run(["bash", str(scripts / "rc.sh"), "--head", "--with", "A.cs", "run"],
                                        env=dict(os.environ, RUNNING=running, SOLOSTONE_NO_LANE="1"),
                                        capture_output=True, text=True)
                self.assertEqual(result.returncode, int(running), result.stderr)
                self.assertEqual(result.stdout.strip(), "" if running == "1" else "--head --with A.cs run")
