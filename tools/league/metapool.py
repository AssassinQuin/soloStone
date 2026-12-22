"""对手池(metapool)—— HSMonk 狂野环境 → 每职业前 N 原型及其版本牌表 → 对手池 JSON。

训练用的对手来自这里: 每个职业取对局数最多的 N 个原型(HSMonk 原型总表), 每个原型带上牌表库里
能匿名看到的成型牌表(带卡组代码), 按对局数加权。牌表解码与卡表映射复用
cards.decode_deck_code / cards.CardDB, 不另写一套。

页面结构(2026-12-08 实测; 页面变了就改本模块的正则):
- 原型总表: 每个原型一个 <a class="arch-card" href="/meta/wild/<slug>">…</a>, 标签内文字形如
  "57% Shadow Priest Priest 10% · 30,807 games"(胜率 原型 职业 占比 对局数; 占比可能是 &lt;1%)。
- 牌表库: 每页 30 行(<li><details …>…)。卡组代码不在行里, 在页面底部的 Next.js 数据块里:
  "### 牌表名\\n…\\nAAEBA…\\n# Deck from HSMonk: https://hsmonk.com/decks/<id>"。数据块里代码的
  顺序与行一致, 按名字配对; 行标题比代码里的名字多 "with 某某牌" 的版本后缀。
  牌表编号固定 12 位十六进制; 同一副牌会同时出现在多档榜单里, 按卡组代码去重。
- 匿名限制: 最多 5 页(每页 30 套); 按职业筛选要登录(匿名是空壳页); 默认榜末位约 235 局。

小样本原型在默认榜(钻石–传说, 近 7 天)里没有成型牌表时, 用更窄的段位(rank=legend)和更长的
时间(period=past-20)补; 这两档的对局数与默认榜不可直接比, 版本上记 filter, share 记 None。
所有匿名榜单都凑不够局数的原型只取原型详情页的卡牌清单(data-card-name), 经英文名换成卡牌 ID,
标记为近似(approx_source)。

卡牌一律以卡牌 ID 识别: 卡组代码里只有 dbfId, 解码时经卡表换成 ID; 名字只用于显示, dbfId 只留作
对账的辅助字段。
"""
from __future__ import annotations

import gzip
import hashlib
import json
import logging
import os
import re
import time
import urllib.request
from datetime import datetime
from html import unescape
from pathlib import Path

from .cards import CardDB, decode_deck_code

log = logging.getLogger(__name__)

META_URL = "https://hsmonk.com/meta/wild"
LIST_URL = "https://hsmonk.com/decks/wild"
# 详情页的卡牌清单只有英文名; 本地卡表是中文名, 英文名→card_id 另取一份英文可收藏卡表。
ENUS_CARDS_URL = "https://api.hearthstonejson.com/v1/latest/enUS/cards.collectible.json"
USER_AGENT = "solostone-league-tools/1.0"

CLASSES = ("Death Knight", "Demon Hunter", "Druid", "Hunter", "Mage", "Paladin",
           "Priest", "Rogue", "Shaman", "Warlock", "Warrior")
# 牌表库筛选, 按优先级 (查询串, 标签): 默认口径优先, 后两档只用来补小样本原型。
LISTING_FILTERS = (("", "default"), ("rank=legend", "legend"),
                   ("rank=legend&period=past-20", "legend-20d"))
PAGES = 5                  # 匿名上限
MIN_PAIR_MATCH = 0.8       # 配对命中率下限; 再低说明页面结构变了, 宁可报错
PAIR_WINDOW = 6            # 某行起最多向后看几条代码找同名者(容忍个别行解析失败造成的错位)
SCHEMA = 2
APPROX_SOURCE = "detail-page-tiles"     # card_ids 来自原型详情页的卡牌清单(近似, 没有成型牌表)

_CLASS_RE = "|".join(re.escape(c) for c in CLASSES)
_ARCH_RE = re.compile(r'<a class="arch-card[^"]*" href="/meta/wild/([a-z0-9-]+)"[^>]*>([\s\S]*?)</a>')
_ARCH_ROW_RE = re.compile(r"^(\d{1,2})%\s+(.+?)\s+(" + _CLASS_RE
                          + r")\s+(\d{1,2}%|<1%)\s*[▼▲]?\s*·\s*([\d,]+)\s*games")
_UPDATED_RE = re.compile(r"Updated\s+(.+?)\s*[·◆]")
_TOTAL_RE = re.compile(r"([\d,]+)\s+ranked games")

