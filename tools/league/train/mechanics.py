"""从冻结卡表生成共享静态特征。只接受完整匹配的简单效果，脚本和动态属性仍由引擎负责。"""
import hashlib
import json
import re
from functools import lru_cache
from pathlib import Path

import torch

VERSION = "solostone-card-features/1"
SOURCE = Path(__file__).resolve().parents[3] / "facts/league/source/cards.en.json"
TYPES = "MINION SPELL WEAPON LOCATION HERO HERO_POWER".split()
TAGS = ("TAUNT DIVINE_SHIELD STEALTH RUSH CHARGE WINDFURY LIFESTEAL POISONOUS REBORN "
        "BATTLECRY DEATHRATTLE COMBO SECRET DISCOVER TRADEABLE MAGNETIC").split()
EFFECTS = [
    (r"Deal \$(\d+) damage\.", "damage", "character"),
    (r"Deal \$(\d+) damage to the enemy hero\.", "damage", "face"),
    (r"Deal \$(\d+) damage to a minion\.", "damage", "minion"),
    (r"Draw (a|\d+) cards?\.", "draw", "self"),
    (r"Gain (\d+) Mana Crystals? this turn only\.", "mana", "self"),
    (r"The next spell you cast this turn costs \((\d+)\) less\.", "discount", "next_spell"),
    (r"Return a friendly minion to your hand\. It costs \((\d+)\) less\.", "bounce_discount", "friendly_minion"),
    (r"Return an enemy minion to your opponent's hand\.", "bounce", "enemy_minion"),
]


def features(card):
    tags = set(card.get("mechanics", ()))
    row = [int(card.get("type") == t) for t in TYPES] + [int(t in tags) for t in TAGS]
    row += [min(20, max(0, card.get(k, 0))) / 10 for k in ("cost", "attack", "health", "durability")]
    text = " ".join(card.get("text", "").split())
    matches = [re.fullmatch(pattern, text) for pattern, _, _ in EFFECTS]
    # 每列固定一个操作、目标和时限组合，未知脚本不推断数值。
    row += [int(m is not None) for m in matches]
    match = next((m for m in matches if m), None)
    amount = match[1] if match and match.lastindex else "0"
    row += [int(bool(card) and not match), (1 if amount == "a" else int(amount)) / 10]
    return row


@lru_cache(maxsize=1)
def catalog():
    raw = SOURCE.read_bytes()
    return {c["id"]: features(c) for c in json.loads(raw)}, hashlib.sha256(raw).hexdigest()


def table(ids):
    rows, digest = catalog()
    zero = [0] * len(features({}))
    matrix = torch.tensor([rows.get(key, zero) for key in ids] + [zero], dtype=torch.float32)
    return matrix, {"version": VERSION, "source_sha256": digest,
                    "table_sha256": hashlib.sha256(matrix.numpy().astype("<f4").tobytes()).hexdigest()}
