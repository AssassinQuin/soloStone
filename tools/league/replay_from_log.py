"""读 Hearthstone 的 Power.log, 把每一局整理成匿名的重放记录, 交给引擎重放、逐步比对(校验引擎用)。

行解析交给 hslog(HearthSim 的日志解析库)。这个客户端有几十个枚举表里还没有的标签名, 带这些标签的行
解析不了就跳过: 都是酒馆战棋和新机制自用的标签, 不在要比对的可见状态里。BLOCK_START 是例外: 少了它,
它的 BLOCK_END 会把外面那一块关掉, 后面嵌着的块就升到了顶层, 多出一步; 所以它解析不了时把表里没有的
名字换成中性的再解析一次, 这一行照旧计进 skipped_lines。实体状态只认数据包自带的标签(SHOW_ENTITY、
TAG_CHANGE、HIDE_ENTITY): 日志行开头方括号里的区域会滞后一步, 不拿来定状态。

记录里只有重放要用的东西: 数字、卡牌 ID、区域和卡牌类型名。日志里的玩家名和账号只留在 hslog 的内存里,
不进记录; 日志的目录名、文件名可能是人随手起的(带着玩家名), 也不原样带进记录、输出文件名和标准输出。
日志和生成的记录都不入库, 路径由命令行给出。记录的格式见文末 RECORD FORMAT。

一局按"决定点"切成步(step): 本地玩家发出的一次 SendOption、回答的一次一般选择、对手在顶层发起的一个
动作块各算一步(本地玩家一次动作在日志里带出来的顶层动作块都算这一步; 对手的没有 SendOption, 只能一个
顶层动作块算一步, 他的连锁动作也会拆开); 对手的结束回合没有动作块, 在回合收尾处替他补一步。每步记下动作、
这一步里从牌库进了手牌的牌(按先后)、动作之前双方看得见的状态。引擎照着摆牌库顶重放这一步, 下一步之前先比状态。

用法: python -I -B tools/league/replay_from_log.py --out <目录> [--dump [--states]] [--game N ...] <Power.log> ...
    --game 从 1 数, 按日志里 CREATE_GAME 出现的次序。没有两个玩家、或者本地玩家一步都没动过的对局跳过。

RECORD FORMAT (solostone-replay/1), 每局一个 JSON 对象:
  format, source{session, game, start[, gametype, format]}
                                              来源: 会话名、第几局、开始时刻; 日志里有模式和赛制时带上。
                                              会话名: 日志目录叫 Hearthstone_年_月_日_时_分_秒 时是那个时刻,
                                              别的目录是 log- 加这个文件路径的摘要
  first_player, local_player                  玩家编号 1、2(日志里的 PLAYER_ID)
  players{"1": {hero, power, local}}          英雄卡、英雄技能的卡牌 ID
  mulligan{"1": {opening, keep, draws}}       开局发到的牌(按手牌位置)、留下的牌、第一步开始之前从牌库进了手牌
                                              而又不是开局发到的牌: 换牌补抽的, 加上先手第一回合开局抽的那张
  steps[]                                     每一步, 见下
  final                                       最后一步之后的状态
  result{winner}                              赢家的编号, 分不出是 0
  skipped_lines                               这一局解析不了、跳过的行数
  block_types{"PLAY": 次数, ...}               这一局每种块各出现过多少次(嵌套的也算)
  decks{"1": {"cards": [卡牌 ID, ...], "sideboards": {"来源 ID": [选件, ...]}}, ...}
                                              两副牌的牌表(按发牌顺序)和构筑类卡的边栏选件。只有引擎自己写的记录带
                                              (sim/league 的 RecordedGame), 重演方照单建牌, 同种子同顺序, 重演是
                                              确定性的; 日志写的记录没有这一项(牌库的内容客户端看不见)
  deck_lists{"1": [卡牌 ID, ...], ...}         两副牌里重演方回填得出的已知组成(可重复, 硬币不在内): 从牌库离开过的
                                              实体各记一份(开局发到的、换牌补抽、每一步的抽牌和被施放的、被销毁的、
                                              被召唤的), 按离开的先后排; 同一张实体洗回牌库再离开只记一份。日志写的
                                              记录带这一项; 引擎自己写的记录没有(它的 decks 就是完整牌表)。加载方
                                              按记录第一步之前的牌库张数收口(超出的部分和传说卡的第二份是洗回的
                                              重复记账); 没有这一项的老记录从离开事件自己推, 推完同样收口。
每一步(step):
  actor, kind                                 谁做的(玩家编号)、哪一类: option(本地玩家发了一个选项: 打出、攻击、
                                              用英雄技能、交易……)、choice(回答了一次一般选择)、end_turn(结束回合,
                                              两个玩家的都有)、block(对手在顶层发起的一个动作块)
  block                                       本地玩家自己那一下的动作块是哪一类(PLAY、ATTACK、POWER), 别的步上没有。
                                              交易没有动作块(日志里是 DECK_ACTION 块), 交易那一步的目标是它自己
  choice                                      一般选择的类型(GENERAL……), 只有 choice 步上有
  source, target                              动作的来源和目标, 见下; 结束回合两样都是 null
  position                                    摆的位置: 日志 SendOption 里 selectedPosition 的原样, 0 记成 null。
  branch                                      古神激活/泰坦技能用的那张技能牌的卡牌 ID（如 BE_017t5、TTN_903t4）:
                                              本地玩家取 POWER 选项的子选项(selectedSubOption)的实体；
                                              对手的块步取步里第一层 POWER 块的来源实体（必须是本步来源那只
                                              随从的技能牌, 同一个头多一个 t, 认不上就不记）。
                                              大多数步没有这一项（null 不写出）。
  pick                                        一般选择里选中的牌的卡牌 ID; 选项是替身, 记的是替身的(和原实体的一样)。
                                              别的步上是 null
  legal                                       本地玩家的 option 步和 end_turn 步上有: 那一刻合法的动作, 每项
                                              [来源的类型, 来源的卡牌 ID]; 结束回合不算在内。别的步上是 null
  draws, deck_bottom, deck_out, turn, state   这一步里进的牌、牌库底的牌(见下)、自己从牌库离开的牌(被施放的、被销毁的, 按玩家给卡牌 ID; 重演方补种回牌库再重做这一步)、全局回合数、动作之前的状态
动作的来源和目标写成 {player, zone, kind, pos, card}: 哪个玩家的、动作时在哪个区(HAND、PLAY……)、
什么类型的牌(MINION、SPELL、HERO、HERO_POWER、LOCATION……)、第几位(手牌和战场从 1 数, 英雄是 0)、
卡牌 ID(对手的牌到日志结束都没揭晓是 null)。draws 是 [玩家编号, 卡牌 ID 或 null] 的列表, 按进手牌的先后。带第三项的不用摆到牌库顶:
"bottom" 是这一步牌库底的牌(见 deck_bottom); "deck" 是从牌库中间挑出来的(挑中哪张见 pick)。
deck_bottom  {"1": [卡牌 ID, ...]} 或 null   只在打出和牌库底有关的卡那一步(日志不记牌库里的位置, 只能按卡牌 ID 认,
                                              见 DECK_BOTTOM)。交换(打出 TSC_908)那一步: 这一步开始时在牌库底的
                                              那几张, 从这一段的上面往下面排, 最后一个是最底下那张(手牌从左到右就是
                                              这个次序)。挑选(打出 WW_092)那一步: 选择提供出来的那几张, 照提供的次序
                                              (真实对局按这个次序逐张结算); 这几张哪一头朝着牌库底, 日志不记。
                                              引擎先把它们摆好, 再结算这一步。
state 是 {"turn": 全局回合数, "p1": {...}, "p2": {...}}, 每个玩家:
  mana, mana_left                             水晶数、剩的的法力
  hero{card, atk, health, armor, frozen, immune}
                                              血量是 HEALTH 减 DAMAGE(受伤只改 DAMAGE)
  board[]                                     战场从左到右: {card, kind, atk, health, pos, taunt, shield,
                                              stealth, frozen, silenced, immune, exhausted, reborn, windfury}
  hand[]                                      手牌从左到右的卡牌 ID(对手没揭晓的是 null); costs 是对应的费用
  power{card, used}, weapon{card, atk, durability}
                                              武器的耐久是 DURABILITY 减 DAMAGE
  deck, secrets                               牌库张数、奥秘数
"""
from __future__ import annotations

