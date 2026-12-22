"""对手池可玩性的宿主侧复算(只读, 不进容器): 没有容器在手边时, 用引擎实现 dump 把 cardcov
量具的三样(无行为卡数 / 能开的牌表数 / 主版本能开的原型数)在宿主上对出来, 并给逐副牌表的
缺卡清单。

口径与 tools/league/coverage/Program.cs (cardcov) 一致:
- 实现状态只认引擎权威 dump private/audit/implemented-dump.tsv(ImplementedDumpProof 落盘,
  与 discovercov 同款); dump 不在、表头不对、残行/重复/非二值都响亮退出。
- 状态四分: dump 里已实现 = impl, 未实现 = unimpl, 不在 dump(引擎注册表没有这张卡)且
  零售卡表的同 dbfId 也不是引擎卡 = absent, 同 dbfId 换到别的 ID = id-mismatch。cardcov 的
  dbf 回查走引擎自己的注册表, 这里只有零售卡表(facts/league/source/cards.zh.json), 一个
  dbfId 在零售表有、引擎表没有的极少数场合, 两边会在 absent / id-mismatch 之间取不同标签
  ——两者同样挡牌表, 三样的数字不受影响。
- 副牌组同样挡牌表; 奇利亚斯外观件(facts/league/catalogs/zilliax-art.json)豁免。
- 英雄也要已实现; 没有成型牌表的原型只有近似卡池行(status = approx, 对局数记整个原型的)。
- 一个职业的原型数最多 8(Archetypes.MaxCandidates), 超出的池文件装载即抛, 这里顺带报出。

输出: 末尾三行与 cardcov 同格式(SUMMARY / DECKS / GAMES), tools/league/numbers.py 的
parse_gauge 能直接吃; --out 目录再写 cards.tsv / decks.tsv / meta.tsv(cardcov 的同一份
列合同, analyze.py 在宿主上可读)。差异: dbf_collisions 要引擎注册表才量得出, 这里记 NA。

用法: python -I -B tools/league/coverage/poolgate.py [pool.json] [--out DIR] [--dump P]
                                                      [--cards P] [--art P] [--quiet]
"""
import argparse
import json
import sys
from collections import Counter, defaultdict
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2]))

from league import metapool  # noqa: E402

sys.stdout.reconfigure(encoding="utf-8")
ROOT = Path(__file__).resolve().parents[3]
MAX_CANDIDATES = 8


def load_cards(path: str | Path) -> dict[str, dict]:
    """零售卡表(facts/league/source/cards.zh.json) → 卡牌 ID → 条目(取 dbfId 与中文名)。"""
    rows: dict[str, dict] = {}
    for card in json.loads(Path(path).read_text(encoding="utf-8")):
        if card.get("id"):
            rows[card["id"]] = card
    return rows


class Gate:
    """cardcov 的 Lookup/Tally 的宿主镜像: 一张卡的状态定一次, 逐副牌表记账。"""

    def __init__(self, impl: dict[str, bool], cards: dict[str, dict]):
        self.impl = impl
        self.by_dbf = {c["dbfId"]: cid for cid, c in cards.items() if "dbfId" in c}
        self.zh = cards
        self.rows: dict[str, dict] = {}

    def lookup(self, cid: str, dbf: int) -> dict:
        if cid in self.rows:
            return self.rows[cid]
        row = {"id": cid, "dbf": dbf, "status": "", "note": ""}
        if cid in self.impl:
            row["status"] = "impl" if self.impl[cid] else "unimpl"
        elif dbf and self.by_dbf.get(dbf) not in (None, cid) and self.by_dbf[dbf] in self.impl:
            row["status"] = "id-mismatch"
            row["note"] = f"引擎里同 dbfId 的卡是 {self.by_dbf[dbf]}"
        else:
            row["status"] = "absent"
        self.rows[cid] = row
        return row

    def tally(self, cid: str, dbf: int, count: int, games: int, arch: str,
              primary: bool, decklist: bool, missing: list[str]) -> bool:
        row = self.lookup(cid, dbf)
        row["copies"] = max(row.get("copies", 0), count)
        row["versions"] = row.get("versions", 0) + 1
        row["games"] = row.get("games", 0) + games
        row.setdefault("archetypes", [])
        if arch not in row["archetypes"]:
            row["archetypes"].append(arch)
        if primary:
            row["primary"] = True
        if decklist:
            row["decklist"] = True
        if row["status"] != "impl":
            missing.append(cid)
            return False
        return True


