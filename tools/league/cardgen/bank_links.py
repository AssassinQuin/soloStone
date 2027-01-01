"""为卡牌定义查找它出现过的开发战术题。"""
from __future__ import annotations

import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]
sys.path.insert(0, str(ROOT / "tools"))
from league.tactical_bank import load_bank  # noqa: E402


_CARD_TOKEN = re.compile(r"[A-Za-z0-9_]+")


def _state_ids(position: dict) -> set[str]:
    """读取合成状态里手牌与双方场上实体的卡牌 ID。"""
    params = position.get("params", {})
    found = set()
    hand = params.get("hand", {})
    if isinstance(hand, dict):
        for cards in hand.values():
            if isinstance(cards, list):
                found.update(card for card in cards if isinstance(card, str))
    board = params.get("board", {})
    if isinstance(board, dict):
        for minions in board.values():
            if isinstance(minions, list):
                found.update(
                    minion["card"]
                    for minion in minions
                    if isinstance(minion, dict) and isinstance(minion.get("card"), str)
                )
    return found


def dev_questions(root: Path, ids: set[str]) -> dict[str, list[str]]:
    """返回每张卡出现过的 dev 题号；不读取答案或回放来源文件。"""
    wanted = set(ids)
    links = {card_id: set() for card_id in wanted}
    if not wanted:
        return {card_id: [] for card_id in sorted(wanted)}

    bank_dir = Path(root) / "data" / "league"
    for path in sorted(bank_dir.glob("tactical*-dev.json")):
        bank = load_bank(path)
        for record in bank["records"]:
            if record["isolation"]["split"] != "dev":
                continue

            present = _state_ids(record["position"]) & wanted
            legal = record["legal"]
            if isinstance(legal, list):
                legal_ids = {
                    token
                    for action in legal
                    for token in _CARD_TOKEN.findall(action)
                }
                present.update(legal_ids & wanted)
            question = f"{path.name}#{record['id']}"
            for card_id in present:
                links[card_id].add(question)

    return {card_id: sorted(links[card_id]) for card_id in sorted(wanted)}