import argparse
import hashlib
import json
import logging
import re
import sys
from collections import Counter
from pathlib import Path

from hearthstone.enums import BlockType, CardType, ChoiceType, GameTag, GameType, OptionType, PlayState, Step, Zone
from hslog import LogParser
from hslog.packets import (Block, ChangeEntity, ChosenEntities, Choices, CreateGame, FullEntity, HideEntity,
                           Options, SendChoices, SendOption, ShowEntity, TagChange)
from hslog.player import PlayerReference

RECORD_FORMAT = "solostone-replay/1"
HAND_TYPES = {CardType.MINION, CardType.SPELL, CardType.WEAPON, CardType.LOCATION, CardType.HERO}
BOARD_TYPES = {CardType.MINION, CardType.LOCATION}
DONE_STATES = {PlayState.WON, PlayState.LOST, PlayState.TIED, PlayState.CONCEDED, PlayState.DISCONNECTED}
FLAG_TAGS = {"taunt": GameTag.TAUNT, "shield": GameTag.DIVINE_SHIELD, "stealth": GameTag.STEALTH,
             "frozen": GameTag.FROZEN, "silenced": GameTag.SILENCED, "immune": GameTag.IMMUNE,
             "exhausted": GameTag.EXHAUSTED, "reborn": GameTag.REBORN, "windfury": GameTag.WINDFURY}
ACTION_BLOCKS = {BlockType.PLAY, BlockType.ATTACK, BlockType.POWER}
# 效果和牌库底有关的卡: 交换(手牌换牌库底的牌)、挑选(看牌库底三张, 抽一张、销毁其余)。
DECK_BOTTOM = {"TSC_908": "swap", "WW_092": "pick"}
# 日志里的模式和赛制(DebugPrintGame) → 记录的 source 里对应的键名, 见 RECORD FORMAT。
MODE_KEYS = {"GameType": "gametype", "FormatType": "format"}
# 客户端的日志目录名: Hearthstone_ 加开始的时刻。别的目录名、文件名不往记录里带。
SESSION_RE = re.compile(r"Hearthstone_(\d{4}(?:_\d{2}){5})$")
# BLOCK_START 解析不了时, 表里没有的名字换成这两个中性的再试: 触发关键字生成器用不着, 块的类型换成 TRIGGER
# (和别的触发块一样, 只跟着外面那一块走, 不单独成步)。
SPARE_KEYWORD, SPARE_BLOCK = "TriggerKeyword=TAG_NOT_SET", "BlockType=TRIGGER"


def entity_id(ref) -> int | None:
    """数据包里的一处实体引用 → 实体号; 按名字引用而还没有实体号的玩家是 None。"""
    return ref.entity_id if isinstance(ref, PlayerReference) else ref


def name(value) -> str:
    """枚举成员或数字 → 记录里用的短名(HERO、PLAY、WON……)。"""
    return value.name if hasattr(value, "name") else str(value)


def new_mulligan() -> dict:
    return {"opening": [], "keep": [], "draws": []}


