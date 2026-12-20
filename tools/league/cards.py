"""卡牌字典与卡表更新: HearthstoneJSON 卡表的只读加载、下载与精简。

CardDB 是纯字典: 卡牌 ID -> 名字/费用/类型/编号/原始文本 的查询, 不做任何规则解释。
文件缺失时降级为一律返回原始卡牌 ID, 程序不崩。

卡表用 cards.json(全量)而不是 cards.collectible.json: 衍生物(t 后缀)、附魔(e 后缀)、英雄技能
等不可收藏卡不在 collectible 子集里。只保留 KEEP 里的字段(值为 None 的剔除), 文件体积和加载
时间可控; 加字段前先确认有读方。

下载: 分块读 + 重试 -> KEEP 精简 -> 与现有文件逐字节比较 -> 不同才原子替换(临时文件 + os.replace,
中途崩溃只会留下 .tmp, 主文件始终完整)。坏数据不落盘。
"""
from __future__ import annotations

import json
import logging
import os
import urllib.request
from pathlib import Path

log = logging.getLogger(__name__)

URL = "https://api.hearthstonejson.com/v1/latest/zhCN/cards.json"
URL_EN = "https://api.hearthstonejson.com/v1/latest/enUS/cards.json"
# 与原 scripts/fetch_cards.py 逐字一致(2026-09-13 调研结论):
# 用 cards.json(全卡表)而非 cards.collectible.json: 附魅(e后缀)/衍生物(t后缀)/
# 英雄技能等不可收藏卡不在 collectible 子集里, 缺了只会显示原始 card_id
# (2026-09-13 实测: JAIL_907e02/CS2_017o/JAIL_877t 全部裸 ID)。
# 只保留本工程读的字段, 缓存文件体积与加载时间保持可控。
KEEP = ("id", "name", "cost", "type", "dbfId", "text", "cardClass",
        # 引擎级机制标签(HsJson cards.json 自带, 2026-09-13 调研补收):
        # mechanics=["DREDGE"/"CHOOSE_ONE"/"BATTLECRY"...] 是效果编译器的
        # 数据级机制来源(卡牌无须逐张写死); set/rarity/spellSchool 备统计用
        "mechanics", "set", "rarity", "spellSchool",
        # 数值与身份: 引擎的联赛卡牌定义(tools/gen_league_facts.py)直接从这张卡表生成,
        # 攻防/耐久(武器的耐久在 health 里, 地标的冷却也是)/种族/
        # 可收藏/传说/多职业/死骑符文/超载/法强/护甲/英雄技能编号/被引用的机制标签缺一不可。
        "attack", "health", "race", "races", "collectible", "elite", "classes",
        "runeCost", "overload", "spellDamage", "armor", "heroPowerDbfId", "referencedTags")

USER_AGENT = "solostone-league-tools/1.0"
DOWNLOAD_TIMEOUT = 300   # 秒, 逐块读的 socket 超时(2026-11-28 实测 120s 读超时中断下载)
RETRIES = 2              # 下载失败额外重试次数(共 RETRIES+1 次尝试)
CHUNK_SIZE = 256 * 1024  # 分块读: 大文件不再一次性 resp.read(), 超时按块计


# ---------- 下载与精简 ----------

def slim_cards(raw_cards: list) -> list[dict]:
    """按 KEEP 精简(与原 fetch_cards.py 同款推导, 值为 None 的字段剔除)。"""
    return [{k: c[k] for k in KEEP if c.get(k) is not None} for c in raw_cards]


def dump_cards(slim: list[dict]) -> bytes:
    """精简表的落盘字节: 不转义、分隔符不带空格。比较和写盘都走这里, 同一份内容字节才相同。"""
    return json.dumps(slim, ensure_ascii=False, separators=(",", ":")).encode("utf-8")