# 切在 "<li><details" 之后, 行文本以被切剩的 'class="…">' 开头
_LEADING_CLASS_RE = re.compile(r'^class="[^"]*">\s*')
_LIST_ROW_RE = re.compile(r"^(.*?)\s+(" + _CLASS_RE
                          + r")\s+([\d,]+) games\s*◆\s*([\d,]+)\s*◆\s*([\d,]+)\s+(\d+)%")
_ARCH_LINK_RE = re.compile(r"/meta/wild/([a-z0-9-]+)")
_CODE_RE = re.compile(r"AAEBA[A-Za-z0-9+/=]{60,}")       # 狂野牌表(AAECA… 是标准)
_PAYLOAD_NAME_RE = re.compile(r"### ([^\\]+)")
_DECK_URL_RE = re.compile(r"hsmonk\.com/decks/([0-9a-f]+)")
_TILE_RE = re.compile(r'data-card-name="([^"]+)"')


# ---------- 基础设施 ----------

def http_get(url: str, *, timeout: int = 60, retries: int = 2) -> str:
    """GET 文本。失败重试(共 retries+1 次), 全败抛最后一次的异常。

    要求 gzip: 牌表库一页裸传 1.6 MB 要十几秒, 压缩后三四秒(urllib 默认不要求压缩)。
    """
    last: Exception | None = None
    headers = {"User-Agent": USER_AGENT, "Accept-Encoding": "gzip"}
    for attempt in range(retries + 1):
        try:
            req = urllib.request.Request(url, headers=headers)
            with urllib.request.urlopen(req, timeout=timeout) as resp:
                data = resp.read()
                if resp.headers.get("Content-Encoding", "").lower() == "gzip":
                    data = gzip.decompress(data)
                return data.decode("utf-8", "replace")
        except Exception as exc:  # noqa: BLE001  网络错误归一类: 重试后统一上报
            last = exc
            if attempt < retries:
                time.sleep(1.0 * (attempt + 1))
    raise RuntimeError(f"GET {url} 失败(共 {retries + 1} 次): {last}") from last


def cached_get(cache_dir: str | Path):
    """带磁盘缓存的 http_get(同一 URL 抓过就不再抓), 用法 http_get=cached_get(dir)。

    给调试解析逻辑用: 改了正则不必重新抓。缓存里的页面会过期, 定期重建对手池时不要用。
    每份页面旁放一个 .url 文件记来源, 便于核对。
    """
    cache_dir = Path(cache_dir)

    def get(url: str) -> str:
        page = cache_dir / (hashlib.sha256(url.encode()).hexdigest()[:24] + ".html")
        if page.exists():
            return page.read_text(encoding="utf-8")
        html = http_get(url)
        cache_dir.mkdir(parents=True, exist_ok=True)
        page.with_suffix(".url").write_text(url, encoding="utf-8")
        tmp = page.with_name(page.name + ".tmp")
        tmp.write_text(html, encoding="utf-8")
        os.replace(tmp, page)
        return html

    return get


def strip_html(fragment: str) -> str:
    """标签→空格、实体解码、空白折叠(只为了拿可读文本, 不保证标签间无空格语义)。"""
    t = re.sub(r"<(script|style)\b[\s\S]*?</\1>", " ", fragment)
    t = re.sub(r"<[^>]+>", " ", t)
    return re.sub(r"\s+", " ", unescape(t)).strip()


def _norm(s: str) -> str:
    return re.sub(r"[^0-9a-z]", "", s.lower())


def _int(s: str) -> int:
    return int(s.replace(",", ""))


# ---------- 页面解析(纯函数) ----------

def parse_meta(html: str) -> dict:
    """原型总表 → {updated, total_games, archetypes:[{slug,name,card_class,games,share,win_rate}]}。

    share 是该原型占全场的比例; 页面写 "<1%" 时记 None(只知不足 1%)。
    """
    text = strip_html(html)
    updated = _UPDATED_RE.search(text)
    total = _TOTAL_RE.search(text)
    archetypes = []
    for m in _ARCH_RE.finditer(html):
        row = _ARCH_ROW_RE.match(strip_html(m.group(2)))
        if not row:
            continue
        share = None if row.group(4) == "<1%" else int(row.group(4).rstrip("%")) / 100
        archetypes.append({"slug": m.group(1), "name": row.group(2), "card_class": row.group(3),
                           "games": _int(row.group(5)), "share": share, "win_rate": int(row.group(1))})
    if not archetypes:
        raise ValueError("原型总表没有解析出任何原型: 页面结构可能变了(tools/league/metapool.py 正则)")
    return {"updated": updated.group(1).strip() if updated else None,
            "total_games": _int(total.group(1)) if total else None, "archetypes": archetypes}