def _is_coin(card_id: str) -> bool:
    """硬币不是牌库里的牌: GAME_005, 或者尾巴是 COIN 加数字(别的活动币)。认法和重演方的引擎一致。"""
    return card_id == "GAME_005" or card_id.rsplit("_", 1)[-1].startswith("COIN") \
        and card_id.rsplit("_", 1)[-1][4:].isdigit()


class _Card:
    """日志里的一个实体: 卡牌 ID(没揭晓就是 None)和到此刻为止的标签。"""

    __slots__ = ("card_id", "tags")

    def __init__(self):
        self.card_id = None
        self.tags: dict = {}

    def left(self, total) -> int:
        """现在的血量、耐久: 标签里的上限减去 DAMAGE。日志里受伤、用掉耐久只改 DAMAGE, 不改 HEALTH、DURABILITY。"""
        return self.tags.get(total, 0) - self.tags.get(GameTag.DAMAGE, 0)


class _Game:
    """顺着数据包树走一遍攒出来的一局: 实体表、玩家、起手调度、步骤。"""

    def __init__(self, tree, skipped: int):
        self.tree = tree
        self.skipped = skipped
        self.game_entity = None
        self.cards: dict[int, _Card] = {}
        self.game_tags: dict = {}
        self.player_entities: dict[int, int] = {}     # 玩家编号 → 玩家实体号
        self.numbers: dict[int, int] = {}              # 玩家实体号 → 玩家编号
        self.current: dict[int, bool] = {}             # 玩家编号 → 现在是不是他的回合
        self.playstates: dict[int, object] = {}
        self.first_player = None
        self.local_player = None
        self.mulligans: dict[int, dict] = {}           # 玩家编号 → 开局发到的、留下的、补抽的(实体号)
        self.deck_reveals: dict[int, int] = {}         # 实体号 → 控制者: 从牌库离开过一次的实体(按先后)
        self.steps: list[dict] = []
        self.step: dict | None = None
        self.options: Options | None = None            # 最近的一份选项(只有本地玩家的会打印)
        self.offers: dict[int, Choices] = {}           # 选择号 → 提供出来的选择
        self.block_types: Counter = Counter()
        self.mode: dict = {}                            # 模式和赛制(GT_RANKED、FT_WILD 这样), 没有就不带

    # ---------- 实体、玩家 ----------

    def card(self, key: int) -> _Card:
        return self.cards.setdefault(key, _Card())

    def controller(self, key: int | None) -> int | None:
        number = self.cards[key].tags.get(GameTag.CONTROLLER) if key in self.cards else None
        return number if number in self.player_entities else None

    def player_number(self, ref) -> int | None:
        """按名字或实体号引用的玩家 → 玩家编号。"""
        if isinstance(ref, PlayerReference):
            if ref.player_id is not None:
                return ref.player_id
            ref = ref.entity_id
        return self.numbers.get(ref)

    def set_tag(self, key: int, tag, value):
        """记一个标签。牌从牌库进手牌的同时记一笔, 供引擎照着摆牌库顶; 从牌库离开的实体登记一次(按先后),
        牌库的已知组成按实体记, 不按离开事件记——同一张实体洗回牌库再离开不加第二份。"""
        card = self.card(key)
        was_in_deck = tag == GameTag.ZONE and card.tags.get(GameTag.ZONE) == Zone.DECK
        card.tags[tag] = value
        if tag == GameTag.ZONE and was_in_deck:
            number = self.controller(key)
            if number is not None:
                self.deck_reveals.setdefault(key, number)
            if value == Zone.HAND:
                self.note_draw(key)
            elif value != Zone.DECK and self.step is not None and number is not None:
                self.step["deck_out"].setdefault(number, []).append(key)
        number = self.numbers.get(key)
        if number is None:
            return
        if tag == GameTag.FIRST_PLAYER and value == 1:
            self.first_player = number
        elif tag == GameTag.CURRENT_PLAYER:
            self.current[number] = value == 1
        elif tag == GameTag.PLAYSTATE and value in DONE_STATES:
            self.playstates[number] = value

    def reference(self, key: int | None) -> dict | None:
        """动作的来源或目标在动作那一刻的样子。对手的牌这时还没揭晓, 卡牌 ID 和类型到收尾时补。"""
        if key is None or key not in self.cards:
            return None
        card = self.cards[key]
        return {"player": self.controller(key), "zone": name(card.tags.get(GameTag.ZONE, Zone.INVALID)),
                "kind": name(card.tags.get(GameTag.CARDTYPE, CardType.INVALID)),
                "pos": card.tags.get(GameTag.ZONE_POSITION) or 0, "card": card.card_id}

    def complete(self, ref: dict | None, key: int | None) -> dict | None:
        """收尾: 动作时没揭晓的卡牌 ID 和类型, 用日志后面揭晓的补上。"""
        if ref is None or key not in self.cards:
            return ref
        card = self.cards[key]
        if ref["card"] is None:
            ref["card"] = card.card_id
        if ref["kind"] == CardType.INVALID.name:
            ref["kind"] = name(card.tags.get(GameTag.CARDTYPE, CardType.INVALID))
        return ref

    # ---------- 状态 ----------

    def state(self) -> dict:
        state = {"turn": self.game_tags.get(GameTag.TURN)}
        for number, entity in self.player_entities.items():
            tags = self.cards[entity].tags
            hero = self.card(tags.get(GameTag.HERO_ENTITY))
            view = {"mana": tags.get(GameTag.RESOURCES, 0),
                    "mana_left": max(0, tags.get(GameTag.RESOURCES, 0) + (tags.get(GameTag.TEMP_RESOURCES) or 0)
                                     - (tags.get(GameTag.RESOURCES_USED) or 0)),
                    "hero": {"card": hero.card_id, "atk": hero.tags.get(GameTag.ATK, 0),
                             "health": hero.left(GameTag.HEALTH), "armor": hero.tags.get(GameTag.ARMOR, 0),
                             "frozen": hero.tags.get(GameTag.FROZEN) == 1, "immune": hero.tags.get(GameTag.IMMUNE) == 1},
                    "board": [], "hand": [], "costs": [], "power": None, "weapon": None, "deck": 0, "secrets": 0}
            # 没有位置标签的牌(对手刚抽的、刚揭晓的)排在最后: 日志不记对手手牌里的位置变动, 新进的牌照常在右端。
            mine = sorted(((key, card) for key, card in self.cards.items()
                           if card.tags.get(GameTag.CONTROLLER) == number),
                          key=lambda item: (0, item[1].tags.get(GameTag.ZONE_POSITION))
                          if item[1].tags.get(GameTag.ZONE_POSITION) else (1, 0))
            for key, card in mine:
                zone, kind = card.tags.get(GameTag.ZONE), card.tags.get(GameTag.CARDTYPE)
                if zone == Zone.PLAY and kind in BOARD_TYPES:
                    view["board"].append({"card": card.card_id, "kind": name(kind),
                                          "atk": card.tags.get(GameTag.ATK, 0), "health": card.left(GameTag.HEALTH),
                                          "pos": card.tags.get(GameTag.ZONE_POSITION),
                                          **{flag: card.tags.get(tag) == 1 for flag, tag in FLAG_TAGS.items()}})
                elif zone == Zone.HAND and (kind is None or kind in HAND_TYPES):
                    view["hand"].append(card.card_id)   # 对手的牌没揭晓: 记录里是 null
                    view["costs"].append(card.tags.get(GameTag.COST))
                elif zone == Zone.DECK:
                    view["deck"] += 1
                elif zone == Zone.SECRET:
                    view["secrets"] += 1
                elif zone == Zone.PLAY and kind == CardType.HERO_POWER:
                    view["power"] = {"card": card.card_id, "used": card.tags.get(GameTag.EXHAUSTED) == 1}
                elif zone == Zone.PLAY and kind == CardType.WEAPON:
                    view["weapon"] = {"card": card.card_id, "atk": card.tags.get(GameTag.ATK, 0),
                                      "durability": card.left(GameTag.DURABILITY)}
            state[f"p{number}"] = view
        return state

    # ---------- 步骤 ----------

    def close_step(self):
        if self.step is not None:
            self.mark_deck_bottom()
            self.finish_nested_ability()
            self.steps.append(self.step)
            self.step = None

    def note_nested_power(self, packet: Block):
        """这一步里面第一层的一块 POWER：泰坦的技能、古神的分支把技能牌当块来源记在日志里（SendOption 的
        subOption 只有本地玩家的选项里有，对手的块步带不上）。记下实体号，收尾时它揭晓了卡牌 ID、又是本步
        来源那只随从的技能牌（同一个头、多一个 t）就写成 branch——重演方不用再按首个技能猜
        （game-2026_12_11_08_46_21-07 第 50 步、12_08_18_56_32-13 第 53 步这一族：技能号空着，猜错耗一串）。
        认不上的不动：认错一个 branch 比缺一个更糟，头匹配是硬凭据。"""
        step = self.step
        if step is None or step.get("branch") is not None:
            return
        key = entity_id(packet.entity)
        if key is None or key not in self.cards:
            return
        step.setdefault("_abilities", []).append(key)

    def finish_nested_ability(self):
        step = self.step
        keys = step.pop("_abilities", None) or []
        source = step.get("_source")
        source_ref = step.get("source") or {}
        # 只认「场上随从发起的动作」：泰坦和古神的激活都从战场发起；手里打出的牌、法术带出来的 POWER 块
        # 即使实体名长得像也不算。
        if source is None or source not in self.cards or source_ref.get("zone") != "PLAY" \
                or source_ref.get("kind") != "MINION":
            return
        head = self.cards[source].card_id
        if head is None:
            return
        for key in keys:
            ability = self.cards[key].card_id if key in self.cards else None
            if ability is not None and ability.startswith(head) and ability[len(head):len(head) + 1] == "t":
                step["branch"] = ability
                return

    def original(self, key: int) -> int:
        """一般选择里的选项是替身(真实客户端在旁边建的复本, 带着原实体的号): 顺着链接找回原实体。"""
        for _ in range(4):
            link = self.cards[key].tags.get(GameTag.LINKED_ENTITY) or self.cards[key].tags.get(GameTag.COPIED_FROM_ENTITY_ID)
            if not link or link == key or link not in self.cards:
                return key
            key = link
        return key

    def played(self, step: dict) -> str | None:
        """这一步打出的牌若和牌库底有关, 返回它的种类(swap、pick); 同一张牌在战场上的攻击不算。"""
        source = self.cards.get(step.get("_source"))
        if step.get("block") == BlockType.PLAY.name and source is not None and source.card_id in DECK_BOTTOM:
            return DECK_BOTTOM[source.card_id]
        return None

    def mark_deck_bottom(self):
        """日志不记牌库里的位置(全是 0)。效果和牌库底有关的卡(DECK_BOTTOM)只能按卡牌 ID 认出来, 把这一步里
        牌库底的那几张记下来, 引擎照着摆好再结算这张卡。
        本地玩家打出 WW_092 之后, 挑选是单独的一步: 看的是哪几张要到那一步的选择里才看得到, 记回打出它的那一步
        (引擎在打出时就看牌库底那三张), 次序照选择提供的次序: 真实对局按这个次序逐张结算, 轮到选中的就抽上来,
        轮到没选中的就销毁; 所以 WW_441 排在选中的前面时, 它抽的牌先进手牌。"""
        step = self.step
        offered = step.pop("_offer", None) or []
        target, who, kind, bottom = step, None, None, []
        own = self.played(step)
        if own is not None:
            who, kind = step["source"]["player"], own
        elif step["kind"] == "choice" and self.steps and self.played(self.steps[-1]) == "pick":
            target, who, kind = self.steps[-1], self.steps[-1]["source"]["player"], "pick"
        if kind == "pick":
            bottom = offered
        elif kind == "swap":
            # 交换: 引擎把最底下那张放到手牌最右边, 所以手牌从左到右就是这一段从上面到下面
            bottom = [key for player, key in step["draws"] if player == who]
            bottom.sort(key=lambda key: self.cards[key].tags.get(GameTag.ZONE_POSITION) or 0)
        if kind is not None:
            step["_bottom"] = set(bottom)
            target["_bottom"] = set(bottom)
            target["_deck_bottom"] = {who: bottom}

    def open_step(self, **step):
        self.close_step()
        step.setdefault("source", None)
        step.setdefault("target", None)
        step.setdefault("position", None)
        step.setdefault("pick", None)
        step.setdefault("branch", None)
        step.setdefault("legal", None)
        step["turn"] = self.game_tags.get(GameTag.TURN)
        step["draws"] = []
        step["deck_out"] = {}
        step["state"] = self.state()
        self.step = step

    def note_draw(self, key: int):
        """一张牌从牌库进了手牌。开局调度阶段: 不在开局发到的那几张里的才是换牌补抽的
        (留下的那几张在换牌时会被报成先回牌库再进手牌); 其余记在正在走的这一步里。"""
        number = self.controller(key)
        if number is None:
            return
        if self.step is not None:
            self.step["draws"].append([number, key])
            return
        entry = self.mulligans.get(number)
        if entry is not None and key not in entry["opening"]:
            entry["draws"].append([number, key])

    def turn_ending(self):
        """回合收尾开始: 本地玩家的结束回合有 SendOption, 对手的没有, 替他补一步。"""
        actor = next((number for number, current in self.current.items() if current), None)
        if actor is None or actor == self.local_player:
            return
        self.open_step(actor=actor, kind="end_turn", source=None)

    # ---------- 数据包 ----------

    def feed(self, packet, depth: int):
        if isinstance(packet, CreateGame):
            self.game_entity = packet.entity
            for tag, value in packet.tags:
                self.game_tags[tag] = value
            for player in packet.players:
                key = entity_id(player.entity)
                self.player_entities[player.player_id] = key
                self.numbers[key] = player.player_id
                for tag, value in player.tags:
                    self.set_tag(key, tag, value)
        elif isinstance(packet, (FullEntity, ShowEntity, ChangeEntity)):
            key = entity_id(packet.entity)
            if key is not None:
                if packet.card_id:
                    self.card(key).card_id = packet.card_id
                for tag, value in packet.tags:
                    self.set_tag(key, tag, value)
        elif isinstance(packet, TagChange):
            key = entity_id(packet.entity)
            if key == self.game_entity:
                self.game_tags[packet.tag] = packet.value
                if packet.tag == GameTag.STEP and packet.value == Step.MAIN_END:
                    self.turn_ending()
            elif key is not None:
                self.set_tag(key, packet.tag, packet.value)
        elif isinstance(packet, HideEntity):
            # 客户端又看不见这张牌了: 区域以这一行为准。已经揭晓过的卡牌 ID 留着(抽进手牌、后来被弃掉的牌, 收尾时还要用)。
            self.set_tag(packet.entity, GameTag.ZONE, packet.zone)
        elif isinstance(packet, Options):
            self.options = packet
            self.find_local_player(packet)
        elif isinstance(packet, SendOption):
            self.sent_option(packet)
        elif isinstance(packet, Choices):
            self.offers[packet.id] = packet
            self.note_opening_hand(packet)
        elif isinstance(packet, SendChoices):
            self.sent_choices(packet)
        elif isinstance(packet, ChosenEntities):
            self.chosen(packet)
        elif isinstance(packet, Block):
            self.block_types[name(packet.type)] += 1
            if depth == 0 and packet.type in ACTION_BLOCKS:
                self.action_block(packet)
            elif depth == 1 and packet.type == BlockType.POWER:
                self.note_nested_power(packet)

    def note_opening_hand(self, packet: Choices):
        """换牌时提供出来的清单就是开局发到的牌(按手牌位置); 这些实体也登记进牌库的已知组成
        (发牌的区域步万一没走 deck→hand 那条路, 开局的牌也不漏)。"""
        number = self.player_number(packet.entity)
        if packet.type == ChoiceType.MULLIGAN and number is not None:
            self.mulligans.setdefault(number, new_mulligan())["opening"] = list(packet.choices)
            for key in packet.choices:
                self.deck_reveals.setdefault(key, number)

    def find_local_player(self, packet: Options):
        """选项里区域是手牌的实体只属于本地玩家。"""
        if self.local_player is not None:
            return
        for option in packet.options:
            key = entity_id(option.entity)
            if key in self.cards and self.cards[key].tags.get(GameTag.ZONE) == Zone.HAND:
                self.local_player = self.controller(key)
                return

    def sent_option(self, packet: SendOption):
        if self.local_player is None:
            return
        option, legal = None, []
        if self.options is not None:
            option = next((item for item in self.options.options if item.id == packet.option), None)
            for item in self.options.options:
                key = entity_id(item.entity)
                if item.error is None and item.type != OptionType.END_TURN and key in self.cards:
                    legal.append([name(self.cards[key].tags.get(GameTag.CARDTYPE, CardType.INVALID)), self.cards[key].card_id])
        if option is not None and option.type == OptionType.END_TURN:
            self.open_step(actor=self.local_player, kind="end_turn", source=None, legal=legal)
            return
        source = entity_id(option.entity) if option is not None else None
        # 分支（古神激活那类）：POWER 选项的子选项里选中的那一个，实体就是分支技能牌（如 BE_017t5 军团）。
        # 日志把它写得明明白白（DebugPrintOptions 的 subOption + SendOption 的 selectedSubOption），
        # 重演方不用再猜（第三批：多段激活的分支序列从此按记录作答）。
        branch = None
        if option is not None and 0 <= packet.suboption < len(option.options):
            branch_key = entity_id(option.options[packet.suboption].entity)
            if branch_key in self.cards:
                branch = self.cards[branch_key].card_id
        self.open_step(actor=self.local_player, kind="option", source=self.reference(source),
                       target=self.reference(packet.target) if packet.target else None,
                       position=packet.position or None, legal=legal, branch=branch)
        self.step["_source"], self.step["_target"] = source, packet.target or None

    def sent_choices(self, packet: SendChoices):
        offer = self.offers.get(packet.id)
        if self.local_player is None and offer is not None:
            self.local_player = self.player_number(offer.entity)
        if offer is None or self.local_player is None:
            return
        if offer.type == ChoiceType.MULLIGAN:
            self.mulligans.setdefault(self.local_player, new_mulligan())["keep"] = list(packet.choices)
        else:
            self.open_step(actor=self.local_player, kind="choice", choice=name(offer.type), pick=list(packet.choices))
            # 提供出来的那几张(替身找回原实体): 看牌库底的选择里, 这就是牌库底的那几张和它们的次序
            self.step["_offer"] = [self.original(key) for key in map(entity_id, offer.choices)
                                   if isinstance(key, int) and key in self.cards]

    def chosen(self, packet: ChosenEntities):
        """两个玩家的选择结果都会打印; 本地玩家那份已经由 SendChoices 记了, 这里只记对手的:
        换牌留下的牌, 和他在自己动作块里作的选择(对手的选择和动作在同一步里)。"""
        offer = self.offers.get(packet.id)
        number = self.player_number(packet.entity)
        if offer is None or number is None or number == self.local_player:
            return
        if offer.type == ChoiceType.MULLIGAN:
            self.mulligans.setdefault(number, new_mulligan())["keep"] = list(packet.choices)
        elif self.step is not None and self.step["actor"] == number and self.step["pick"] is None:
            self.step["pick"] = list(packet.choices)

    def action_block(self, packet: Block):
        """顶层的一个动作块: 紧跟在本地玩家 SendOption 后面、同一张牌的是他自己那一下, 其余是对手做的。本地玩家
        这一次动作带出来的第二个顶层块(日志里打出之后又跟着一个块)还是这一步: 他不发新的选项、不回答选择就
        不会有新的动作, 一次决定只算一步。"""
        key = entity_id(packet.entity)
        step = self.step
        if step is not None and step["kind"] == "option" and step.get("_source") == key:
            step["block"] = name(packet.type)
            return
        if step is not None and step["kind"] in ("option", "choice") and self.controller(key) == self.local_player:
            return
        target = entity_id(packet.target)
        self.open_step(actor=self.controller(key), kind="block", block=name(packet.type),
                       source=self.reference(key), target=self.reference(target) if target is not None else None)
        self.step["_source"], self.step["_target"] = key, target

    # ---------- 收尾 ----------

    def skip_reason(self) -> str | None:
        """这一局不成记录的原因(成记录是 None)。原因的名字是记进记录库 sessions.json 的代号, 改了要对上
        replay_store.py 的 REASONS。"""
        if len(self.player_entities) != 2:
            return "not_two_players"
        if sorted(self.player_entities) != [1, 2]:
            # 大厅里坐过别人的对局(大厅里见过的一局日志: 本地是 1 号, 对手是 3 号, 没有模式, 一局里 12 个 GAME_RESET)。
            # 记录里的玩家编号就是日志里的, 引擎的重放器只认 1、2 号。
            return "player_numbers_not_1_and_2"
        offered = sum(1 for entry in self.mulligans.values() if entry["opening"])
        if offered != 2:
            return "no_mulligan_for_both"
        if self.local_player not in self.player_entities:
            return "local_player_never_acted"
        return None

    def record(self, session: str, index: int) -> dict | None:
        if self.skip_reason() is not None:
            return None      # 不是两个人各换过一次牌的对局(酒馆战棋、练习之类), 或者本地玩家一步都没动过
        self.close_step()
        card_of = lambda key: self.cards[key].card_id if key in self.cards else None  # noqa: E731
        for step in self.steps:
            source, target = step.pop("_source", None), step.pop("_target", None)
            step["source"], step["target"] = self.complete(step["source"], source), self.complete(step["target"], target)
            bottom, deck_bottom = step.pop("_bottom", None), step.pop("_deck_bottom", None)
            picked = self.original(step["pick"][0]) if step["pick"] else None
            marks = {key: "bottom" for key in bottom} if bottom else {}
            if step["kind"] == "choice" and picked is not None and picked not in marks:
                marks[picked] = "deck"      # 从牌库里挑的(不在顶上也不在底下): 挑中哪张见 pick
            step["draws"] = [[who, card_of(key)] + ([marks[key]] if key in marks else []) for who, key in step["draws"]]
            # 这一步里自己从牌库离开的牌(被施放的、被销毁的——TLC_438 从牌库里施放法术的记录): 卡牌 ID 按
            # 玩家给出去, 重演方把它们补种回牌库再重做这一步。
            outs = step.pop("deck_out", None) or {}
            step["deck_out"] = {str(player): [card_of(key) for key in keys] for player, keys in outs.items()} or None
            step["pick"] = [card_of(key) for key in step["pick"]] if step["pick"] is not None else None
            step["deck_bottom"] = {str(player): [card_of(key) for key in keys] for player, keys in deck_bottom.items()} if deck_bottom else None
        mulligan = {}
        for number, entry in self.mulligans.items():
            mulligan[str(number)] = {"opening": [card_of(key) for key in entry["opening"]],
                                     "keep": [card_of(key) for key in entry["keep"]],
                                     "draws": [[who, card_of(key)] for who, key in entry["draws"]]}
        deck_lists = {number: self.deck_list(number) for number in self.player_entities}
        players = {}
        for number, entity in self.player_entities.items():
            power = next((key for key, card in self.cards.items()
                          if card.tags.get(GameTag.CARDTYPE) == CardType.HERO_POWER
                          and card.tags.get(GameTag.CONTROLLER) == number), None)
            players[str(number)] = {"hero": card_of(self.cards[entity].tags.get(GameTag.HERO_ENTITY)),
                                    "power": card_of(power), "local": number == self.local_player}
        won = [number for number, value in self.playstates.items() if value == PlayState.WON]
        return {"format": RECORD_FORMAT,
                "source": {"session": session, "game": index, "start": str(self.tree.ts)[:12], **self.mode},
                "first_player": self.first_player, "local_player": self.local_player, "players": players,
                "mulligan": mulligan, "steps": self.steps, "final": self.state(),
                "result": {"winner": won[0] if len(won) == 1 else 0},
                "skipped_lines": self.skipped, "block_types": dict(self.block_types),
                "deck_lists": {str(number): ids for number, ids in sorted(deck_lists.items())}}

    def deck_list(self, number):
        """这一方的牌库里重演方回填得出的已知组成: 从牌库离开过一次的实体各记一份(按离开先后), 可重复
        (两份真牌是两个实体); 硬币不是牌库里的, 不算——认法和重演方 ReplayCapture.IsCoin 一致。同一张
        实体洗回牌库再离开(恩佐斯死了洗回、再抽起、再死那族)不加第二份, 所以可重复的清单仍是真牌库组成
        的下界; 没揭晓的实体还是不知道, 不进清单, 重演方拿填充卡补足。"""
        known = []
        for key, controller in self.deck_reveals.items():
            if controller != number:
                continue
            card_id = self.cards[key].card_id if key in self.cards else None
            if card_id and not _is_coin(card_id):
                known.append(card_id)
        return known


