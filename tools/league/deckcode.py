"""卡组代码纯解码: 卡组代码 -> 机读牌表(只解码, 不建分析层, 不落盘)。

与 hearthstone 包的 parse_deckstring 同一解码口径; 牌表里的卡牌一律以卡牌 ID 识别。
"""
from __future__ import annotations

from .cards import CardDB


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