def _name_matches(row_name: str, base_name: str) -> bool:
    base = _norm(base_name)
    return bool(base) and _norm(row_name).startswith(base)


def _deck_id(payload: str, m: re.Match) -> str | None:
    """牌表链接后面的牌表编号(固定 12 位十六进制)。

    牌表文本恰好落在数据段末尾时, 编号后面紧跟下一段的行号(形如 "183:[ …"), 行号不是编号的
    一部分。除此之外的形态不认(留空), 不猜。
    """
    run = m.group(1)
    if len(run) == 12:
        return run
    if len(run) > 12 and run[12:].isdigit() and payload[m.end():m.end() + 1] == ":":
        return run[:12]
    return None


def parse_listing_page(html: str, filter_label: str = "default") -> list[dict]:
    """牌表库一页 → 行列表(每行配一条卡组代码)。

    每行: name(版本名) base_name(数据块里的牌表名) card_class games win_rate slug filter
    code deck_id。行与数据块里的代码顺序相同, 但不是简单按行号: 某一行解析失败会让后面的行
    整体错位, 所以逐行向后找同名代码(窗口 PAIR_WINDOW), 行名须以数据块里的名字开头(行标题是
    带后缀的版本名)。对不上的行丢弃(不带代码); 配对命中率低于 MIN_PAIR_MATCH 直接抛错 ——
    配错会把卡组代码安到别的牌表上, 比失败更糟。
    """
    cut = html.find("self.__next_f")
    payload = html[cut:].replace("\\/", "/") if cut >= 0 else ""
    codes = []
    for m in _CODE_RE.finditer(payload):
        k = payload.rfind("### ", 0, m.start())
        nm = _PAYLOAD_NAME_RE.match(payload, k) if k >= 0 else None
        url = _DECK_URL_RE.search(payload, m.end(), m.end() + 600)
        codes.append({"code": m.group(0), "base_name": nm.group(1).strip() if nm else "",
                      "deck_id": _deck_id(payload, url) if url else None})
    rows, parsed, hit, ci = [], 0, 0, 0
    for block in html.split("<li><details")[1:]:
        row = _LIST_ROW_RE.match(_LEADING_CLASS_RE.sub("", strip_html(block), count=1))
        if not row:
            continue
        parsed += 1
        j = ci
        while j < len(codes) and j < ci + PAIR_WINDOW and not _name_matches(row.group(1), codes[j]["base_name"]):
            j += 1
        if j >= len(codes) or j >= ci + PAIR_WINDOW:
            continue                                # 没有同名的代码: 这一行不带代码, 不取
        slug = _ARCH_LINK_RE.search(block)
        code = codes[j]
        ci = j + 1
        hit += 1
        rows.append({"name": row.group(1), "card_class": row.group(2), "games": _int(row.group(3)),
                     "win_rate": int(row.group(6)), "slug": slug.group(1) if slug else None,
                     "filter": filter_label, **code})
    if parsed and hit / parsed < MIN_PAIR_MATCH:
        raise ValueError(
            f"牌表库行与数据块代码配对命中率仅 {hit}/{parsed}: 页面结构可能变了, "
            "继续会把卡组代码安到错的牌表上(tools/league/metapool.py)")
    return rows


def parse_guide_tiles(html: str) -> list[str]:
    """原型详情页 → 卡牌名列表(去重保序)。只在没有成型牌表时当近似卡池用。"""
    out: list[str] = []
    for name in _TILE_RE.findall(html):
        name = unescape(name).strip()
        if name and name not in out:
            out.append(name)
    return out


def fetch_listing(query: str, label: str, *, pages: int = PAGES,
                  http_get=http_get) -> list[dict]:
    """某一档筛选的前 pages 页 → 去重后的行(卡组代码相同只留首次出现)。"""
    seen: set[str] = set()
    rows: list[dict] = []
    for page in range(1, pages + 1):
        url = f"{LIST_URL}?{query}&page={page}" if query else f"{LIST_URL}?page={page}"
        try:
            got = parse_listing_page(http_get(url), label)
        except ValueError:
            if page == 1:
                raise                # 第一页就对不上 = 页面结构变了, 不是个别行的毛病
            log.warning("牌表库 %s 第 %d 页行与代码对不上, 弃用该页", label, page)
            break
        except Exception as exc:  # noqa: BLE001  网络问题不拖垮整次抓取: 用已取到的
            log.warning("牌表库 %s 第 %d 页取不到: %s", label or "default", page, exc)
            break
        fresh = 0
        for r in got:
            key = r["code"]
            if key in seen:
                continue
            seen.add(key)
            rows.append(r)
            fresh += 1
        if not fresh:
            break                                   # 空页或整页重复: 已到末尾
    return rows


