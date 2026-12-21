"""生成器(tools/gen_league_facts.py): 默认参数重跑一遍, 产出的文件要和仓库里提交的逐字节一致,
两个有行为的卡用到的衍生物(CS3_002t、SW_075t)进联赛卡牌定义; 基文件刷新把与卡表不一致的行写成
卡表值(2026-12-21 单一数据源, wild-patch 已退役), 再跑一遍差异为零、wild.json 逐字节不变。"""
import json
import subprocess
import sys
from pathlib import Path

from league_case import LeagueCase

ROOT = Path(__file__).resolve().parents[2]
GENERATOR = ROOT / "tools" / "gen_league_facts.py"


class GenLeagueFactsTest(LeagueCase):
    def test_default_run_reproduces_committed_files_and_holds_tokens(self):
        out = self.tmp_path
        subprocess.run([sys.executable, "-I", "-B", str(GENERATOR),
                        "--out", str(out / "wild.json"), "--alias-out", str(out / "aliases.json")],
                       capture_output=True, text=True, encoding="utf-8", check=True)
        self.assertEqual((out / "wild.json").read_bytes(), (ROOT / "facts/league/wild.json").read_bytes(), "wild.json")
        self.assertEqual((out / "aliases.json").read_bytes(), (ROOT / "facts/league/aliases.json").read_bytes(), "aliases.json")
        self.assertFalse((out / "wild-patch.json").exists(), "wild-patch.json is retired")
        ids = {r["id"] for r in json.loads((out / "wild.json").read_text(encoding="utf-8"))["overlay"]["cards"]}
        self.assertTrue({"CS3_002t", "SW_075t"} <= ids)

    def test_base_refresh_writes_card_table_values_and_then_reports_no_drift(self):
        out = self.tmp_path
        base = out / "base.json"
        base.write_bytes((ROOT / "facts/violet-hold-2026-09.json").read_bytes())
        # 把基文件里的一行改坏（BE_013t5 的血改成 9、摘掉 fp），刷新必须把它写回卡表值。
        # 行结构不能动（刷新按行原位重写）：逐行找 BE_013t5，只在那一行内改。
        lines = base.read_text(encoding="utf-8").split("\n")
        for i, line in enumerate(lines):
            if '"id":"BE_013t5"' not in line:
                continue
            row = json.loads(line.rstrip(","))
            row["tags"] = [[45, 9] if pair[0] == 45 else pair for pair in row["tags"]]
            row.pop("fp", None)
            lines[i] = json.dumps(row, ensure_ascii=False, separators=(",", ":")) + ("," if line.endswith(",") else "")
            break
        else:
            self.fail("the committed base file has no BE_013t5 row")
        base.write_text("\n".join(lines), encoding="utf-8")
        first = subprocess.run([sys.executable, "-I", "-B", str(GENERATOR), "--out", str(out / "wild1.json"),
                                "--facts", str(base), "--alias-out", str(out / "aliases1.json"),
                                "--refresh-base"],
                               capture_output=True, text=True, encoding="utf-8", check=True)
        self.assertIn("BE_013t5", first.stdout, "the drift report names the broken row")
        self.assertIn("基文件刷新改写 1 行", first.stdout, first.stdout[-400:])
        # 刷新过的行带 fp、与卡表一致: 再跑一遍差异报告必须为零, wild.json 逐字节不变。
        second = subprocess.run([sys.executable, "-I", "-B", str(GENERATOR), "--out", str(out / "wild2.json"),
                                 "--facts", str(base), "--alias-out", str(out / "aliases2.json")],
                                capture_output=True, text=True, encoding="utf-8", check=True)
        self.assertNotIn("引擎行≠卡表行", second.stdout, second.stdout[-400:])
        self.assertEqual((out / "wild1.json").read_bytes(), (out / "wild2.json").read_bytes(), "wild.json unchanged by the refresh")
        def rows_of(path):
            doc = json.loads(path.read_text(encoding="utf-8"))
            return {r["id"]: r for r in doc["cards"] + doc["overlay"]["cards"]}
        self.assertEqual(rows_of(base)["BE_013t5"], rows_of(ROOT / "facts/violet-hold-2026-09.json")["BE_013t5"],
                         "the refresh restores the committed card-table row")
