"""本机的重放记录库(tools/league/replay_store.py)。

日志是 test_replay_from_log.py 里拼出来的合成 Power.log(假名), 写进临时目录当客户端的 Logs 目录用;
记录库也建在临时目录里。
"""
import contextlib
import io
import json
import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "tools"))

try:
    from league import replay_store as store_tool  # noqa: E402
    from league import replay_from_log as replay  # noqa: E402

    import test_replay_from_log as base  # noqa: E402  只借它拼日志的函数, 不把它的用例领进来
except ImportError as missing:  # 重演链要 hslog/hearthstone：宿主解释器没有（训练 venv 里有），整组跳过
    raise unittest.SkipTest(f"hslog/hearthstone are not in this Python (the training venv has it): {missing}")
from league_case import LeagueCase  # noqa: E402

SESSION = base.SESSION_DIR[len("Hearthstone_"):]
LATER = "2026_12_10_11_00_00"
OLD_SESSION = "2026_12_08_18_56_32"


def mirror_log(**options):
    log = base._Log()
    game, _ = base._mirror(log, names={1: base.ANN, 2: base.BOB}, first=1, local=1, start="10:00:00", **options)
    return game.log.text()


class ReplayStoreTests(LeagueCase):
    def setUp(self):
        super().setUp()
        self.logs = self.tmp_path / "Logs"
        self.store = self.tmp_path / "store"

    def _session(self, folder=base.SESSION_DIR, text=None):
        """一个会话目录里的 Power.log。"""
        path = self.logs / folder / "Power.log"
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(mirror_log() if text is None else text, encoding="utf-8")
        return path

    def _main(self, *args):
        out = io.StringIO()
        with contextlib.redirect_stdout(out):
            self.assertEqual(store_tool.main([str(arg) for arg in args]), 0)
        return out.getvalue()

    def _json(self, name):
        return json.loads((self.store / name).read_text(encoding="utf-8"))

    def _records(self):
        return sorted(p.name for p in (self.store / "records").iterdir())

    def test_update_converts_each_session_once_and_names_what_it_skipped(self):
        """每个会话目录里的 Power.log 转成记录; 日志没再变的会话第二次不重转; 跳过的局按原因计数。"""
        plain = self._session()
        self._session("Hearthstone_" + LATER, mirror_log(offer=(1,)))
        out = self._main("update", self.store, "--logs", self.logs)
        self.assertEqual(out.splitlines()[:2], [
            f"{SESSION}: 1 record(s), 0 game(s) skipped",
            f"{LATER}: 0 record(s), 1 game(s) skipped (两个人没有各换过一次牌 1)",
        ])
        self.assertEqual(self._records(), [f"game-{SESSION}-01.json"])          # 跳过的局没有文件
        sessions = self._json("sessions.json")
        self.assertEqual(sessions[LATER]["skipped"], {"no_mulligan_for_both": 1})
        self.assertEqual((sessions[LATER]["games"], sessions[LATER]["records"]), (1, 0))
        self.assertEqual(sessions[SESSION]["records"], 1)
        converted = sessions[SESSION]["converted"]
        self.assertIn(f"{SESSION}: unchanged (1 record(s))", self._main("update", self.store, "--logs", self.logs))
        self.assertEqual(self._json("sessions.json")[SESSION]["converted"], converted)
        # 日志变长了(客户端还在写): 下一次重转, 这个会话旧的记录先删掉
        with plain.open("a", encoding="utf-8") as handle:
            handle.write(mirror_log())
        out = self._main("update", self.store, "--logs", self.logs)
        self.assertIn(f"{SESSION}: 2 record(s), 0 game(s) skipped", out)
        self.assertEqual(self._records(), [f"game-{SESSION}-01.json", f"game-{SESSION}-02.json"])

    def test_update_reads_the_logs_dir_from_local_json_without_a_flag(self):
        """--logs 缺省读库旁 local.json 的 logs_dir; 旗标在时旗标优先; 两处都没有报错并指路。"""
        self._session()
        (self.store / "local.json").parent.mkdir(parents=True, exist_ok=True)
        (self.store / "local.json").write_text(json.dumps({"logs_dir": str(self.logs)}), encoding="utf-8")
        self.assertIn(f"{SESSION}: 1 record(s), 0 game(s) skipped",
                      self._main("update", self.store))
        other = self.tmp_path / "EmptyLogs"
        other.mkdir()
        # 旗标指向空目录: 若配置赢了这里会扫到会话报 unchanged, 所以只见索引行就是旗标优先的证据
        out = self._main("update", self.store, "--logs", other)
        self.assertNotIn(f"{SESSION}:", out)
        bare = self.tmp_path / "bare-store"
        with self.assertRaises(SystemExit) as caught:
            self._main("update", bare)
        self.assertIn("local.json", str(caught.exception))

    def test_nothing_named_after_a_person_reaches_the_store_or_the_output(self):
        """目录名可能是人随手起的: 会话名换成 log- 加路径的摘要, 目录名不进 sessions.json、index.json 和标准输出。
        玩家名和账号在记录里就没有。"""
        log = self._session("Ann Desktop")
        session = replay.session_name(log)
        self.assertRegex(session, r"^log-[0-9a-f]{12}$")
        out = self._main("update", self.store, "--logs", self.logs)
        # 原始 Power.log 归档在 raw-logs/(2026-12-14 负责人的规则: 本地所有游戏日志都要保存, 作训练素材),
        # 人名只允许在那里; 店里其余的文件(记录、裁剪日志、两份索引)一个都不许有。
        archive = self.store / "raw-logs" / f"{session}-Power.log"
        self.assertTrue(archive.exists() and base.ANN in archive.read_text(encoding="utf-8"),
            "the raw Power.log is archived under raw-logs/ with the names it carries")
        written = "".join(p.read_text(encoding="utf-8") for p in self.store.rglob("*")
                          if p.is_file() and "raw-logs" not in p.parts)
        self.assertIn(session, out)
        for text in (out, written):
            self.assertNotIn("Ann Desktop", text)
            self.assertNotIn(base.ANN, text)
            self.assertNotIn(base.BOB, text)
            self.assertNotIn(str(self.logs), text)
        self.assertEqual(self._records(), [f"game-{session}-01.json"])

    def test_add_brings_in_records_made_elsewhere_and_leaves_other_files_alone(self):
        """日志已经滚掉、只剩记录的会话: 收进 records/, 在 sessions.json 里记成收进来的;
        文件名不合规范、或者不是这个格式的文件不动, 名字也不打印。"""
        elsewhere = self.tmp_path / "elsewhere"
        elsewhere.mkdir()
        parser, skipped = next(iter(replay.read_log(self._session())))
        text = json.dumps(replay.build(parser, skipped, OLD_SESSION, 13), ensure_ascii=False)
        good = elsewhere / f"game-{OLD_SESSION}-13.json"
        good.write_text(text, encoding="utf-8")
        (elsewhere / "Ann Desktop.json").write_text(text, encoding="utf-8")
        (elsewhere / f"game-{OLD_SESSION}-14.json").write_text('{"format": "something-else"}', encoding="utf-8")
        out = self._main("add", self.store, elsewhere)
        self.assertEqual(self._records(), [good.name])
        self.assertEqual(self._json("sessions.json")[OLD_SESSION], {"imported": True, "records": 1})
        self.assertIn("added 1 record(s), left out 2 file(s)", out)
        self.assertNotIn("Ann", out)
        # 收进来的会话日志又找回来了(日志在): update 重转它, 不再算收进来的
        self._session("Hearthstone_" + OLD_SESSION)
        self._main("update", self.store, "--logs", self.logs)
        state = self._json("sessions.json")[OLD_SESSION]
        self.assertNotIn("imported", state)
        self.assertEqual((state["records"], state["log_bytes"] > 0), (1, True))

    def test_index_lists_each_game(self):
        """索引里每局一个条目: 座位、结果、英雄和职业、步数、本地玩家的决定点、双方打出的牌、出现过的卡。"""
        self._session()
        self._main("update", self.store, "--logs", self.logs)
        (entry,) = self._json("index.json")["entries"]
        self.assertEqual(entry["file"], f"game-{SESSION}-01.json")
        self.assertEqual((entry["session"], entry["game"], entry["gametype"], entry["format"]),
                         (SESSION, 1, "GT_RANKED", "FT_WILD"))
        self.assertEqual((entry["first_player"], entry["local_player"], entry["winner"], entry["local_won"]),
                         (1, 1, 1, True))
        self.assertEqual([entry["players"][n]["class"] for n in ("1", "2")], ["WARLOCK", "MAGE"])   # HERO_07、HERO_08
        self.assertEqual((entry["steps"], entry["turns"]), (5, 3))
        self.assertEqual(entry["decisions"], {"option": 1, "end_turn": 2, "hand_action": 0, "choice": 0, "mulligan_keep": 1})
        self.assertEqual(entry["plays"], {"1": {"TSC_908": 1}, "2": {"CS2_168": 1}})   # 对手只走了一个回合
        for card in ("TSC_908", "WW_441", "HERO_07", "HERO_07bp", "LOOT_017", base.COIN):
            self.assertIn(card, entry["cards"], card)
        self.assertNotIn("HAND", entry["cards"])                                  # 区域、类型不是卡牌 ID
        self.assertNotIn("replay", entry)
        self.assertEqual(entry["log"], f"logs/game-{SESSION}-01.log")

    def test_each_recorded_game_keeps_a_trimmed_log_without_noise_or_names(self):
        """成了记录的局在 logs/ 下留一份裁开的日志: 只留 GameState 的行(别的记录器、任务清单里的重复行是噪音),
        玩家名换成 Player1、Player2, 账号清零; 从这份日志转出来的记录和从原日志转出来的一样。跳过的局、战棋的局不留。"""
        noise = ("D 10:00:00.0000000 PowerTaskList.DebugPrintPower() - TAG_CHANGE Entity=%s tag=ZONE value=HAND\n" % base.ANN,
                 "D 10:00:00.0000001 Zone.DebugPrintZone() - loading\n",
                 "D 10:00:00.0000002 PowerProcessor.DoTaskListForCard() - id=5\n")
        whole = mirror_log().splitlines(True)
        (self.logs / base.SESSION_DIR).mkdir(parents=True)
        (self.logs / base.SESSION_DIR / "Power.log").write_text(
            noise[1] + "".join(noise[i % 3] + line for i, line in enumerate(whole)), encoding="utf-8")
        clean = self._session("Hearthstone_2026_12_10_13_00_00")                 # 对照: 同一局, 没有噪音行
        self._session("Hearthstone_" + LATER, mirror_log(offer=(1,)))            # 不成记录的局
        self._session("Hearthstone_2026_12_10_12_00_00", mirror_log(mode=("GT_BATTLEGROUNDS", "FT_WILD")))
        self._main("update", self.store, "--logs", self.logs)
        logs = self.store / "logs"
        self.assertEqual(sorted(p.name for p in logs.iterdir()),
                         [f"game-{SESSION}-01.log", "game-2026_12_10_13_00_00-01.log"])
        text = (logs / f"game-{SESSION}-01.log").read_text(encoding="utf-8")
        self.assertEqual(text.count("CREATE_GAME"), 1)
        for line in text.splitlines():
            self.assertIn("GameState.", line)
            self.assertNotIn("PowerTaskList", line)
            self.assertNotIn("Zone.", line)
        for needle in (base.ANN, base.BOB, "#1111", "#2222", "hi=1 lo=2", "hi=3 lo=4"):
            self.assertNotIn(needle, text, needle)
        for needle in ("PlayerID=1, PlayerName=Player1", "PlayerID=2, PlayerName=Player2",
                       "GameAccountId=[hi=0 lo=0]", "Player=Player1", "Player=Player2"):
            self.assertIn(needle, text, needle)
        # 裁开、换代号之后的日志转出来的记录, 和直接从原日志转出来的一样(会话名除外)
        def record(path, session):
            return replay.build(*next(iter(replay.read_log(path))), session, 1)
        from_trimmed = store_tool.load_json(self.store / "records" / f"game-{SESSION}-01.json", None)
        from_trimmed["source"]["session"] = "x"
        from_original = record(self.logs / base.SESSION_DIR / "Power.log", "x")
        without_noise = record(clean, "x")
        self.assertEqual(from_trimmed, from_original)
        self.assertEqual(from_trimmed, without_noise)
        sessions = self._json("sessions.json")
        self.assertEqual(sessions[LATER]["skipped"], {"no_mulligan_for_both": 1})
        self.assertEqual(sessions["2026_12_10_12_00_00"]["skipped"], {"battlegrounds": 1})

    def test_engine_answers_and_replay_results_join_the_index_and_survive_a_rebuild(self):
        """模拟器的回答(--cards)和检查结果(--replay-report)并进索引; 之后只重写索引, 这两栏还在。"""
        self._session()
        self._main("update", self.store, "--logs", self.logs)
        ids = store_tool.Store(self.store).card_ids()
        answer = self.tmp_path / "answer.txt"
        answer.write_text("".join(f"{card}\timplemented\t-\n" for card in ids + ["ZZZ_000"])
                          .replace("TSC_908\timplemented\t-\n", "TSC_908\timplemented\tNEUTRAL 1 MINION\n")
                          .replace("WW_441\timplemented\t-\n", "WW_441\tno-behaviour\tWARLOCK 3 SPELL\n")
                          .replace("ZZZ_000\timplemented\t-\n", "ZZZ_000\tmissing\n"), encoding="utf-8")
        out = self._main("cards", self.store, "--support", answer)
        self.assertEqual([line for line in out.splitlines() if line.startswith("#")],
                         ["# implemented", "# no-behaviour", "# missing", "# not asked"])
        self.assertEqual(out.split("# no-behaviour\n")[1].split("\n")[0], "WW_441")
        entry = self._json("index.json")["entries"][0]
        self.assertEqual((entry["cards_engine_lacks"], entry["cards_unasked"]), (["WW_441"], 0))
        report = self.tmp_path / "report.json"
        report.write_text(json.dumps({"format": store_tool.REPORT_FORMAT, "generated": "2026-12-13T10:00:00",
                                      "records": [{"file": f"game-{SESSION}-01.json", "stage": "step",
                                                   "stepsCompared": 4, "stepsMatched": 3, "firstMismatchStep": 3,
                                                   "firstMismatchTurn": 2, "details": ["p1.deck engine 22 vs record 21"],
                                                   "missingCards": ["SCH_147"], "blankCards": ["WW_441"],
                                                   "notes": ["a", "b"]}]}) + "\n", encoding="utf-8")
        self._main("index", self.store, "--replay-report", report)
        index = self._json("index.json")
        replayed = index["entries"][0]["replay"]
        self.assertEqual((replayed["fully_matched"], replayed["steps_compared"], replayed["first_mismatch_step"]),
                         (False, 4, 4))                                # 报告里从 0 数, 索引里从 1 数
        self.assertEqual((replayed["missing_cards"], replayed["blank_cards"], replayed["notes"]),
                         (["SCH_147"], ["WW_441"], 2))
        self.assertEqual(index["replay"], {"checked": 1, "fully_matched": 0, "steps": 5, "steps_compared": 4})
        self.assertTrue((self.store / "checks" / "replay-2026-12-13T10-00-00.json").is_file())
        self._main("index", self.store)                                 # 只重写: 两栏都还在
        entry = self._json("index.json")["entries"][0]
        self.assertEqual(entry["replay"], replayed)
        self.assertEqual(entry["cards_engine_lacks"], ["WW_441"])
        with self.assertRaises(SystemExit):
            store_tool.main(["index", str(self.store), "--replay-report", str(answer)])

    def test_cards_prints_one_id_per_line(self):
        self._session()
        self._main("update", self.store, "--logs", self.logs)
        out = self._main("cards", self.store)
        self.assertEqual(out.splitlines(), sorted(set(out.splitlines())))
        self.assertIn("TSC_908", out.splitlines())
        self.assertEqual(self._json("index.json")["cards"]["asked"], 0)    # 没给回答: cards 一节是空的