def _enus_name_index(http_get=http_get) -> dict[str, str]:
    """英文名(规范化) → card_id; 同名多张时取先出现的。"""
    idx: dict[str, str] = {}
    for c in json.loads(http_get(ENUS_CARDS_URL)):
        idx.setdefault(_norm(c.get("name", "")), c["id"])
    return idx


def _add_ids(card_ids: list[str], ids) -> None:
    """按出现顺序去重追加(对手池里卡牌一律用卡牌 ID 识别)。"""
    for cid in ids:
        if cid not in card_ids:
            card_ids.append(cid)


# ---------- 组装对手池 ----------

def build_pool(carddb: CardDB, *, per_class: int = 3, pages: int = PAGES,
               http_get=http_get, now: datetime | None = None,
               owner: dict | None = None) -> dict:
    """抓取并组装 → 对手池 dict(可直接 json.dumps)。

    per_class: 每个职业取对局数最多的几个原型。weight 口径: 原型权重 = 占全场比例;
    版本权重 = 该版本对局 / 原型对局(只有默认榜的版本可比, 其余 share=None)。
    任何 dbfId 映射不到卡表都汇总在顶层 unmapped —— 通常是卡表太旧, 应先刷新卡表。
    owner: 负责人牌表(load_owner_lists 的返回), 非空时收尾合并(apply_owner_lists)。
    """
    now = now or datetime.now().astimezone()
    meta = parse_meta(http_get(META_URL))
    total_games = meta["total_games"] or 0
    by_class: dict[str, list[dict]] = {}
    for a in meta["archetypes"]:
        by_class.setdefault(a["card_class"], []).append(a)
    picked = []
    for cls in CLASSES:
        for a in sorted(by_class.get(cls, []), key=lambda x: -x["games"])[:per_class]:
            picked.append(a)

    wanted = {a["slug"] for a in picked}
    listing: dict[str, dict[str, dict]] = {}        # slug → 卡组代码 → row
    for query, label in LISTING_FILTERS:
        for r in fetch_listing(query, label, pages=pages, http_get=http_get):
            if r["slug"] in wanted:
                listing.setdefault(r["slug"], {}).setdefault(r["code"], r)

    order = {label: i for i, (_q, label) in enumerate(LISTING_FILTERS)}
    unmapped: set[int] = set()
    enus: dict[str, str] | None = None
    archetypes = []
    for a in sorted(picked, key=lambda x: -x["games"]):
        rows = sorted(listing.get(a["slug"], {}).values(),
                      key=lambda r: (order[r["filter"]], -r["games"]))
        versions, card_ids, listed = [], [], 0
        for r in rows:
            deck = decode_deck_code(r["code"], carddb)
            unmapped.update(deck["unmapped"])
            share = (round(r["games"] / a["games"], 4)
                     if r["filter"] == "default" and a["games"] else None)
            if r["filter"] == "default":
                listed += r["games"]
            versions.append({"deck_id": r["deck_id"], "name": r["name"],
                             "base_name": r["base_name"], "games": r["games"], "share": share,
                             "win_rate": r["win_rate"], "filter": r["filter"],
                             "url": f"https://hsmonk.com/decks/{r['deck_id']}" if r["deck_id"] else None,
                             "code": r["code"], **deck})
            _add_ids(card_ids, [c["id"] for c in deck["cards"]])
            for slots in deck["sideboard"].values():     # 副牌组里的牌(乐队经理/奇利亚斯)对局中也会打出
                _add_ids(card_ids, [c["id"] for c in slots])
        approx_source, unresolved = None, []
        if not versions:
            # 所有匿名榜单都没有成型牌表: 只能拿详情页的卡牌清单当近似卡池。页面只给了英文名,
            # 经英文可收藏卡表换成卡牌 ID; 换不到的是衍生物(不在牌表里), 不取, 名字留档。
            enus = enus if enus is not None else _enus_name_index(http_get)
            for name in parse_guide_tiles(http_get(f"{META_URL}/{a['slug']}")):
                cid = enus.get(_norm(name))
                if cid:
                    _add_ids(card_ids, [cid])
                else:
                    unresolved.append(name)
            approx_source = APPROX_SOURCE
        archetypes.append({
            "slug": a["slug"], "name": a["name"], "card_class": a["card_class"],
            "games": a["games"],
            "share_all": round(a["games"] / total_games, 4) if total_games else None,
            "share_class": round(a["games"] / sum(x["games"] for x in by_class[a["card_class"]]), 4),
            "win_rate": a["win_rate"],
            "listed_games": listed or None,
            "coverage": round(listed / a["games"], 3) if listed else None,
            "versions": versions, "card_ids": card_ids,
            "approx_source": approx_source, "approx_unresolved": unresolved})
    pool = {"schema": SCHEMA, "fetched_at": now.isoformat(timespec="seconds"),
            "generated_by": "league.metapool",
            "source": {"site": "HSMonk", "data_from": "Firestone", "meta_url": META_URL,
                       "listing_url": LIST_URL, "meta_updated": meta["updated"],
                       "scope": "Diamond-Legend, last 7 days (default filter)",
                       "total_games": total_games or None,
                       "filters": [label for _q, label in LISTING_FILTERS], "pages": pages},
            "per_class": per_class, "archetypes": archetypes,
            "unmapped": sorted(unmapped)}
    if owner:
        apply_owner_lists(pool, owner, carddb)
    return pool