def download_bytes(url: str = URL, *, timeout: int = DOWNLOAD_TIMEOUT) -> tuple[bytes, str]:
    """试一次: 下载原始字节和上游的 Last-Modified(RFC 1123, 响应里没有就是空串)。失败原样抛, 不重试、不记日志。"""
    req = urllib.request.Request(url, headers={"User-Agent": USER_AGENT})
    with urllib.request.urlopen(req, timeout=timeout) as resp:
        buf = bytearray()
        while True:
            chunk = resp.read(CHUNK_SIZE)
            if not chunk:
                break
            buf.extend(chunk)
        headers = getattr(resp, "headers", None)
        updated = (headers.get("Last-Modified") or "") if headers is not None else ""
    return bytes(buf), updated


def download_cards(url: str = URL, *,
                   timeout: int = DOWNLOAD_TIMEOUT, retries: int = RETRIES) -> list:
    """下载全量卡表并解析。分块读 + 失败重试(共 retries+1 次); 全败抛 RuntimeError。"""
    last: Exception | None = None
    for attempt in range(retries + 1):
        try:
            data, _ = download_bytes(url, timeout=timeout)
            return json.loads(data.decode("utf-8"))
        except Exception as exc:  # noqa: BLE001  网络/解析全归一类: 重试后统一上报
            last = exc
            log.warning("卡表下载失败(第 %d/%d 次尝试): %s", attempt + 1, retries + 1, exc)
    raise RuntimeError(f"卡表下载失败(共 {retries + 1} 次尝试): {last}") from last


# ---------- 比较 + 原子落盘 ----------

def _atomic_write_bytes(out: Path, data: bytes) -> None:
    """临时文件 + os.replace 原子落盘(防半包: 中途崩溃只会留下 .tmp, 主文件完整)。
    字节写入(不走文本模式): 避免平台换行翻译破坏与旧文件的字节可比性, 见模块注释。"""
    out.parent.mkdir(parents=True, exist_ok=True)
    tmp = out.with_name(out.name + ".tmp")
    try:
        tmp.write_bytes(data)
        os.replace(tmp, out)
    finally:
        if tmp.exists():          # replace 成功后 tmp 已不存在; 失败时清掉半包
            tmp.unlink()


def check_and_update(path: str | Path, *, url: str = URL, retries: int = RETRIES,
                     timeout: int = DOWNLOAD_TIMEOUT) -> dict:
    """检查远端卡表并按需更新 → {changed, old_count, new_count}。

    - 下载内容先在内存精简/序列化, 与现有文件字节比较; 相同不写盘。
    - 不同才原子替换(临时文件 + os.replace), 保证盘上任何时刻都是完整文件。
    - 现有文件缺失/损坏: old_count 记 0, 由字节比较自然触发覆盖(自愈)。
    - 下载失败/内容不是 JSON 数组: 原样抛异常, 盘上文件分毫不动(坏数据不落盘)。
    """
    out = Path(path)
    old_bytes = out.read_bytes() if out.exists() else b""
    try:
        old_count = len(json.loads(old_bytes.decode("utf-8"))) if old_bytes else 0
    except Exception:  # noqa: BLE001  现有文件损坏不阻断更新, 交由字节比较覆盖
        old_count = 0

    raw = download_cards(url, timeout=timeout, retries=retries)
    if not isinstance(raw, list):
        raise ValueError(f"卡表下载内容不是 JSON 数组(不落盘): {type(raw).__name__}")
    slim = slim_cards(raw)
    new_bytes = dump_cards(slim)
    if new_bytes == old_bytes:
        return {"changed": False, "old_count": old_count, "new_count": len(slim)}
    _atomic_write_bytes(out, new_bytes)
    return {"changed": True, "old_count": old_count, "new_count": len(slim)}