class PlayerNames:
    """读一局日志时顺带记下每个玩家叫过什么(名字 → 玩家编号), 给裁剪日志换代号用(replay_store.py)。
    日志里同一个玩家可能不止一个名字: DebugPrintGame 报的名字和别的行里用的昵称不一样(见过的一局里一个玩家
    一个 20 个字符、不带 #, 另一个 11 个字符、带 #)。只认 DebugPrintGame 那一个的话, 别的写法里的名字换不掉, 换过
    代号的日志里同一个玩家就成了两个人(那一局对手的留牌因此记不上)。所以不自己认名字: hslog 把它们归到了同一个
    玩家上, 只在它按名字建玩家、找玩家的那个入口上(create_or_update_player, 名字的查找就在它里面)各记一笔——
    名字 → 它给的那个玩家引用(编号要到读完才齐, 最后再取)。"""

    def __init__(self):
        self.refs: dict[str, PlayerReference] = {}
        self.manager = None

    def attach(self, parser: LogParser) -> None:
        self.manager = parser.player_manager
        inner = self.manager.create_or_update_player

        def noted(*args, **kwargs):
            found = inner(*args, **kwargs)
            name = kwargs.get("name", args[0] if args else None)
            if isinstance(name, str) and name and found is not None:
                self.refs.setdefault(name, found)
            return found

        self.manager.create_or_update_player = noted

    def seats(self) -> dict[str, int]:
        """名字 → 玩家编号; 没归到哪个玩家上的记 0。以 hslog 登记表里现在的那个为准(读的过程中它可能把两个引用并成一个)。"""
        registered = getattr(self.manager, "_players_by_name", {})
        return {name: (registered.get(name) or reference).player_id or 0 for name, reference in self.refs.items()}


