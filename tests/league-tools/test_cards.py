"""卡表更新(tools/league/cards.py): 精简字段、逐字节比较、原子落盘、坏数据不落盘、下载重试。"""
import json
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "tools"))

from league import cards as cardupdate  # noqa: E402
from league.cards import check_and_update, download_cards, slim_cards  # noqa: E402

from league_case import LeagueCase  # noqa: E402


# ================= 精简 =================


# ================= 比较 + 原子落盘 =================

def _serialize(cards) -> bytes:
    return json.dumps(slim_cards(cards), ensure_ascii=False,
                      separators=(",", ":")).encode("utf-8")


# ================= 下载重试 =================

class _Resp:
    """最小 urlopen 替身: 首块给 payload, 第二块给 b""(EOF)。"""

    def __init__(self, payload: bytes):
        self._payload, self._read = payload, False

    def read(self, n=-1):
        if self._read:
            return b""
        self._read = True
        return self._payload

    def __enter__(self):
        return self

    def __exit__(self, *a):
        return False


class CardTableTests(LeagueCase):
    def test_slim_cards_keeps_only_keep_fields(self):
        raw = [{"id": "CS2_231", "name": "火冲", "cost": 2, "type": "HERO_POWER",
                "dbfId": 673, "text": "造成\n2 点伤害", "cardClass": "MAGE",
                "extra": "上游新字段, 不入库", "mechanics": None}]
        slim = slim_cards(raw)
        assert set(slim[0]) <= set(cardupdate.KEEP)
        assert "extra" not in slim[0]
        assert "mechanics" not in slim[0]          # 值为 None 的字段剔除
        assert slim[0]["id"] == "CS2_231"

    def test_slim_cards_keeps_stats_for_play_ai_and_simulator(self):
        """随从攻防(play_ai 读)、种族、可收藏/传说、多职业、符文、超载、法强都要留下:
        模拟器的卡牌定义从这张卡表生成, 少一项那边就对不上。"""
        raw = [{"id": "END_004", "name": "愤怒残魂", "cost": 7, "type": "MINION", "dbfId": 121058,
                "attack": 5, "health": 4, "race": "DEMON", "races": ["UNDEAD", "DEMON"],
                "classes": ["DEATHKNIGHT", "DEMONHUNTER"], "collectible": True, "rarity": "COMMON"},
               {"id": "X", "name": "甲", "type": "SPELL", "dbfId": 1, "cardClass": "MAGE",
                "overload": 2, "spellDamage": 1, "armor": 5, "heroPowerDbfId": 9, "elite": True,
                "runeCost": {"blood": 1, "frost": 2, "unholy": 0}}]
        a, b = slim_cards(raw)
        assert (a["attack"], a["health"], a["race"], a["races"], a["classes"], a["collectible"]) == (
            5, 4, "DEMON", ["UNDEAD", "DEMON"], ["DEATHKNIGHT", "DEMONHUNTER"], True)
        assert "cardClass" not in a and "elite" not in a          # 没有(非 None 之外的缺省)就不造
        assert (b["overload"], b["spellDamage"], b["armor"], b["heroPowerDbfId"], b["elite"]) == (
            2, 1, 5, 9, True)
        assert b["runeCost"] == {"blood": 1, "frost": 2, "unholy": 0}

    def test_check_and_update_same_no_write(self):
        """内容相同: 不写盘(字节不变、无 .tmp 残留), changed=False。"""
        data = [{"id": "CS2_231", "name": "火冲"}, {"id": "HERO_01", "name": "吉安娜"}]
        p = self.tmp_path / "cards.zh.json"
        old = _serialize(data)
        p.write_bytes(old)
        self.monkeypatch.setattr(cardupdate, "download_cards", lambda *a, **k: data)
    
        res = check_and_update(p)
        assert res == {"changed": False, "old_count": 2, "new_count": 2}
        assert p.read_bytes() == old
        assert not list(self.tmp_path.glob("*.tmp"))

    def test_check_and_update_different_replaces_atomically(self):
        """内容不同: 原子替换(盘上是新内容, 无 .tmp 残留), 计数如实。"""
        old_data = [{"id": "A", "name": "旧卡"}]
        new_data = [{"id": "A", "name": "旧卡"}, {"id": "B", "name": "新卡"}]
        p = self.tmp_path / "cards.zh.json"
        p.write_bytes(_serialize(old_data))
        self.monkeypatch.setattr(cardupdate, "download_cards", lambda *a, **k: new_data)
    
        res = check_and_update(p)
        assert res == {"changed": True, "old_count": 1, "new_count": 2}
        assert json.loads(p.read_bytes().decode("utf-8")) == slim_cards(new_data)
        assert not list(self.tmp_path.glob("*.tmp"))

    def test_check_and_update_bad_payload_no_write(self):
        """坏数据(非 JSON 数组)不落盘: 异常上抛, 盘上文件分毫不动, 无 .tmp。"""
        p = self.tmp_path / "cards.zh.json"
        old = _serialize([{"id": "A", "name": "旧卡"}])
        p.write_bytes(old)
        self.monkeypatch.setattr(cardupdate, "download_cards", lambda *a, **k: {"oops": 1})
    
        with self.assertRaises(ValueError):
            check_and_update(p)
        assert p.read_bytes() == old
        assert not list(self.tmp_path.glob("*.tmp"))

    def test_check_and_update_download_failure_no_write(self):
        """下载失败(异常)不落盘: 异常上抛, 现有文件原样保留。"""
        p = self.tmp_path / "cards.zh.json"
        old = _serialize([{"id": "A", "name": "旧卡"}])
        p.write_bytes(old)
    
        def boom(*a, **k):
            raise RuntimeError("网络中断")
    
        self.monkeypatch.setattr(cardupdate, "download_cards", boom)
        with self.assertRaises(RuntimeError):
            check_and_update(p)
        assert p.read_bytes() == old
        assert not list(self.tmp_path.glob("*.tmp"))

    def test_check_and_update_missing_file_creates(self):
        data = [{"id": "A", "name": "甲"}, {"id": "B", "name": "乙"}]
        self.monkeypatch.setattr(cardupdate, "download_cards", lambda *a, **k: data)
        res = check_and_update(self.tmp_path / "sub" / "cards.zh.json")   # 父目录也不存在
        assert res == {"changed": True, "old_count": 0, "new_count": 2}
        assert (self.tmp_path / "sub" / "cards.zh.json").exists()

    def test_check_and_update_corrupt_existing_self_heals(self):
        """现有文件损坏(半包/手改坏): old_count 宽容记 0, 字节比较触发覆盖自愈。"""
        p = self.tmp_path / "cards.zh.json"
        p.write_bytes(b'{"truncated": tru')        # 坏 JSON
        self.monkeypatch.setattr(cardupdate, "download_cards",
                            lambda *a, **k: [{"id": "A", "name": "甲"}])
        res = check_and_update(p)
        assert res == {"changed": True, "old_count": 0, "new_count": 1}
        assert json.loads(p.read_bytes().decode("utf-8")) == [{"id": "A", "name": "甲"}]

    def test_download_cards_retries_then_succeeds(self):
        """前两次尝试网络错误, 第三次成功 → 返回解析结果, 恰好 3 次尝试。"""
        calls = {"n": 0}
    
        def fake_urlopen(req, timeout=None):
            calls["n"] += 1
            if calls["n"] < 3:
                raise OSError("connection reset")
            return _Resp(b'[{"id": "A"}]')
    
        self.monkeypatch.setattr(cardupdate.urllib.request, "urlopen", fake_urlopen)
        assert download_cards() == [{"id": "A"}]
        assert calls["n"] == 3          # 1 + RETRIES

    def test_download_cards_bad_json_raises_after_retries(self):
        """下载内容坏 JSON(如 CDN 错误页): 重试耗尽后抛 RuntimeError, 不返回半数据。"""
        calls = {"n": 0}
    
        def fake_urlopen(req, timeout=None):
            calls["n"] += 1
            return _Resp(b"<html>Service Unavailable</html>")
    
        self.monkeypatch.setattr(cardupdate.urllib.request, "urlopen", fake_urlopen)
        with self.assertRaisesRegex(RuntimeError, "3 次尝试"):
            download_cards()
        assert calls["n"] == 3
