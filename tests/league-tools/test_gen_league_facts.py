"""生成器(tools/gen_league_facts.py): 默认参数重跑一遍, 产出的两份文件要和仓库里提交的逐字节
一致, 且两个有行为的卡用到的衍生物(CS3_002t、SW_075t)进联赛卡牌定义。"""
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
                        "--out", str(out / "wild.json"), "--patch-out", str(out / "wild-patch.json")],
                       capture_output=True, text=True, encoding="utf-8", check=True)
        for name in ("wild.json", "wild-patch.json"):
            self.assertEqual((out / name).read_bytes(), (ROOT / "facts" / "league" / name).read_bytes(), name)
        ids = {r["id"] for r in json.loads((out / "wild.json").read_text(encoding="utf-8"))["overlay"]["cards"]}
        self.assertTrue({"CS3_002t", "SW_075t"} <= ids)