def read_log(path: Path, on_parser=None):
    """读一个 Power.log, 逐局产出 (这一局的解析器, 跳过的行数)。CREATE_GAME 之前的内容不属于任何一局。
    每一局用一个新解析器: hslog 按玩家名记账, 同一个账号这局是 1 号、下局可能是 2 号, 沿用会报前后不一致。
    on_parser: 每局新建解析器之后、读它的行之前调用一次(挂 PlayerNames 用)。"""
    parser, skipped = None, 0
    with open(path, encoding="utf-8", errors="replace") as handle:
        for line in handle:
            if "GameState." not in line:
                continue
            if "DebugPrintPower() - CREATE_GAME" in line:
                if parser is not None and parser.games:
                    yield parser, skipped
                parser, skipped = LogParser(), 0
                if on_parser is not None:
                    on_parser(parser)
            if parser is not None:
                skipped += _read_line(parser, line)
    if parser is not None and parser.games:
        yield parser, skipped


class _Quiet(logging.Filter):
    """读日志的那一下挂在根记录器上。hslog 对付不了的一行用 logging.warning 打出那一行的原文(可能带玩家名),
    走的是根记录器: 这一下一条都不放行。只挂过滤器, 不动全局的日志开关, 调用方自己的设置原样不变。"""

    def filter(self, record) -> bool:
        return False