def load_owner_lists(path: str | Path) -> dict | None:
    """读负责人牌表文件(data/league/owner-lists.json); 没有就返回 None。形状见那个文件的 note。"""
    p = Path(path)
    if not p.exists():
        return None
    owner = json.loads(p.read_text(encoding="utf-8"))
    if owner.get("schema") != "solostone-owner-lists/1":
        raise ValueError(f"owner lists schema 不认识: {owner.get('schema')}")
    return owner


def apply_owner_lists(pool: dict, owner: dict, carddb: CardDB) -> None:
    """把负责人牌表合并进对手池(原地): 删原型、加新原型、往已有原型追加版本。

    2026-12-20 起 build_pool 收尾调它(重建不再冲掉手加的表, tokens.txt 的同一条路);
    对现成的池文件也可以单独跑这一步(fetch_pool 的 --owner-file 不重抓)。
    games 记 0: 引擎侧 @原型名 抽版本时全零权重走均匀抽; filter 记 owner。
    """
    deleted = set(owner.get("deleted_slugs") or [])
    pool["archetypes"] = [a for a in pool["archetypes"] if a["slug"] not in deleted]

    def _version(entry: dict) -> dict:
        deck = decode_deck_code(entry["code"], carddb)
        unmapped = deck.pop("unmapped")
        if unmapped:
            pool.setdefault("unmapped", [])
            pool["unmapped"] = sorted(set(pool["unmapped"]) | set(unmapped))
        deck_id = hashlib.sha1(entry["code"].encode("utf-8")).hexdigest()[:12]
        return {"deck_id": deck_id, "name": entry["name"], "base_name": entry.get("base_name") or entry["name"],
                "games": 0, "share": None, "win_rate": None, "filter": "owner", "url": None,
                "code": entry["code"], **deck}

    for entry in owner.get("archetypes") or []:
        version = _version(entry)
        card_ids: list[str] = []
        _add_ids(card_ids, [c["id"] for c in version["cards"]])
        for slots in version["sideboard"].values():
            _add_ids(card_ids, [c["id"] for c in slots])
        if any(a["slug"] == entry["slug"] for a in pool["archetypes"]):
            raise ValueError(f"owner archetype 已在池里(要用 versions 追加, 不要整条重加): {entry['slug']}")
        pool["archetypes"].append({
            "slug": entry["slug"], "name": entry["name"], "card_class": entry["card_class"],
            "games": 0, "share_all": None, "share_class": None, "win_rate": None,
            "listed_games": None, "coverage": None,
            "versions": [version], "card_ids": card_ids,
            "approx_source": None, "approx_unresolved": []})

    for entry in owner.get("versions") or []:
        version = _version(entry)
        target = next((a for a in pool["archetypes"] if a["slug"] == entry["slug"]), None)
        if target is None:
            raise ValueError(f"owner version 的原型不在池里: {entry['slug']}")
        if any(v["code"] == version["code"] for v in target["versions"]):
            continue    # 同代码已在: 重跑合并要幂等。
        target["versions"].append(version)
        _add_ids(target["card_ids"], [c["id"] for c in version["cards"]])
        for slots in version["sideboard"].values():
            _add_ids(target["card_ids"], [c["id"] for c in slots])


# ---------- 从 hsmonk 存档扩池 ----------

