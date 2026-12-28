"""loop/ 自训练循环脚本的守护测试。

守的都是付过代价的坑：fit 的检查点名与 evaluate 读的模型名对不上（评估空转）、任务表的 CRLF
算术错（185: arithmetic syntax error）、container_common 的 LOCK 变量覆盖循环脚本的锁（锁失效）、
星形拓扑回潮（每局都有野猪术）。星形防护跑 N=5 的干跑（DRY_RUN=1 不落盘、不碰容器），解析
打出来的任务行算每个座位的局数份额。
"""
import re
import shutil
import subprocess
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
LOOP = ROOT / "private" / "train-run" / "loop"
GITBASH = shutil.which("bash") or "bash"

LOOP_READY = LOOP.is_dir() and any(LOOP.glob("*.sh"))


@unittest.skipUnless(LOOP_READY, "loop/ 不在（还没交付，跳过）")
class ScriptConsistencyTests(unittest.TestCase):
    def _read(self, name: str) -> str:
        return (LOOP / name).read_text(encoding="utf-8")

    def test_fit_container_output_prefix_matches_evaluate(self):
        t = self._read("fit-container.sh")
        assert '--out "$D/round$LOOP_N"' in t, "fit 的检查点输出名变了（round$N.pt）"
        assert re.search(r'--models "\$PREV_D/round\$PREV\.pt" "\$D/round\$LOOP_N\.pt"', t), (
            "evaluate 读的模型要与 fit 的 --out 同名（round$N.pt），对不上评估就空转")

    def test_scripts_are_lf_only(self):
        for f in LOOP.glob("*.sh"):
            data = f.read_bytes()
            assert b"\r" not in data, f"{f.name} 有 CR——bash 会算错"

    def test_lock_variables_do_not_collide_with_container_common(self):
        common = (ROOT / "tools" / "league" / "container_common.sh").read_text(encoding="utf-8")
        for f in LOOP.glob("*.sh"):
            for m in re.finditer(r"^(\w*LOCK\w*)=", f.read_text(encoding="utf-8"), re.M):
                lock = m.group(1)
                assert not re.search(rf"^{lock}=", common, re.M), (
                    f"{f.name} 的 {lock} 会与 container_common.sh 撞车")

    def test_status_file_written_per_stage(self):
        t = self._read("fit-container.sh")
        assert t.count('status_write "') >= 3, "fit-container 每阶段都要写状态文件（≥3 次）"

    def test_sampling_strips_crlf_from_task_rows(self):
        t = self._read("sample.sh")
        assert re.search(r"GRaw%\$'", t) or re.search(r"tr -d .*\\r", t), (
            "sample.sh 要剥任务行的 CR（185: arithmetic syntax error 的教训）")


@unittest.skipUnless(LOOP_READY, "loop/ 不在")
class SamplingTopologyTests(unittest.TestCase):
    def test_no_single_opponent_dominates(self):
        """N=5 干跑（不落盘）的任务行里，任一座位的局数份额不超过 25%——星形拓扑（每局都有野猪术）回不来。"""
        proc = subprocess.run(
            [str(GITBASH), "-c", "DRY_RUN=1 bash private/train-run/loop/sample.sh --round 5"],
            cwd=str(ROOT), timeout=300, capture_output=True, text=True, encoding="utf-8", errors="replace",
        )
        assert proc.returncode == 0, f"干跑失败 rc={proc.returncode}：{proc.stderr[-400:]}"
        # 任务行形如 Shadow_Priest_vs_Boarlock|@Shadow Priest|@Boarlock|30；统计行没有这个形状，按形状挑行。
        rows = []
        for line in proc.stdout.splitlines():
            parts = line.strip().split("|")
            if len(parts) == 4 and parts[3].strip().isdigit() and parts[1].startswith("@") and parts[2].startswith("@"):
                rows.append(parts)
        assert rows, "干跑输出里没有任务行（TAG|DECK|OPP|局数）"
        total = 0
        per_name = {}
        for parts in rows:
            games = int(parts[3])
            total += games
            for seat_name in (parts[1], parts[2]):
                seat_name = seat_name.strip().lstrip("@")
                per_name[seat_name] = per_name.get(seat_name, 0) + games
        assert total > 0, "任务行没有局数"
        for seat_name, games in per_name.items():
            share = games / total
            assert share <= 0.25, f"{seat_name} 的座位份额 {share:.1%} 超过 25%——配对轮换失效"


@unittest.skipUnless(LOOP_READY, "loop/ 不在")
class SnapshotPinTests(unittest.TestCase):
    """ab.sh 的钉快照线：pin 在/不在两种情形的干跑（DRY_RUN=1 只打印，不碰容器）。SNAPSHOT_PIN
    把 pin 指到测试自己的文件，不碰宿主的 snapshot.pin。"""

    def _dry_run(self, pin_path: str) -> subprocess.CompletedProcess:
        return subprocess.run(
            [str(GITBASH), "-c", f"SNAPSHOT_PIN='{pin_path}' DRY_RUN=1 bash private/train-run/loop/ab.sh --round 5"],
            cwd=str(ROOT), timeout=300, capture_output=True, text=True, encoding="utf-8", errors="replace",
        )

    def test_pin_missing_skips_snapshot_pairing(self):
        """pin 文件整个不在：打印缺失警告并跳过，快照的 3 发种子不出现在发车计划里。"""
        proc = self._dry_run("/nonexistent/snapshot.pin")
        assert proc.returncode == 0, f"干跑失败 rc={proc.returncode}：{proc.stderr[-400:]}"
        assert "快照 pin 缺失" in proc.stdout, proc.stdout[:400]
        assert "47001" not in proc.stdout, "pin 缺失时快照种子不该出现在干跑输出"

    def test_pin_target_missing_skips_snapshot_pairing(self):
        """pin 文件在、指向的模型文件不在：打印指向缺失的警告并跳过。"""
        with tempfile.TemporaryDirectory() as tmp:
            pin = Path(tmp) / "snapshot.pin"
            pin.write_text("/nonexistent/snapshot.onnx\n", encoding="utf-8")
            proc = self._dry_run(str(pin))
        assert proc.returncode == 0, f"干跑失败 rc={proc.returncode}：{proc.stderr[-400:]}"
        assert "快照 pin 指向的文件不在" in proc.stdout, proc.stdout[:400]
        assert "47001" not in proc.stdout

    def test_pin_present_prints_shards_or_dedup(self):
        """pin 指到在库文件：要么报 3 片种子 47001/48001/49001，要么报快照=基线的去重跳过。"""
        with tempfile.TemporaryDirectory() as tmp:
            pin = Path(tmp) / "snapshot.pin"
            pin.write_text("private/train-run/loop/lib.sh\n", encoding="utf-8")   # 任意在库文件即可解析
            proc = self._dry_run(str(pin))
        assert proc.returncode == 0, f"干跑失败 rc={proc.returncode}：{proc.stderr[-400:]}"
        assert "快照 pin 缺失" not in proc.stdout
        assert "47001/48001/49001" in proc.stdout or "跳过重复对位" in proc.stdout, proc.stdout[:400]
