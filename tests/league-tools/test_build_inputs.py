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
class Workflow(unittest.TestCase):
    def setUp(self):
        workspace = tempfile.TemporaryDirectory()
        self.addCleanup(workspace.cleanup)
        self.root = Path(workspace.name)
        (self.root / "solo").write_bytes((Path(__file__).resolve().parents[2] / "solo").read_bytes())
        scripts = self.root / "tools/league"
        scripts.mkdir(parents=True)
        (scripts / "container_common.sh").write_text(
            'resident_running() { [[ ${RUNNING:-0} == 1 ]]; }\nhost_room() { return 0; }\n')
        (scripts / "container.sh").write_text(
            'echo "$@" > route\necho "${SUMMARY:-PASS 1 league proofs}"\nexit "${RC:-0}"\n')
        (scripts / "resident.sh").write_text('echo "resident $@" > route')

    def solo(self, *args, **env):
        return subprocess.run(["bash", "solo", *args], cwd=self.root,
                              env=dict(os.environ, **env), capture_output=True, text=True)

    def test_proofs_require_summary_and_propagate_status(self):
        self.assertEqual(self.solo("test").returncode, 0)
        self.assertIn("--fast dotnet", (self.root / "route").read_text())
        self.assertEqual(self.solo("test", RC="17").returncode, 17)
        for output in ("PASS a single assertion", "PASS 0 league proofs", "FAIL one\nPASS 1 league proofs"):
            self.assertNotEqual(self.solo("test", SUMMARY=output).returncode, 0)

    def test_explicit_snapshot_is_never_replaced_by_resident(self):
        self.assertNotEqual(self.solo("test", "--head", RUNNING="1", SOLOSTONE_NO_LANE="1").returncode, 0)
        self.assertFalse((self.root / "route").exists())
        self.assertEqual(self.solo("test", "--head", "league-samples", RUNNING="1", SOLOSTONE_NO_LANE="").returncode, 0)
        route = (self.root / "route").read_text()
        self.assertIn("--head --lane dotnet", route)
        self.assertIn("--league-samples-only", route)

    def test_full_regression_shares_snapshot_and_rejects_invalid_worker_count(self):
        for jobs in ("0", "9", "1; true"):
            self.assertEqual(self.solo("test", SOLOSTONE_TEST_JOBS=jobs).returncode, 2)
        self.assertFalse((self.root / "route").exists())
        command = self.solo("check", SOLOSTONE_TEST_JOBS="2",
                            SOLOSTONE_TRAIN_PYTHON="docker:/src/private/train-venv/bin/python",
                            SUMMARY="python: Ran 2 tests in 1s\nPASS 2 league proofs\npython: OK")
        self.assertEqual(command.returncode, 0, command.stderr)
        route = (self.root / "route").read_text()
        self.assertIn("--check-venv", route)
        self.assertIn("regression.py proofs 2", route)
        self.assertIn("proofs 2 /src/private/train-venv/bin/python", route)
        self.assertNotIn("regression.py sdk", route)
        for summary in ("PASS 2 league proofs", "python: Ran 1 test in 1s\npython: OK"):
            self.assertNotEqual(self.solo("check", SUMMARY=summary,
                                SOLOSTONE_TRAIN_PYTHON="docker:/src/private/train-venv/bin/python").returncode, 0)

    def test_sim_uses_mount_and_preserves_arguments(self):
        argument = "private/test 1; echo unexpected"
        for running in ("0", "1"):
            self.assertEqual(self.solo("sim", "--model", argument, RUNNING=running).returncode, 0)
            route = (self.root / "route").read_text()
            self.assertEqual(route.startswith("resident exec "), running == "1")
            self.assertNotIn("--fast", route)
            self.assertIn(r"private/test\ 1\;\ echo\ unexpected", route)

    def test_explicit_container_python_uses_mount(self):
        self.assertEqual(self.solo("trainer", "freeze", SOLOSTONE_TRAIN_PYTHON="docker:").returncode, 2)
        self.assertFalse((self.root / "route").exists())
        for running in ("0", "1"):
            command = self.solo("trainer", "freeze", "--out", "a b", RUNNING=running,
                                SOLOSTONE_TRAIN_PYTHON="docker:/src/private/train-venv/bin/python")
            self.assertEqual(command.returncode, 0, command.stderr)
            route = (self.root / "route").read_text()
            self.assertEqual(route.startswith("resident exec "), running == "1")
            self.assertIn(r"env /src/private/train-venv/bin/python -I -B tools/train_league.py freeze --out a\ b", route)

    def test_invalid_input_never_starts_docker(self):
        for args in (("test", "bad;name"), ("check", "--head"), ("unknown",)):
            self.assertEqual(self.solo(*args).returncode, 2)
        self.assertFalse((self.root / "route").exists())