_IMPLEMENTED_DUMP_REBUILD = (
    "COPYFILE_DISABLE=1 bash tools/league/container.sh "
    "'SOLOSTONE_DUMP_IMPLEMENTED=private/audit/implemented-dump.tsv "
    "dotnet run -c Release --project tests/league/LeagueProof.csproj -- --implemented-dump-only'")


def archive_code_index(html: str) -> dict[str, str]:
    """原型页的原始 HTML → 牌表编号 → 完整卡组代码。

    代码在页底的 Next.js 数据块里, 形如 "### 名\\n…\\n<代码>\\n#\\n# To use this deck…\\n
    # Deck from HSMonk: https://hsmonk.com/decks/<编号>"(与牌表库同款, 复用 _CODE_RE)。
    编号固定 12 位十六进制; 数据块里编号后面常紧跟下一段的行号(十六进制, 形如 "6b:[ …"),
    所以编号一律取十六进制串的前 12 位, 且串长超出 12 位时要求后面跟着行号的冒号才认 ——
    不满足就不认, 不猜。_deck_id 在牌表库行配对里比这更保守(配错比失败糟); 这里按编号
    连接, 拿错代码会被张数对账抓住(代码解出的张数对不上页里清单的合计就剔), 见
    expand_from_archive。页 JSON 里的 deck_code 字段是抓取窗口截断的半截代码, 一律不认。
    """
    cut = html.find("self.__next_f")
    payload = html[cut:].replace("\\/", "/") if cut >= 0 else ""
    codes: dict[str, str] = {}
    for m in _CODE_RE.finditer(payload):
        url = _DECK_URL_RE.search(payload, m.end(), m.end() + 600)
        if not url:
            continue
        run = url.group(1)
        if len(run) == 12 or (len(run) > 12 and payload[url.end()] == ":"):
            codes.setdefault(run[:12], m.group(0))
    return codes


def load_implemented(path: str | Path) -> dict[str, bool]:
    """引擎实现 dump(private/audit/implemented-dump.tsv, ImplementedDumpProof 落盘) → 卡牌 ID → 已实现。

    与 discovercov 同一口径: 实现状态只认引擎权威 dump, 文件不在、表头不对、残行/重复/非二值
    都响亮退出并给重建命令, 不猜。
    """
    path = Path(path)
    if not path.exists():
        raise SystemExit(f"实现 dump 不存在({path}): 可玩性闸只认引擎权威 dump。\n容器里重建:\n  "
                         + _IMPLEMENTED_DUMP_REBUILD)
    header = ["id", "implemented", "set", "type", "collectible"]
    lines = path.read_text(encoding="utf-8").splitlines()
    if not lines or lines[0].split("\t") != header:
        raise SystemExit(f"{path} 表头不是 {'/'.join(header)}: 请重新 dump。\n  " + _IMPLEMENTED_DUMP_REBUILD)
    rows: dict[str, bool] = {}
    for line in lines[1:]:
        if not line:
            continue
        row = line.split("\t")
        if len(row) < 5 or row[0] in rows or row[1] not in ("0", "1"):
            raise SystemExit(f"{path} 有残行、重复 id 或非二值({line[:40]}…): 请重新 dump。\n  "
                             + _IMPLEMENTED_DUMP_REBUILD)
        rows[row[0]] = row[1] == "1"
    return rows


def load_zilliax_art(path: str | Path | None = None) -> set[str]:
    """奇利亚斯的外观件(facts/league/catalogs/zilliax-art.json): 纯外观件不进对局, 不需要行为
    (cardcov 的 DeckbuildingRules.IsZilliaxArt 同款豁免)。目录是单键对象, 键是合体卡 TOY_330。"""
    path = Path(path) if path else (Path(__file__).resolve().parents[2] / "facts" / "league"
                                    / "catalogs" / "zilliax-art.json")
    data = json.loads(path.read_text(encoding="utf-8"))
    ids = next(iter(data.values())) if isinstance(data, dict) and len(data) == 1 else data
    return set(ids)


