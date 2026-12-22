"""对手池(metapool): 页面解析、按顺序配对、筛选优先级与去重、近似卡池; 卡组代码纯解码。

卡组代码用 LEB128 手搓(保留字节 0 / 版本 1 / 格式 1 狂野 / 英雄 / 单张 / 双张), 不依赖真实牌表;
页面片段照 2026-12-08 的 HSMonk 结构缩写(行里没有代码, 代码在页面底部的数据块里)。
"""
import base64
import json
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "tools"))

from league import metapool  # noqa: E402
from league.cards import CardDB, decode_deck_code  # noqa: E402

from league_case import LeagueCase  # noqa: E402


def _varint(n: int) -> bytes:
    out = bytearray()
    while True:
        b = n & 0x7F
        n >>= 7
        out.append(b | (0x80 if n else 0))
        if not n:
            return bytes(out)


def _wild_code(hero: int, doubles: list[int]) -> str:
    """格式: 保留字节 0 / 版本 1 / 格式 1(狂野) / 英雄 / 单张段 / 双张段(只写编号, 张数隐含 2) /
    多张段 / 替补标记 0。"""
    out = bytearray([0, 1, 1]) + _varint(1) + _varint(hero) + _varint(0) + _varint(len(doubles))
    for dbf in doubles:
        out += _varint(dbf)
    return base64.b64encode(bytes(out) + b"\0").decode()


def _carddb(tmp_path, dbfs) -> CardDB:
    p = tmp_path / "cards.json"
    p.write_text(json.dumps([{"id": f"T_{d}", "name": f"卡{d}", "dbfId": d, "cost": 1,
                              "type": "MINION", "set": "TEST"} for d in dbfs]), encoding="utf-8")
    return CardDB(p)


# ---------- deckcode 纯解码 ----------


# ---------- 页面解析 ----------


_META = """
<div>Updated Dec 8, 2026, 1:59 AM · Weekly report</div>
<p>314,892 ranked games</p>
<a class="arch-card x" href="/meta/wild/shadow-priest"><span>57%</span><span>Shadow Priest</span>
  <span>Priest</span><span>10%</span><span>·</span><span>30,807 games</span></a>
<a class="arch-card x" href="/meta/wild/cta-paladin"><span>55%</span><span>Cta Paladin</span>
  <span>Paladin</span><span>&lt;1%</span><span>·</span><span>479 games</span></a>
"""


_CODES = [_wild_code(637, [20000 + i for i in range(15)]),
          _wild_code(637, [21000 + i for i in range(15)])]


def _row(name: str, slug: str, games: int) -> str:
    return (f'<li><details class="group rounded-xl"><summary class="flex">'
            f'<img src="/cards/img/tiles/HERO_09.webp" alt=""><span>{name}</span><span>Warlock</span>'
            f'<span>{games:,} games</span><span>◆</span><span>6,220</span><span>◆</span>'
            f'<span>6,220</span><span>58%</span><a href="/meta/wild/{slug}">meta</a>'
            f'<a href="/decks/wild?rank=legend">Legend</a></summary></details></li>')


def _payload(items) -> str:
    """页面底部的数据块: 每条 '### 名\\n…代码…\\n# Deck from HSMonk: https:\\/\\/…'(斜杠转义)。"""
    chunks = []
    for name, code, did in items:
        text = f"### {name}\\n# Class: Warlock\\n#\\n{code}\\n#\\n# Deck from HSMonk: https://hsmonk.com/decks/{did}"
        chunks.append(f'{len(chunks)}:["cf:T572,"' + text.replace("/", "\\/") + '"]')
    return "(self.__next_f.push(" + ");self.__next_f.push(".join(chunks) + "));"


def _page(rows: list[str], items) -> str:
    return "<html><ul>" + "".join(rows) + "</ul><script>" + _payload(items) + "</script></html>"


# ---------- 组装对手池 ----------


