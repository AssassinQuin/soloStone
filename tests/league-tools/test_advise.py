"""军师(tools/league/advise.py)的渲染、汇总和隐名。C# 这边不跑:测试只喂手造的原始建议文本和手造的记录
(记录格式 solostone-replay/1,字段说明在 replay_from_log.py 开头的 RECORD FORMAT;原始建议的行式格式在
sim/league/Advise.cs 的类注释里,这里按同一份格式手工造三块:换牌、动作、拒答)。测试不开模拟器、不读真日志、
不 shell 出去——C# 这边缺席时这些测试照跑。"""
import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "tools"))

try:
    from league import advise  # noqa: E402
except ImportError as missing:  # 军师的重演链要 hslog：宿主解释器没有（训练 venv 里有），整组跳过
    raise unittest.SkipTest(f"hslog is not in this Python (the training venv has it): {missing}")

ANN, BOB = "Ann#1111", "Bob#2222"   # 假名:建议的输出里不许出现

RAW = """# solostone-advise/1
# model tiny-evaluator.onnx
# record log-abc123def456 game 1 first 1 local 1 winner 1
# seat 1
decision 1 turn 0 phase mulligan value 0.512 legal 16
  keep 0 CS2_032 score 0.9 call keep
  keep 1 CS2_120 score -0.2 call swap
  keep 2 CS2_032 score 0.5 call keep
decision 2 turn 2 phase action value 0.487 legal 7
  option 3 PLAY_CARD src CS2_120 tgt CS2_032 pick - score 1.2 prob 0.4
  option 1 HERO_POWER src HERO_07bp tgt CS2_120 pick - score 0.9 prob 0.3
  option 5 END_TURN src - tgt - pick - score 0.1 prob 0.1
  advised 3
decision 3 turn 3 phase action value na legal 5
  refused unseen 2 (the model did not answer this one)
"""

NAMES = {"CS2_120": "河流鳄鱼", "CS2_032": "火元素", "HERO_07bp": "火焰冲击"}

# 手造的一局记录(两个决定:一次打出、一次结束回合);渲染吃的是上面那份原始建议,记录给 seat 解析和默认路径用。
STATE = {"turn": 1,
         "p1": {"mana": 1, "mana_left": 0, "hero": {"card": "HERO_07", "atk": 0, "health": 30, "armor": 0,
                                                    "frozen": False, "immune": False},
                "board": [], "hand": ["CS2_120"], "costs": [2], "power": {"card": "HERO_07bp", "used": False},
                "weapon": None, "deck": 26, "secrets": 0},
         "p2": {"mana": 1, "mana_left": 0, "hero": {"card": "HERO_08", "atk": 0, "health": 30, "armor": 0,
                                                    "frozen": False, "immune": False},
                "board": [], "hand": [None, None, None, None], "costs": [], "power": {"card": "HERO_08bp", "used": False},
                "weapon": None, "deck": 25, "secrets": 0}}
RECORD = {
    "format": "solostone-replay/1",
    "source": {"session": "log-abc123def456", "game": 1, "start": "10:00:00.0"},
    "first_player": 1,
    "local_player": 1,
    "players": {"1": {"hero": "HERO_07", "power": "HERO_07bp", "local": True},
                "2": {"hero": "HERO_08", "power": "HERO_08bp", "local": False}},
    "mulligan": {"1": {"opening": ["CS2_032", "CS2_120", "CS2_032"], "keep": ["CS2_032"], "draws": []},
                 "2": {"opening": ["CS2_120", "CS2_120", "CS2_032", None], "keep": [], "draws": []}},
    "steps": [
        {"actor": 1, "kind": "option", "block": "PLAY",
         "source": {"player": 1, "zone": "HAND", "kind": "MINION", "pos": 1, "card": "CS2_120"},
         "target": None, "position": None, "pick": None, "legal": [["MINION", "CS2_120"]], "draws": [],
         "deck_bottom": None, "deck_out": None, "turn": 1, "state": STATE},
        {"actor": 1, "kind": "end_turn", "source": None, "target": None, "position": None, "pick": None,
         "legal": [], "draws": [], "deck_bottom": None, "deck_out": None, "turn": 1, "state": STATE},
    ],
    "final": STATE,
    "result": {"winner": 1},
    "skipped_lines": 0,
    "block_types": {"PLAY": 1},
}