def expand_from_archive(pool: dict, archive_dir: str | Path, carddb: CardDB,
                        implemented: str | Path | dict[str, bool], *,
                        max_candidates: int = 8,
                        zilliax_art: set[str] | None = None) -> dict:
    """把 hsmonk 存档(private/hsmonk, 抓取落盘的 _index/_overview/<slug>.json)里尚未入池、页里
    带成型牌表的原型并进池(原地), 可玩性闸当场把关。返回报告 dict, 池在报告之外只按收录结果改。

    收录口径(负责人定过「没有卡组跳过」):
    - 只有页里有成型牌表(deck_url 带 12 位编号、原始页数据块里有完整卡组代码)的原型进;
      近似原型(页里没有成型牌表)跳过。已在池里的 slug 跳过(往现成原型追版本走 owner-lists 那条路)。
    - 可玩性闸: 版本牌表的主牌、副牌组(奇利亚斯外观件豁免)和英雄在引擎实现 dump 里全部已实现
      才算可玩; dbfId 解不出卡牌的版本同剔。不可玩的版本整副剔除——训练对局不能开出无行为卡;
      剔完一副不剩的原型整个不进(不占职业候选位)。
    - 一个职业的原型最多 max_candidates 个(Archetypes.MaxCandidates 的引擎闸, 超了装载即抛);
      候选按存档出场局数从多到少收, 收满为止, 被闸剔光的原型不占位。
    - share 口径与 build_pool 同款: share_all = games / 池文件 source.total_games(存档是另一天
      抓的, 归一分母保持全池一个); share_class = games / 存档全表该职业的局数和; 版本 share =
      该版本 games / 原型 games。filter 记 default(存档页就是 Diamond-Legend 近 7 天的默认口径)。
    """
    archive_dir = Path(archive_dir)
    impl = implemented if isinstance(implemented, dict) else load_implemented(implemented)
    art = zilliax_art if zilliax_art is not None else load_zilliax_art()
    index = json.loads((archive_dir / "_index.json").read_text(encoding="utf-8"))
    failed = {entry.split(" | ")[0] for entry in index.get("failed") or []}
    overview = {a["slug"]: a for a in
                json.loads((archive_dir / "_overview.json").read_text(encoding="utf-8"))["archetypes"]}
    class_sum: dict[str, int] = {}
    for row in overview.values():
        class_sum[row["cls"]] = class_sum.get(row["cls"], 0) + (row.get("games") or 0)
    total_games = (pool.get("source") or {}).get("total_games")
    in_pool = {a["slug"] for a in pool["archetypes"]}
    per_class: dict[str, int] = {}
    for a in pool["archetypes"]:
        per_class[a["card_class"]] = per_class.get(a["card_class"], 0) + 1

    report = {"archive": str(archive_dir), "pages": 0, "added": [], "skipped": [], "dropped": []}

    def skip(slug: str, reason: str, **detail) -> None:
        report["skipped"].append({"slug": slug, "reason": reason, **detail})

    candidates = []
    for page_path in sorted(archive_dir.glob("*.json")):
        if page_path.name.startswith("_"):
            continue
        report["pages"] += 1
        page = json.loads(page_path.read_text(encoding="utf-8"))
        slug = page.get("slug") or page_path.stem
        if slug in in_pool:
            skip(slug, "already-in-pool")
            continue
        if slug in failed:
            skip(slug, "fetch-failed")
            continue
        rows = []
        for row in page.get("lists") or []:
            matched = _DECK_URL_RE.search(row.get("deck_url") or "")
            if matched:
                rows.append({"name": row.get("name") or slug, "games": row.get("games") or 0,
                             "win_rate": row.get("win_rate"), "deck_id": matched.group(1),
                             "tiles": row.get("cards") or []})
        if not rows:
            skip(slug, "no-deck-lists")
            continue
        raw_path = archive_dir / "raw" / f"{slug}.html"
        codes = archive_code_index(raw_path.read_text(encoding="utf-8")) if raw_path.exists() else {}
        lists, seen_codes = [], set()
        for row in rows:
            code = codes.get(row["deck_id"])
            if not code:
                report["dropped"].append({"deck_id": row["deck_id"], "name": row["name"],
                                          "missing": ["code:not-in-page-payload"]})
                continue
            if code in seen_codes:
                continue                        # 同一卡组代码取先出现的一条(多档榜单同款去重)
            seen_codes.add(code)
            tile_count = sum(card.get("count") or 1 for card in row["tiles"])
            lists.append({**row, "code": code, "tile_count": tile_count})
        if not lists:
            skip(slug, "code-unrecoverable", lists=len(rows))
            continue
        games = (overview.get(slug) or {}).get("games")
        if not games:
            skip(slug, "no-archive-games")
            continue
        candidates.append({"page": page, "slug": slug, "games": games, "lists": lists})
    candidates.sort(key=lambda c: -c["games"])

    for c in candidates:
        page, slug, games, lists = c["page"], c["slug"], c["games"], c["lists"]
        cls = page["meta"]["player_class"]
        kept, dropped_here = [], []
        for row in lists:
            deck = decode_deck_code(row["code"], carddb)
            if deck["unmapped"]:
                dropped_here.append({"deck_id": row["deck_id"], "name": row["name"],
                                     "missing": [f"dbf:{d}" for d in deck["unmapped"]]})
                continue
            if deck["card_count"] != row["tile_count"]:
                # 代码解出的张数对不上页里卡牌清单的合计: 配对错了, 比失败糟, 整副剔。
                dropped_here.append({"deck_id": row["deck_id"], "name": row["name"],
                                     "missing": [f"code:tile-count {deck['card_count']} != {row['tile_count']}"]})
                continue
            missing = [card["id"] for card in deck["cards"] if not impl.get(card["id"], False)]
            for picks in deck["sideboard"].values():
                missing += [pick["id"] for pick in picks
                            if pick["id"] not in art and not impl.get(pick["id"], False)]
            missing += [hero for hero in deck["hero_ids"] if not impl.get(hero, False)]
            if missing:
                dropped_here.append({"deck_id": row["deck_id"], "name": row["name"],
                                     "missing": sorted(set(missing))})
                continue
            kept.append((row, deck))
        if dropped_here:
            report["dropped"] += dropped_here
        if not kept:
            skip(slug, "all-decks-unplayable", games=games, dropped=len(dropped_here))
            continue
        room = max_candidates - per_class.get(cls, 0)
        if room <= 0:
            skip(slug, "class-cap", games=games, playable=len(kept))
            continue
        listed = sum(row["games"] for row, _ in kept)
        card_ids: list[str] = []
        versions = []
        for row, deck in kept:
            versions.append({"deck_id": row["deck_id"], "name": row["name"], "base_name": row["name"],
                             "games": row["games"], "share": round(row["games"] / games, 4),
                             "win_rate": row["win_rate"], "filter": "default",
                             "url": f"https://hsmonk.com/decks/{row['deck_id']}",
                             "code": row["code"], **deck})
            _add_ids(card_ids, [card["id"] for card in deck["cards"]])
            for slots in deck["sideboard"].values():
                _add_ids(card_ids, [pick["id"] for pick in slots])
        pool["archetypes"].append({
            "slug": slug, "name": page["meta"]["name"], "card_class": cls, "games": games,
            "share_all": round(games / total_games, 4) if total_games else None,
            "share_class": round(games / class_sum.get(cls, 0), 4) if class_sum.get(cls) else None,
            "win_rate": page["meta"].get("win_rate"),
            "listed_games": listed or None,
            "coverage": round(listed / games, 3) if listed else None,
            "versions": versions, "card_ids": card_ids,
            "approx_source": None, "approx_unresolved": []})
        per_class[cls] = per_class.get(cls, 0) + 1
        report["added"].append({"slug": slug, "name": page["meta"]["name"], "card_class": cls,
                                "games": games, "versions": len(versions), "dropped": len(dropped_here)})
    return report