class MetaPoolTests(LeagueCase):
    def test_decode_identifies_cards_by_id_and_reports_unmapped(self):
        """卡牌一律以卡牌 ID 识别(卡组代码里只有 dbfId, 解码时换成 ID); 与 from_code 同一口径,
        但保留 dbf 作辅助字段, 映射不到的 dbfId 上报而不是静默跳过。"""
        doubles = [20000 + i for i in range(15)]
        db = _carddb(self.tmp_path, [637] + doubles[:-1])       # 故意缺最后一张
        deck = decode_deck_code(_wild_code(637, doubles), db)
        assert deck["format"] == 1 and deck["hero_ids"] == ["T_637"] and deck["hero_dbfs"] == [637]
        assert deck["card_count"] == 28 and len(deck["cards"]) == 14
        assert deck["unmapped"] == [doubles[-1]]
        assert deck["cards"][0] == {"id": f"T_{doubles[0]}", "count": 2, "name": f"卡{doubles[0]}",
                                    "set": "TEST", "cost": 1, "type": "MINION", "dbf": doubles[0]}
        assert [c["id"] for c in deck["cards"]] == sorted(c["id"] for c in deck["cards"])

    def test_decode_sideboard_is_keyed_by_owner_id(self):
        """副牌组(乐队经理选的牌、奇利亚斯的模块): 代码里是 (卡牌 dbfId, 张数, 拥有者 dbfId),
        解码成 拥有者卡牌 ID → [{id, count}]; 映射不到的进 unmapped。"""
        doubles = [20000 + i for i in range(15)]
        body = bytearray([0, 1, 1]) + _varint(1) + _varint(637) + _varint(0) + _varint(len(doubles))
        for dbf in doubles:
            body += _varint(dbf)
        body += _varint(0) + bytes([1])                     # 多张段为空; 有副牌组: 单张段 / 双张段 / 多张段
        body += _varint(1) + _varint(30001) + _varint(40001)
        body += _varint(1) + _varint(30002) + _varint(40001)
        body += _varint(1) + _varint(59999) + _varint(1) + _varint(40002)
        db = _carddb(self.tmp_path, [637] + doubles + [30001, 30002, 40001, 40002])
        deck = decode_deck_code(base64.b64encode(bytes(body)).decode(), db)
        assert deck["sideboard"] == {"T_40001": [{"id": "T_30001", "count": 1},
                                                 {"id": "T_30002", "count": 2}]}
        assert deck["unmapped"] == [59999]

    def test_http_get_requests_gzip_and_decompresses(self):
        """urllib 默认不要求压缩: 牌表库一页裸传 1.6 MB 要十几秒。要求 gzip, 收到压缩体要解压。"""
        import gzip
        import io
    
        seen = {}
    
        class Resp(io.BytesIO):
            headers = {"Content-Encoding": "gzip"}
    
            def __enter__(self):
                return self
    
            def __exit__(self, *exc):
                return False
    
        def fake_urlopen(req, timeout):
            seen["enc"] = req.get_header("Accept-encoding")
            return Resp(gzip.compress("<html>x</html>".encode()))
    
        self.monkeypatch.setattr(metapool.urllib.request, "urlopen", fake_urlopen)
        assert metapool.http_get("https://example.invalid/p") == "<html>x</html>"
        assert seen["enc"] == "gzip"

    def test_cached_get_fetches_each_url_once(self):
        """调试解析逻辑用的缓存: 第二次同一 URL 不再抓, 并留下来源文件。"""
        calls = []
    
        def get(url: str) -> str:
            calls.append(url)
            return f"page {url}"
    
        self.monkeypatch.setattr(metapool, "http_get", get)
        get = metapool.cached_get(self.tmp_path / "cache")
        assert get("https://a") == get("https://a") == "page https://a"
        assert calls == ["https://a"]
        assert [p.read_text(encoding="utf-8") for p in (self.tmp_path / "cache").glob("*.url")] == ["https://a"]

    def test_parse_meta_reads_every_archetype_card(self):
        meta = metapool.parse_meta(_META)
        assert meta["updated"] == "Dec 8, 2026, 1:59 AM"
        assert meta["total_games"] == 314892
        a, b = meta["archetypes"]
        assert (a["slug"], a["name"], a["card_class"], a["games"], a["share"], a["win_rate"]) == (
            "shadow-priest", "Shadow Priest", "Priest", 30807, 0.10, 57)
        assert (b["slug"], b["share"], b["card_class"]) == ("cta-paladin", None, "Paladin")

    def test_parse_meta_fails_loudly_on_unknown_page(self):
        """一张原型都解析不出来 = 页面结构变了: 报错, 而不是产出空对手池。"""
        with self.assertRaises(ValueError):
            metapool.parse_meta("<html>maintenance</html>")

    def test_parse_listing_page_pairs_rows_with_codes_by_order(self):
        """行里没有代码: 第 i 行配数据块里第 i 条; 行名是带 with 后缀的版本名。"""
        page = _page([_row("Boarlock", "boarlock", 4492),
                      _row("Boarlock with Chronoclaws", "boarlock", 3659)],
                     [("Boarlock", _CODES[0], "953d43b55ac7"), ("Boarlock", _CODES[1], "048035783c61")])
        rows = metapool.parse_listing_page(page)
        assert [(r["name"], r["base_name"], r["games"], r["win_rate"], r["slug"], r["filter"])
                for r in rows] == [("Boarlock", "Boarlock", 4492, 58, "boarlock", "default"),
                                   ("Boarlock with Chronoclaws", "Boarlock", 3659, 58, "boarlock",
                                    "default")]
        assert [r["code"] for r in rows] == _CODES
        assert [r["deck_id"] for r in rows] == ["953d43b55ac7", "048035783c61"]

    def test_parse_listing_page_refuses_a_broken_pairing(self):
        """行名与数据块名字对不上 = 配对前提破了; 抛错, 不把代码安到错的牌表上。"""
        page = _page([_row("Boarlock", "boarlock", 4492), _row("Boarlock with X", "boarlock", 3659)],
                     [("Miracle Druid", _CODES[0], "a" * 12), ("Pirate Warrior", _CODES[1], "b" * 12)])
        with self.assertRaises(ValueError):
            metapool.parse_listing_page(page)

    def test_parse_listing_page_survives_one_unreadable_row(self):
        """一行解析失败(这里是没有 games 字样)会让按行号配对整体错位; 按名字对齐后其余行照常配上。"""
        broken = ('<li><details class="group"><summary>sponsored deck — no games column</summary></details></li>')
        page = _page([broken, _row("Boarlock", "boarlock", 4492),
                      _row("Boarlock with Chronoclaws", "boarlock", 3659)],
                     [("Boarlock", _CODES[0], "a" * 12), ("Boarlock", _CODES[1], "b" * 12)])
        rows = metapool.parse_listing_page(page)
        assert [(r["name"], r["deck_id"]) for r in rows] == [
            ("Boarlock", "a" * 12), ("Boarlock with Chronoclaws", "b" * 12)]
        assert [r["code"] for r in rows] == _CODES

    def test_parse_listing_page_keeps_a_12_char_deck_id(self):
        """牌表编号固定 12 位; 牌表文本落在数据段末尾时后面紧跟下一段的行号("183:[ …"),
        行号不是编号。其余形态不猜(留空)。"""
        def page(tail: str) -> str:
            text = f"### Boarlock\\n# Class: Warlock\\n{_CODES[0]}\\n#\\n" \
                   f"# Deck from HSMonk: https://hsmonk.com/decks/953d43b55ac7{tail}"
            payload = '(self.__next_f.push(0:["cf:T572,"' + text.replace("/", "\\/") + '"]));'
            return "<html><ul>" + _row("Boarlock", "boarlock", 4492) + "</ul><script>" + payload + "</script>"
    
        rows = metapool.parse_listing_page(page('\\",\\"label\\":\\"Copy'))
        assert rows[0]["deck_id"] == "953d43b55ac7"
        rows = metapool.parse_listing_page(page('183:["$","div",null,{'))
        assert rows[0]["deck_id"] == "953d43b55ac7"
        rows = metapool.parse_listing_page(page('abc\\",\\"x'))
        assert rows[0]["deck_id"] is None and rows[0]["code"] == _CODES[0]

    def test_parse_guide_tiles_dedupes_and_unescapes(self):
        html = ('<button class="card-tile" data-card-name="Call to Arms"></button>'
                '<button class="card-tile" data-card-name="Nerub&#x27;ar Weblord"></button>'
                '<button class="card-tile" data-card-name="Call to Arms"></button>')
        assert metapool.parse_guide_tiles(html) == ["Call to Arms", "Nerub'ar Weblord"]

    def test_build_pool_orders_filters_dedupes_and_falls_back_to_card_pool(self):
        """默认榜优先并按卡组代码去重(跨榜单同一副牌只留一条, 用默认榜的口径); 补档(legend)的版本
        share 记 None; 三档都没牌表的原型取详情页卡池(英文名换成卡牌 ID); 映射不到的 dbfId 汇总到顶层。"""
        a1 = _wild_code(637, [20000 + i for i in range(15)])
        a2 = _wild_code(637, [20000 + i for i in range(14)] + [20015])
        b1 = _wild_code(637, [20000 + i for i in range(14)] + [29999])      # 29999 不在卡表
        empty = "<html></html>"
        L = metapool.LIST_URL
        deck_dbfs = [20000 + i for i in range(16)]
        pages = {
            metapool.META_URL: _META,
            f"{L}?page=1": _page([_row("Shadow Priest", "shadow-priest", 200),
                                  _row("Shadow Priest", "shadow-priest", 600)],
                                 [("Shadow Priest", a2, "a" * 12), ("Shadow Priest", a1, "1" * 12)]),
            f"{L}?page=2": _page([_row("Shadow Priest", "shadow-priest", 600)],
                                 [("Shadow Priest", a1, "1" * 12)]),         # 同一副: 不重复计
            f"{L}?rank=legend&page=1": _page([_row("Shadow Priest with Pip", "shadow-priest", 150),
                                              _row("Shadow Priest", "shadow-priest", 400)],
                                             [("Shadow Priest", b1, "b" * 12), ("Shadow Priest", a1, "c" * 12)]),
            f"{L}?rank=legend&page=2": empty,
            f"{L}?rank=legend&period=past-20&page=1": empty,
            f"{L}?rank=legend&period=past-20&page=2": empty,
            f"{metapool.META_URL}/cta-paladin": ('<button data-card-name="Call to Arms"></button>'
                                                 '<button data-card-name="Made Up Card"></button>'),
            metapool.ENUS_CARDS_URL: json.dumps([{"id": "CS2_931", "name": "Call to Arms"}]),
        }
    
        def get(url: str) -> str:
            assert url in pages, f"unexpected url {url}"
            return pages[url]
    
        db = _carddb(self.tmp_path, [637] + deck_dbfs)
        pool = metapool.build_pool(db, per_class=1, pages=2, http_get=get)
    
        sp, cta = pool["archetypes"]
        assert (sp["slug"], sp["games"], sp["share_all"], sp["share_class"], sp["win_rate"]) == (
            "shadow-priest", 30807, round(30807 / 314892, 4), 1.0, 57)
        assert [(v["deck_id"], v["games"], v["share"], v["filter"]) for v in sp["versions"]] == [
            ("1" * 12, 600, round(600 / 30807, 4), "default"),
            ("a" * 12, 200, round(200 / 30807, 4), "default"),
            ("b" * 12, 150, None, "legend")]
        assert sp["listed_games"] == 800 and sp["coverage"] == round(800 / 30807, 3)
        assert sp["card_ids"] == [f"T_{d}" for d in deck_dbfs]
        assert [v["card_count"] for v in sp["versions"]] == [30, 30, 28]   # 补档那版有 1 张映射不到
        assert sp["versions"][2]["unmapped"] == [29999]
    
        assert cta["versions"] == [] and cta["listed_games"] is None and cta["coverage"] is None
        assert cta["approx_source"] == metapool.APPROX_SOURCE
        assert cta["card_ids"] == ["CS2_931"]                 # 详情页上换不到 ID 的是衍生物, 不取
        assert cta["approx_unresolved"] == ["Made Up Card"]
        assert sp["approx_source"] is None and sp["approx_unresolved"] == []
        assert pool["schema"] == metapool.SCHEMA and pool["unmapped"] == [29999]
        assert pool["source"]["meta_updated"] == "Dec 8, 2026, 1:59 AM"
        assert pool["source"]["total_games"] == 314892

    def test_write_pool_round_trips(self):
        pool = {"schema": 1, "archetypes": [], "unmapped": [], "source": {"x": "中文"}}
        out = metapool.write_pool(pool, self.tmp_path / "league" / "pool.json")
        assert json.loads(out.read_text(encoding="utf-8")) == pool
        assert not out.with_name(out.name + ".tmp").exists()