QUIET = _Quiet()


def _read_line(parser: LogParser, line: str) -> int:
    """读一行, 返回这一行是不是被跳过了。"""
    logging.root.addFilter(QUIET)
    try:
        return _parse(parser, line)
    finally:
        logging.root.removeFilter(QUIET)


def _parse(parser: LogParser, line: str) -> int:
    try:
        parser.read_line(line)
        return 0
    except Exception:  # noqa: BLE001  枚举表里没有的标签名等: 跳过这一行, 记一笔; 异常文字里带日志原文, 不打印
        pass
    if "BLOCK_START " in line:
        # 少了这一行块树会错一层(见文件头): 表里没有的名字换成中性的再解析一次, 这一行照旧算跳过
        keyword = re.sub(r"TriggerKeyword=\S+", SPARE_KEYWORD, line, count=1)
        for spare in (keyword, re.sub(r"BlockType=\S+", SPARE_BLOCK, keyword, count=1)):
            if spare != line:
                try:
                    parser.read_line(spare)
                    break
                except Exception:  # noqa: BLE001
                    continue
    return 1


def walk(node, depth: int = 0):
    for packet in node.packets:
        yield packet, depth
        if hasattr(packet, "packets"):
            yield from walk(packet, depth + 1)


def session_name(path: Path) -> str:
    """记录里的会话名。客户端的日志目录叫 Hearthstone_年_月_日_时_分_秒, 取那个时刻。别的目录名、文件名是人
    随手起的, 可能带着玩家名, 不带进记录、输出文件名和标准输出: 换成这个文件路径的摘要, 同一个文件总是同一个。"""
    found = SESSION_RE.search(path.parent.name)
    if found:
        return found.group(1)
    return "log-" + hashlib.sha256(str(path.resolve()).encode("utf-8")).hexdigest()[:12]