def write_pool(pool: dict, out: str | Path) -> Path:
    """原子落盘(临时文件 + os.replace): 中途崩溃不会留下半份对手池。"""
    out = Path(out)
    out.parent.mkdir(parents=True, exist_ok=True)
    tmp = out.with_name(out.name + ".tmp")
    tmp.write_bytes(json.dumps(pool, ensure_ascii=False, indent=1).encode("utf-8"))
    os.replace(tmp, out)
    return out


def print_summary(pool: dict) -> None:
    src = pool["source"]
    print(f"── 对手池 · HSMonk 狂野(更新于 {src['meta_updated']}, {src['total_games']} 局) · "
          f"{len(pool['archetypes'])} 个原型 ──")
    for a in pool["archetypes"]:
        ver = a["versions"]
        if a["coverage"] is not None:
            cov = f"成型牌表 {len(ver)} 套, 覆盖 {a['coverage']:.0%}"
        elif ver and any(v["filter"] == "owner" for v in ver):
            cov = f"负责人牌表 {len(ver)} 套"
        elif ver:
            cov = f"仅补档牌表 {len(ver)} 套(传说段位/近 20 天, 无覆盖率)"
        else:
            cov = "无成型牌表(用详情页卡池)"
        print(f"  {a['card_class']:<13} {a['name']:<28} {a['games']:>6} 局 "
              f"{(a['share_all'] or 0):6.1%} 胜率 {a['win_rate']}% | {cov} | 不同卡 {len(a['card_ids'])}")
    if pool["unmapped"]:
        print(f"  ! {len(pool['unmapped'])} 个 dbfId 映射不到卡表(卡表可能过旧): {pool['unmapped']}")