# ---------- 从 hsmonk 存档扩池 ----------


class ArchiveExpandTests(LeagueCase):
    """expand_from_archive: 收录口径(近似原型不进)、可玩性闸、代码恢复、职业候选上限。"""

    IMPL = {f"T_{d}": True for d in [637] + [20000 + i for i in range(14)]}

    def _archive(self, *, good_tiles=28, extra_slugs=()) -> Path:
        """存档目录: 一个可收录的原型(new-arch) + 一个被闸剔光的(blocked-arch) + 指定的其他页。"""
        good = _wild_code(637, [20000 + i for i in range(14)])              # 14×2, 全部已实现
        blocked = _wild_code(637, [20000 + i for i in range(14)] + [20014])  # T_20014 未实现
        dir_ = self.tmp_path / "hsmonk"

        def page(slug: str, lists: list[dict]) -> dict:
            rows = [{"name": f"{slug} v{i}", "games": row["games"], "win_rate": 55,
                     "deck_url": f"https://hsmonk.com/decks/{row['id']}", "deck_code": "AAEB截断",
                     "cards": [{"name": f"T{d}", "count": 2} for d in row["tiles"]]}
                    for i, row in enumerate(lists)]
            return {"slug": slug, "meta": {"name": slug.replace("-", " ").title(), "player_class": "Priest",
                                           "win_rate": 57},
                    "lists": rows}

        pages = {
            "new-arch": page("new-arch", [{"id": "a" * 12, "games": 500, "code": good,
                                           "tiles": list(range(good_tiles // 2))}]),
            "blocked-arch": page("blocked-arch", [{"id": "b" * 12, "games": 300, "code": blocked,
                                                   "tiles": list(range(15))}]),
            "approx-arch": page("approx-arch", []),                       # 页里没有成型牌表
            "gone-arch": page("gone-arch", [{"id": "c" * 12, "games": 100, "code": good,
                                             "tiles": list(range(14))}]),  # 抓取失败名单里的
        }
        for slug in extra_slugs:
            pages[slug] = page(slug, [{"id": ("d" + slug[:5]).ljust(12, "0"), "games": 100, "code": good,
                                       "tiles": list(range(14))}])
        dir_.mkdir()
        codes = {"a" * 12: good, "b" * 12: blocked, "c" * 12: good}
        for slug in extra_slugs:
            codes[("d" + slug[:5]).ljust(12, "0")] = good
        (dir_ / "_index.json").write_text(json.dumps({"failed": ["gone-arch | Error: HTTP 404"]}), encoding="utf-8")
        overview = [{"slug": "new-arch", "cls": "Priest", "games": 5000},
                    {"slug": "blocked-arch", "cls": "Priest", "games": 3000},
                    {"slug": "approx-arch", "cls": "Priest", "games": 100}]
        overview += [{"slug": s, "cls": "Priest", "games": 100} for s in extra_slugs]
        (dir_ / "_overview.json").write_text(json.dumps({"archetypes": overview}), encoding="utf-8")
        for slug, rec in pages.items():
            (dir_ / f"{slug}.json").write_text(json.dumps(rec), encoding="utf-8")
            body = "".join(
                f'### T\\n#\\n{code}\\n#\\n# To use this deck\\n'
                f'# Deck from HSMonk: https:\\/\\/hsmonk.com\\/decks\\/{did}6b:[\\"$\\"]'
                for did, code in codes.items())
            (dir_ / "raw").mkdir(exist_ok=True)
            (dir_ / "raw" / f"{slug}.html").write_text(
                f"<script>self.__next_f.push(1)</script><script>{body}</script>", encoding="utf-8")
        return dir_

    def _carddb(self) -> CardDB:
        return _carddb(self.tmp_path, [637] + [20000 + i for i in range(16)])

    def _pool(self, *archetypes: dict) -> dict:
        return {"schema": 2, "source": {"total_games": 100000}, "archetypes": list(archetypes), "unmapped": []}

    def test_expand_adds_playable_archetype_with_pool_share_fields(self):
        """可收录的原型带上 build_pool 同款字段; 页 JSON 里的截断 deck_code 不认, 代码取自原始页数据块
        (编号后面紧跟十六进制行号也要接得上); share_all 用池文件的总局数, share_class 用存档该职业
        局数和, 版本 share 用该版本对局 / 原型对局。"""
        db = self._carddb()
        pool = self._pool({"slug": "shadow-priest", "name": "Shadow Priest", "card_class": "Priest",
                           "games": 1, "share_all": 0.0001, "share_class": None, "win_rate": None,
                           "listed_games": None, "coverage": None, "versions": [], "card_ids": [],
                           "approx_source": None, "approx_unresolved": []})
        report = metapool.expand_from_archive(pool, self._archive(), db, self.IMPL)
        assert [a["slug"] for a in pool["archetypes"]] == ["shadow-priest", "new-arch"]
        assert len(report["added"]) == 1 and report["added"][0]["slug"] == "new-arch"
        a = pool["archetypes"][1]
        assert (a["slug"], a["name"], a["card_class"], a["games"], a["win_rate"]) == (
            "new-arch", "New Arch", "Priest", 5000, 57)
        assert a["share_all"] == 0.05 and a["share_class"] == round(5000 / 8100, 4)   # 8100 = 存档 Priest 局数和
        assert a["listed_games"] == 500 and a["coverage"] == 0.1
        assert a["approx_source"] is None and a["card_ids"] == sorted(a["card_ids"])
        assert a["card_ids"][0] == "T_20000" and len(a["card_ids"]) == 14   # card_ids 不含英雄(build_pool 同款)
        v = a["versions"][0]
        assert (v["deck_id"], v["name"], v["base_name"], v["games"], v["share"], v["win_rate"],
                v["filter"]) == ("a" * 12, "new-arch v0", "new-arch v0", 500, 0.1, 55, "default")
        assert v["url"] == f"https://hsmonk.com/decks/{'a' * 12}" and v["code"].startswith("AAEB")
        assert v["card_count"] == 28 and v["unmapped"] == [] and v["hero_ids"] == ["T_637"]
        assert pool["unmapped"] == []
        # 跳过的三类各就各位
        reasons = {s["slug"]: s["reason"] for s in report["skipped"]}
        assert reasons == {"approx-arch": "no-deck-lists", "gone-arch": "fetch-failed",
                           "blocked-arch": "all-decks-unplayable"}

    def test_expand_drops_unimplemented_deck_and_reports_missing_ids(self):
        """牌表里有一张未实现(或引擎表没有)的卡整副剔; 报告带缺卡清单; 剔光的原型整个不进。"""
        db = self._carddb()
        pool = self._pool()
        report = metapool.expand_from_archive(pool, self._archive(), db, self.IMPL)
        assert [a["slug"] for a in pool["archetypes"]] == ["new-arch"]
        assert len(report["dropped"]) == 1
        assert report["dropped"][0]["deck_id"] == "b" * 12
        assert report["dropped"][0]["missing"] == ["T_20014"]

    def test_expand_rejects_tile_count_mismatch(self):
        """代码解出的张数对不上页里卡牌清单的合计 = 配对错了: 整副剔, 不猜。"""
        db = self._carddb()
        pool = self._pool()
        report = metapool.expand_from_archive(pool, self._archive(good_tiles=27), db, self.IMPL)
        assert pool["archetypes"] == []
        assert report["dropped"][0]["missing"] == ["code:tile-count 28 != 26"]
        assert [s["reason"] for s in report["skipped"] if s["slug"] == "new-arch"] == ["all-decks-unplayable"]

    def test_expand_enforces_the_per_class_candidate_cap(self):
        """一个职业最多 max_candidates 个原型(引擎 Archetypes.Load 的闸): 收满后按出场局数舍弃,
        候选按局数从多到少收。"""
        db = self._carddb()
        full = [{"slug": f"p{i}", "name": f"P{i}", "card_class": "Priest", "games": 0, "versions": []}
                for i in range(8)]
        pool = self._pool(*full)
        report = metapool.expand_from_archive(pool, self._archive(), db, self.IMPL)
        assert [a["slug"] for a in pool["archetypes"] if a["slug"].startswith("p")] == [f"p{i}" for i in range(8)]
        assert [s["slug"] for s in report["skipped"] if s["reason"] == "class-cap"] == ["new-arch"]

    def test_expand_skips_slugs_already_in_the_pool(self):
        """已在池里的 slug 跳过(往现成原型追版本走 owner-lists 那条路)。"""
        db = self._carddb()
        pool = self._pool({"slug": "new-arch", "name": "New Arch", "card_class": "Priest", "games": 0,
                           "versions": []})
        report = metapool.expand_from_archive(pool, self._archive(), db, self.IMPL)
        assert len(pool["archetypes"]) == 1 and pool["archetypes"][0]["versions"] == []
        assert [s["reason"] for s in report["skipped"] if s["slug"] == "new-arch"] == ["already-in-pool"]