class CardDB:
    def __init__(self, cache_path: str | Path) -> None:
        self._by_id: dict[str, dict] = {}
        self._dbf_to_id: dict[int, str] = {}
        path = Path(cache_path)
        if path.exists():
            try:
                cards = json.loads(path.read_text(encoding="utf-8"))
                for c in cards:
                    cid = c.get("id")
                    if not cid:
                        continue
                    self._by_id[cid] = c
                    if "dbfId" in c:
                        self._dbf_to_id[c["dbfId"]] = cid
            except Exception as exc:  # noqa: BLE001
                log.error("卡表加载失败(%s): %s —— 将以原始 card_id 显示", path, exc)
        else:
            log.warning("卡表不存在(%s) —— 将以原始 card_id 显示", path)

    def __len__(self) -> int:
        return len(self._by_id)

    def name(self, card_id: str | None) -> str:
        if not card_id:
            return "?"
        c = self._by_id.get(card_id)
        return c["name"] if c and c.get("name") else card_id

    def cost(self, card_id: str | None) -> int | None:
        if not card_id:
            return None
        c = self._by_id.get(card_id)
        return c.get("cost") if c else None

    def cardtype(self, card_id: str | None) -> str:
        if not card_id:
            return ""
        c = self._by_id.get(card_id)
        return (c.get("type") or "") if c else ""

    def card_class(self, card_id: str | None) -> str | None:
        """职业(CardClass 英文标签, 卡表 cardClass 字段)。缓存过旧无此字段时
        返回 None —— 调用方以 consts.HERO_ID_CLASS 前缀表兜底。"""
        c = self._by_id.get(card_id) if card_id else None
        return c.get("cardClass") if c else None

    def text(self, card_id: str | None) -> str | None:
        """原始卡牌文本(语义解释是 analysis 层的职责)。"""
        c = self._by_id.get(card_id) if card_id else None
        return (c.get("text") or None) if c else None

    def raw(self, card_id: str | None) -> dict | None:
        """原始卡牌条目(只读约定; 供解析层做编译缓存指纹)。"""
        return self._by_id.get(card_id) if card_id else None

    def id_from_dbf(self, dbf_id: int) -> str | None:
        return self._dbf_to_id.get(dbf_id)


def decode_deck_code(code: str, carddb: CardDB) -> dict:
    """卡组代码 → 机读牌表: 只解码, 不建分析层, 不落盘。

    卡牌一律以卡牌 ID 识别: 卡组代码里只有 dbfId, 解码时经卡表换成 ID, dbfId 只留作
    对账的辅助字段。与 from_code 同一解码口径(hearthstone.deckstrings)。映射不到 ID 的
    dbfId(牌、英雄、副牌组)不静默丢弃而是列入 unmapped, 由调用方决定报错还是放行。

    sideboard: 副牌组拥有者的卡牌 ID → [{"id": 卡牌 ID, "count": 张数}](乐队经理选的 3 张牌、
    奇利亚斯的模块这类; 代码里记的是 (卡牌 dbfId, 张数, 拥有者 dbfId))。
    """
    from hearthstone.deckstrings import parse_deckstring
    cards, heroes, fmt, sideboards = parse_deckstring(code)
    rows: list[dict] = []
    unmapped: list[int] = []
    for dbf, n in cards:
        cid = carddb.id_from_dbf(dbf)
        if not cid:
            unmapped.append(dbf)
            continue
        raw = carddb.raw(cid) or {}
        rows.append({"id": cid, "count": n, "name": carddb.name(cid),
                     "set": raw.get("set"), "cost": raw.get("cost"),
                     "type": raw.get("type"), "dbf": dbf})
    rows.sort(key=lambda r: r["id"])
    hero_ids = [carddb.id_from_dbf(h) for h in heroes]
    unmapped += [h for h, cid in zip(heroes, hero_ids) if not cid]
    sideboard: dict[str, list[dict]] = {}
    for card_dbf, count, owner_dbf in sideboards:
        cid, owner = carddb.id_from_dbf(card_dbf), carddb.id_from_dbf(owner_dbf)
        if not cid or not owner:
            unmapped.append(card_dbf)
            continue
        sideboard.setdefault(owner, []).append({"id": cid, "count": count})
    return {"format": int(fmt), "hero_ids": [c for c in hero_ids if c],
            "hero_dbfs": list(heroes), "cards": rows,
            "card_count": sum(r["count"] for r in rows),
            "unmapped": sorted(unmapped), "sideboard": sideboard}