def build_game(parser: LogParser, skipped: int, session: str, index: int) -> tuple[dict | None, str | None]:
    """一局的记录, 和它不成记录的原因(成记录是 None, 见 _Game.skip_reason)。战棋(日志里的 GameType)一上来就跳过:
    一局几百个动作块、几十个玩家, 攒步骤白花时间。"""
    if parser.game_meta.get("GameType") == GameType.GT_BATTLEGROUNDS:
        return None, "battlegrounds"
    game = _Game(parser.games[0], skipped)
    for packet, depth in walk(parser.games[0]):
        game.feed(packet, depth)
    game.mode = {MODE_KEYS[key]: name(value) for key, value in parser.game_meta.items() if key in MODE_KEYS}
    record = game.record(session, index)
    return record, None if record is not None else game.skip_reason()


def build(parser: LogParser, skipped: int, session: str, index: int) -> dict | None:
    """一局的记录; 不成记录的局(两个人没各换过一次牌, 或者本地玩家一步都没动过)是 None。原因见 build_game。"""
    return build_game(parser, skipped, session, index)[0]


def dump(record: dict, states: bool):
    source = record["source"]
    print(f"== {source['session']} game {source['game']} {source['start']}: first {record['first_player']},"
          f" local {record['local_player']}, {len(record['steps'])} steps, result {record['result']},"
          f" skipped lines {record['skipped_lines']}")
    for number, player in record["players"].items():
        mulligan = record["mulligan"].get(number, {})
        print(f"   player {number}: hero {player['hero']} power {player['power']}{' (local)' if player['local'] else ''};"
              f" opening {mulligan.get('opening')} keep {mulligan.get('keep')} redraw {mulligan.get('draws')}")
    for number, step in enumerate(record["steps"], 1):
        actor, target = step.get("source") or {}, step.get("target")
        print(f"{number:3d} turn {step['turn']} p{step['actor']} {step['kind']} {step.get('block', '')}"
              f" {actor.get('card')} {actor.get('kind')} {actor.get('zone')}"
              f" -> {None if target is None else (target.get('card'), target.get('kind'), target.get('player'), target.get('pos'))}"
              f" pos {step.get('position')} pick {step.get('pick')} draws {step['draws']}")
        if states:
            for who in ("p1", "p2"):
                view = step["state"][who]
                board = " ".join(f"{m['card']} {m['atk']}/{m['health']}" for m in view["board"])
                # 本地玩家的手牌有卡牌 ID; 对手的只看张数。
                hand = view["hand"] if who == f"p{record['local_player']}" else len(view["hand"])
                print(f"        {who}: mana {view['mana_left']}/{view['mana']} hero {view['hero']['health']}"
                      f"+{view['hero']['armor']} atk {view['hero']['atk']} | {board} | hand {hand}"
                      f" | deck {view['deck']} | weapon {view['weapon']}")