def run(pool_path: Path, dump_path: Path, cards_path: Path, art_path: Path | None) -> tuple[dict, list, list]:
    pool = json.loads(pool_path.read_text(encoding="utf-8"))
    impl = metapool.load_implemented(dump_path)
    cards = load_cards(cards_path)
    art = metapool.load_zilliax_art(art_path) if art_path else metapool.load_zilliax_art()
    gate = Gate(impl, cards)
    total_games = (pool.get("source") or {}).get("total_games") or 0
    deck_rows, blocked = [], []
    covered = playable_games = primary_games = primary_playable = 0
    arch_count = primary_playable_arch = approx_count = 0
    per_class: Counter = Counter()

    for arch in pool["archetypes"]:
        arch_count += 1
        name = arch["name"]
        per_class[arch["card_class"]] += 1
        arch_games = arch.get("games") or 0
        covered += arch_games
        versions = arch.get("versions") or []
        arch_missing: set[str] = set()
        primary_ok = True
        for idx, v in enumerate(versions):
            v_games = v.get("games") or 0
            missing: list[str] = []
            playable = heroes_ok = True
            for card in v.get("cards") or []:
                if not gate.tally(card["id"], card.get("dbf") or 0, card["count"], v_games,
                                  name, idx == 0, True, missing):
                    playable = False
            for picks in (v.get("sideboard") or {}).values():
                for pick in picks:
                    if pick["id"] in art:
                        continue
                    if not gate.tally(pick["id"], 0, pick["count"], v_games,
                                      name, idx == 0, False, missing):
                        playable = False
            for hero in v.get("hero_ids") or []:
                if not impl.get(hero, False):
                    heroes_ok = False
                    missing.append(hero)
            ok = playable and heroes_ok
            if idx == 0:
                primary_games += v_games
                primary_ok = ok
                if ok:
                    primary_playable += v_games
            if ok:
                playable_games += v_games
            else:
                blocked.append({"name": name, "version": v.get("name"), "deck_id": v.get("deck_id"),
                                "missing": sorted(set(missing))})
            deck_rows.append(["playable" if ok else "blocked", name, str(v_games),
                              f"{arch_games / total_games:.4f}" if total_games else "0.0000",
                              v.get("name") or "", str(len(set(missing))), "|".join(sorted(set(missing)))])
            arch_missing |= set(missing)
        if not versions:
            for cid in arch.get("card_ids") or []:
                row = gate.lookup(cid, 0)
                row["games"] = row.get("games", 0) + arch_games
                row.setdefault("archetypes", [])
                if name not in row["archetypes"]:
                    row["archetypes"].append(name)
                if row["status"] != "impl":
                    arch_missing.add(cid)
            approx_count += 1
            deck_rows.append(["approx", name, str(arch_games),
                              f"{arch_games / total_games:.4f}" if total_games else "0.0000",
                              "(detail-page-tiles)", str(len(arch_missing)), "|".join(sorted(arch_missing))])
        if versions and primary_ok:
            primary_playable_arch += 1

    vals = list(gate.rows.values())
    stats = Counter(r["status"] for r in vals)
    summary = {"cards": len(vals), "impl": stats["impl"], "unimpl": stats["unimpl"],
               "absent": stats["absent"], "idmismatch": stats["id-mismatch"],
               "deck_total": len(deck_rows), "playable": sum(1 for d in deck_rows if d[0] == "playable"),
               "approx": approx_count, "arch": primary_playable_arch, "arch_total": arch_count,
               "total_games": total_games, "covered": covered, "playable_games": playable_games,
               "primary_games": primary_games, "primary_playable_games": primary_playable,
               "per_class": per_class}
    return summary, deck_rows, blocked


def main() -> int:
    ap = argparse.ArgumentParser(description="对手池可玩性的宿主侧复算(cardcov 的三样, 不进容器)")
    ap.add_argument("pool", nargs="?", default=str(ROOT / "data" / "league" / "wild-meta-2026-12.json"))
    ap.add_argument("--out", default=None, help="cards.tsv/decks.tsv/meta.tsv 的输出目录(cardcov 同列合同)")
    ap.add_argument("--dump", default=str(ROOT / "private" / "audit" / "implemented-dump.tsv"))
    ap.add_argument("--cards", default=str(ROOT / "facts" / "league" / "source" / "cards.zh.json"))
    ap.add_argument("--art", default=None, help="奇利亚斯外观件目录(默认 facts/league/catalogs/zilliax-art.json)")
    ap.add_argument("--quiet", action="store_true", help="只打三样, 不打逐副缺卡")
    args = ap.parse_args()

    summary, deck_rows, blocked = run(Path(args.pool), Path(args.dump), Path(args.cards), args.art)

    over = {cls: n for cls, n in summary["per_class"].items() if n > MAX_CANDIDATES}
    if over:
        print(f"CAPS\t超出候选行上限: " + ", ".join(f"{cls}={n}/{MAX_CANDIDATES}" for cls, n in over.items()))
    else:
        print("CAPS\tok(" + ", ".join(f"{cls}={n}" for cls, n in sorted(summary["per_class"].items())) + ")")
    if not args.quiet:
        for b in blocked:
            print(f"BLOCKED\t{b['name']} / {b['version']} ({b['deck_id']}): 缺 {len(b['missing'])} 张: "
                  + ", ".join(b["missing"][:12]) + (" …" if len(b["missing"]) > 12 else ""))
    print(f"SUMMARY\tcards={summary['cards']}\timpl={summary['impl']}\tunimpl={summary['unimpl']}"
          f"\tabsent={summary['absent']}\tidmismatch={summary['idmismatch']}\tdbf_collisions=NA")
    print(f"DECKS\ttotal={summary['deck_total']}\tplayable={summary['playable']}\tapprox={summary['approx']}")
    print(f"GAMES\tmeta_total={summary['total_games']}\tpool_archetypes={summary['covered']}"
          f"\tlisted_playable={summary['playable_games']}\tprimary_total={summary['primary_games']}"
          f"\tprimary_playable={summary['primary_playable_games']}"
          f"\tprimary_playable_archetypes={summary['arch']}/{summary['arch_total']}")

    if args.out:
        out = Path(args.out)
        out.mkdir(parents=True, exist_ok=True)
        (out / "decks.tsv").write_text("\n".join("\t".join(row) for row in deck_rows) + "\n", encoding="utf-8")
        (out / "meta.tsv").write_text(f"total_games\t{summary['total_games']}\n", encoding="utf-8")
        print(f"decks.tsv / meta.tsv 已写 {out}(cards.tsv 需要 cardcov 的引擎侧字段, 宿主侧不出)")
    return 0


if __name__ == "__main__":
    sys.exit(main())