class RenderTest(unittest.TestCase):
    """建议原文 → 中文建议:名字带 ID、换牌两栏、前三候选、拒答各一行。"""

    def test_names_render_with_ids_in_brackets(self):
        out = advise.render(RAW, NAMES)
        self.assertIn("河流鳄鱼(CS2_120)", out)
        self.assertIn("火元素(CS2_032)", out)
        self.assertIn("火焰冲击(HERO_07bp)", out)
        self.assertNotIn("tgt CS2_120", out)          # 原始行不整行漏进建议
        self.assertIn("CS2_120", out)                  # ID 保留在括号里

    def test_missing_name_falls_back_to_id(self):
        out = advise.render(RAW, {"CS2_120": "河流鳄鱼"})
        self.assertIn("河流鳄鱼(CS2_120)", out)
        self.assertIn("CS2_032", out)                  # 表里没有的卡落回 ID

    def test_mulligan_block_keeps_and_swaps(self):
        out = advise.render(RAW, NAMES)
        self.assertIn("【第 1 手 · 换牌】", out)
        self.assertIn("建议留：火元素(CS2_032)（第 1 张，留牌分 0.9）", out)
        self.assertIn("建议换：河流鳄鱼(CS2_120)（第 2 张，留牌分 -0.2）", out)

    def test_action_block_top3_and_confidence(self):
        out = advise.render(RAW, NAMES)
        self.assertIn("【第 2 手 · 第 2 回合 · 目标】局面胜率估计 48.7%（7 个合法动作）", out)
        self.assertIn("1. 河流鳄鱼(CS2_120) → 目标：火元素(CS2_032)  置信度 40.0%", out)
        self.assertIn("3. 结束回合  置信度 10.0%", out)
        self.assertIn("模型选：第 1 项（合法清单第 4 项）", out)

    def test_refusal_line(self):
        out = advise.render(RAW, NAMES)
        self.assertIn("模型拒答（这手没有建议）：输入里有 2 张训练时没见过的卡", out)
        self.assertEqual(out.count("  1. "), 1)   # 只有第 2 块（动作）给了候选：拒答的块没有候选行

    def test_skipped_line_survives_render(self):
        out = advise.render(RAW + "skipped decision 9 turn 9: Oops: something broke\n", NAMES)
        self.assertIn("这手跳过：Oops: something broke", out)


class MaskTest(unittest.TestCase):
    """名字的兜底:战网名和 Entity=/Player= 后面的记号都不许出在输出里;卡牌 ID 不误伤。"""

    def test_tags_and_prefixes(self):
        masked = advise.mask(f"Entity={ANN} kept Player={BOB} 火元素(CS2_032)")
        self.assertNotIn(ANN, masked)
        self.assertNotIn(BOB, masked)
        self.assertNotRegex(masked, r"#\d")
        self.assertIn("火元素(CS2_032)", masked)
        self.assertIn("Entity=", masked)               # 前缀本身保留(排查用)

    def test_render_output_gets_masked_before_writing(self):
        raw = RAW + f"skipped decision 9 turn 9: Oops: {ANN} tried\n"
        out = advise.mask(advise.render(raw, NAMES))
        self.assertNotIn(ANN, out)
        self.assertNotRegex(out, r"#\d")
        self.assertIn("这手跳过：", out)


class SummarizeTest(unittest.TestCase):
    """读数:决定数、拒答数、跳过数、有价值决定的价值清单。"""

    def test_counts(self):
        stats = advise.summarize(RAW)
        self.assertEqual(stats["decisions"], 3)
        self.assertEqual(stats["refusals"], 1)
        self.assertEqual(stats["skipped"], 0)
        self.assertEqual(stats["values"], [0.512, 0.487])

    def test_counts_top_level_skips(self):
        stats = advise.summarize(RAW + "skipped decision 9 turn 9: Oops\n")
        self.assertEqual(stats["skipped"], 1)
        self.assertEqual(stats["decisions"], 3)


class RecordTest(unittest.TestCase):
    """手造的一局记录:座位解析和默认输出路径。"""

    def test_seat_defaults_to_local_player(self):
        self.assertEqual(advise.resolve_seat(RECORD, None, []), 1)
        self.assertEqual(advise.resolve_seat(RECORD, "1", []), 1)
        self.assertEqual(advise.resolve_seat(RECORD, "2", []), 2)

    def test_seat_by_name_and_silent_miss(self):
        maps = [{"Ann#1111": 1, "Bob#2222": 2}]
        self.assertEqual(advise.resolve_seat(RECORD, "Bob#2222", maps), 2)
        with self.assertRaises(SystemExit):
            advise.resolve_seat(RECORD, "Carol#3333", maps)     # 找不着也不回显名字

    def test_default_out_path_stays_under_private(self):
        out = advise.default_out_path(RECORD)
        self.assertTrue(str(out).startswith(str(advise.ADVISE_DIR)))
        self.assertIn("private", str(out))
        self.assertTrue(str(out).endswith("advice-log-abc123def456-1.txt"))

    def test_sim_command_carries_the_slots(self):
        line = advise.command_line(advise.DEFAULT_SIM, Path("r.json"), 2, Path("m.onnx"), Path("o.txt"))
        self.assertIn("--advise-record", line)
        self.assertIn("--seat 2", line)
        self.assertIn("r.json", line)
        self.assertIn("m.onnx", line)
        self.assertIn("o.txt", line)
        self.assertIn("--model", line)
        self.assertIn("--out", line)

    def test_src_prefix_remaps_slots_for_the_container(self):
        line = advise.command_line(advise.DEFAULT_SIM, advise.ADVISE_DIR / "r.json", 1,
                                   advise.ADVISE_DIR / "m.onnx", advise.ADVISE_DIR / "o.txt", src_prefix="/src")
        self.assertIn("/src/private/train-run/advise/r.json", line)
        self.assertIn("/src/private/train-run/advise/m.onnx", line)
        self.assertIn("/src/private/train-run/advise/o.txt", line)
        self.assertNotIn("\\", line)                       # 容器里只认正斜杠

    def test_src_slot_falls_back_outside_the_repo(self):
        outside = advise.ROOT.parent / "elsewhere-r.json"
        self.assertEqual(advise._slot(outside, "/src"), str(outside))


if __name__ == "__main__":
    unittest.main()