def main(argv=None) -> int:
    ap = argparse.ArgumentParser(description="读 Power.log, 生成匿名的重放记录")
    ap.add_argument("logs", nargs="+", type=Path)
    ap.add_argument("--out", type=Path, help="记录写到的目录(不入库); 不给就只打印摘要")
    ap.add_argument("--dump", action="store_true", help="在标准输出打印每一局的摘要")
    ap.add_argument("--states", action="store_true", help="摘要里带上每一步之前的状态(要配 --dump)")
    ap.add_argument("--game", type=int, action="append", help="只处理每个文件里的第几局(从 1 数, 可重复)")
    args = ap.parse_args(argv)
    if args.out:
        args.out.mkdir(parents=True, exist_ok=True)
    for path in args.logs:
        session = session_name(path)      # 文件名、目录名不打印: 可能带着玩家名
        records, skipped = 0, 0
        for index, (parser, lines_skipped) in enumerate(read_log(path), 1):
            if args.game and index not in args.game:
                continue
            record = build(parser, lines_skipped, session, index)
            if record is None:
                skipped += 1
                continue
            records += 1
            if args.out:
                out = args.out / f"game-{session}-{index:02d}.json"
                out.write_text(json.dumps(record, ensure_ascii=False, indent=1), encoding="utf-8")
            if args.dump:
                dump(record, args.states)
        print(f"{session}: {records} record(s){'' if args.out else ' (not written)'},"
              f" {skipped} game(s) skipped")
    return 0


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main())
