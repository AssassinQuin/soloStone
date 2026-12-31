"""读 Power.log 生成匿名重放记录(tools/league/replay_from_log.py)。

日志是测试里拼出来的合成 Power.log: 写进临时目录, 再喂给生成器。每种行的格式照 hslog 1.20.0 的正则
(hslog/tokens.py), 先后的次序照真实的对局: 开局发牌 → DebugPrintGame 报模式、赛制、玩家名 → 两边的
MULLIGAN 清单 → 本地玩家 SendChoices → 双方的 EntitiesChosen → 轮流走。玩家用假名, 方括号里的
entityName 写占位词; 卡牌的类型、费用、数值照仓库的卡表。
"""
import contextlib
import io
import json
import logging
import sys
from datetime import datetime, timedelta
from pathlib import Path
import unittest
from unittest import mock

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "tools"))

try:
    from hearthstone.enums import BlockType, GameTag  # noqa: E402

    from league import replay_from_log as replay  # noqa: E402
except ImportError as missing:  # 重演链要 hslog/hearthstone：宿主解释器没有（训练 venv 里有），整组跳过
    raise unittest.SkipTest(f"hslog/hearthstone are not in this Python (the training venv has it): {missing}")

from league_case import LeagueCase  # noqa: E402

POWER = "GameState.DebugPrintPower()"
GAME_INFO = "GameState.DebugPrintGame()"
CHOICES = "GameState.DebugPrintEntityChoices()"
SENT_CHOICES = "GameState.SendChoices()"
CHOSEN = "GameState.DebugPrintEntitiesChosen()"
OPTIONS = "GameState.DebugPrintOptions()"
SENT_OPTION = "GameState.SendOption()"

ANN, BOB = "Ann#1111", "Bob#2222"                  # 假名
COIN = "MUDAN_COIN1"                               # 硬币: 建出来就在手牌里, 没从牌库里出来
TOO_EXPENSIVE = "REQ_ENOUGH_MANA"                  # 选项行里法力不够的报错名
UNLISTED_TAG = "NOT_IN_THE_ENUM_TABLE"             # 枚举表(GameTag)里没有的标签名
UNLISTED_KEYWORD = "NOT_A_TRIGGER_KEYWORD"         # 枚举表(GameTag)里没有的触发关键字
UNLISTED_BLOCK = "NOT_A_BLOCK_TYPE"                # 枚举表(BlockType)里没有的块类型
SESSION_DIR = "Hearthstone_2026_12_09_10_00_00"    # 真实的日志目录名: Hearthstone_ 加开始的时刻

# 用到的牌: 卡牌 ID → (类型, 费用[, 攻击, 生命]; 武器的最后一项是耐久, 卡表里也记在 health 下)。
CARDS = {
    "CS2_168": ("MINION", 1, 2, 1),
    "CS2_120": ("MINION", 2, 2, 3),
    "CS2_106": ("WEAPON", 2, 3, 2),
    "SW_075": ("MINION", 1, 1, 1),
    "TSC_908": ("MINION", 1, 1, 3),      # 战吼: 手牌换牌库底的牌
    "WW_092": ("SPELL", 1),              # 看牌库底三张, 抽一张、销毁其余
    "WW_441": ("SPELL", 3),              # 被销毁也抽两张
    "TLC_451": ("SPELL", 0),             # 从牌库里发现一张
    "GDB_125": ("SPELL", 0),             # 可交易
    "LOOT_017": ("SPELL", 1),
    "EX1_308": ("SPELL", 1),             # 随机弃一张
    "MIS_027": ("SPELL", 3),
    "TTN_463": ("SPELL", 4),
    "DAL_602": ("SPELL", 2),
    "BT_300": ("SPELL", 6),
    COIN: ("SPELL", 0),
}
HEROES = {1: ("HERO_07", "HERO_07bp"), 2: ("HERO_08", "HERO_08bp")}
# RECORD FORMAT 里列的字段; 步骤上的 block、choice 只在有的步上有。
RECORD_FIELDS = {"format", "source", "first_player", "local_player", "players", "mulligan", "steps", "final",
                 "result", "skipped_lines", "block_types", "deck_lists"}
STEP_FIELDS = {"actor", "kind", "source", "target", "position", "pick", "branch", "legal", "draws", "deck_bottom",
               "deck_out", "turn", "state", "block", "choice"}
VIEW_FIELDS = {"mana", "mana_left", "hero", "board", "hand", "costs", "power", "weapon", "deck", "secrets"}


class _Log:
    """合成 Power.log。方括号里写的是日志到上一行为止看到的样子(区域滞后一步), 所以每个实体的现状
    另记在 entities 里: 实体号 → [卡牌 ID, 日志揭晓到的卡牌 ID, 区域, 位置, 控制者]。"""

    def __init__(self, start="10:00:00"):
        self.lines = []
        self.clock = datetime.strptime(start, "%H:%M:%S")
        self.entities = {}
        self.names = {}                  # 玩家编号 → 名字
        self.next_id = 4                 # 1 是 GameEntity, 2、3 是两个玩家

    def line(self, method, message):
        self.lines.append(f"D {self.clock:%H:%M:%S.%f}0 {method} - {message}\n")
        self.clock += timedelta(milliseconds=1)

    def power(self, message):
        self.line(POWER, message)

    def info(self, message):
        """DebugPrintGame: 模式、赛制、玩家名。"""
        self.line(GAME_INFO, message)

    def tags(self, *pairs):
        """实体块里的初始标签行, 只能紧跟在 FULL_ENTITY、Player 这些行后面。"""
        for tag, value in pairs:
            self.power(f"tag={tag} value={value}")

    def bracket(self, key):
        _, seen, zone, pos, player = self.entities[key]
        return (f"[entityName=Unnamed id={key} zone={zone} zonePos={pos} cardId={seen or ''} "
                f"player={player}]")

    def _set(self, key, tag, value):
        card, seen, zone, pos, player = self.entities[key]
        if tag == "ZONE":
            zone, pos = value, 0
        elif tag == "ZONE_POSITION":
            pos = value
        elif tag == "CONTROLLER":
            player = value
        self.entities[key] = [card, seen, zone, pos, player]

    def create(self, card, player, hidden, zone, pos=0, **tags):
        """FULL_ENTITY。牌库里的牌、对手手里的牌没揭晓: CardID 留空。"""
        key, self.next_id = self.next_id, self.next_id + 1
        self.entities[key] = [card, None if hidden else card, zone, pos, player]
        self.power(f"FULL_ENTITY - Creating ID={key} CardID={'' if hidden else card}")
        self.tags(("CONTROLLER", player), *tags.items(), ("ZONE", zone))
        if pos:
            self.tags(("ZONE_POSITION", pos))
        return key

    def hidden(self, card, player):
        """牌库里的一张牌; card 是它真正的卡牌 ID, 只有测试知道。"""
        return self.create(card, player, True, "DECK")

    def visible(self, card, player, zone, pos=0, **tags):
        return self.create(card, player, False, zone, pos, **tags)

    def show(self, key, **tags):
        """SHOW_ENTITY: 这张牌向本地玩家揭晓, 后面跟着它现在的标签。"""
        self.power(f"SHOW_ENTITY - Updating Entity={self.bracket(key)} CardID={self.entities[key][0]}")
        self.entities[key][1] = self.entities[key][0]
        self.tags(*tags.items())
        for tag, value in tags.items():
            self._set(key, tag, value)

    def tag(self, key, tag, value):
        self.power(f"TAG_CHANGE Entity={self.bracket(key)} tag={tag} value={value}")
        self._set(key, tag, value)

    def hide(self, key, zone):
        """HIDE_ENTITY: 客户端又看不见这张牌了, 新区域只写在 value 里。"""
        self.power(f"HIDE_ENTITY - Entity={self.bracket(key)} tag=ZONE value={zone}")
        self._set(key, "ZONE", zone)

    def ptag(self, number, tag, value):
        """玩家实体的标签变化: 按名字引用。"""
        self.power(f"TAG_CHANGE Entity={self.names[number]} tag={tag} value={value}")

    def gtag(self, tag, value):
        """GameEntity 的标签变化。"""
        self.power(f"TAG_CHANGE Entity=GameEntity tag={tag} value={value}")

    def block(self, kind, key, target="0", trigger="TAG_NOT_SET"):
        """BLOCK_START。触发块的 trigger 是它的 TriggerKeyword; 别的块没有触发, 照日志的写法填 TAG_NOT_SET。"""
        self.power(f"BLOCK_START BlockType={kind} Entity={self.bracket(key)} EffectCardId= EffectIndex=0 "
                   f"Target={target} SubOption=-1 TriggerKeyword={trigger}")

    def deaths(self, keys):
        """顶层的一个 DEATHS 块: 这几个随从死掉, 进墓地。"""
        self.power("BLOCK_START BlockType=DEATHS Entity=GameEntity EffectCardId= EffectIndex=1 "
                   "Target=0 SubOption=-1")
        for key in keys:
            self.tag(key, "ZONE", "GRAVEYARD")
        self.end_block()

    def end_block(self):
        self.power("BLOCK_END")

    def choices(self, choice_id, number, kind, keys, least=0):
        """DebugPrintEntityChoices: 提供给一个玩家的选择(换牌的清单、一般选择)。"""
        self.line(CHOICES, f"id={choice_id} Player={self.names[number]} TaskList=1 ChoiceType={kind} "
                           f"CountMin={least} CountMax={max(least, len(keys))}")
        self.line(CHOICES, "Source=GameEntity")
        for i, key in enumerate(keys):
            self.line(CHOICES, f"Entities[{i}]={self.bracket(key)}")

    def send_choices(self, choice_id, kind, keys):
        """SendChoices: 本地玩家发出去的选择。"""
        self.line(SENT_CHOICES, f"id={choice_id} ChoiceType={kind}")
        for i, key in enumerate(keys):
            self.line(SENT_CHOICES, f"m_chosenEntities[{i}]={self.bracket(key)}")

    def chosen(self, choice_id, number, keys):
        """DebugPrintEntitiesChosen: 一个玩家选了什么, 两边的都会打印。"""
        self.line(CHOSEN, f"id={choice_id} Player={self.names[number]} EntitiesCount={len(keys)}")
        for i, key in enumerate(keys):
            self.line(CHOSEN, f"Entities[{i}]={self.bracket(key)}")

    def option(self, option_id, key, error, targets=()):
        """DebugPrintOptions 里的一项。手牌里的牌、英雄技能、攻击都是 POWER; 结束回合的 mainEntity 留空。"""
        if key is None:
            self.line(OPTIONS, f"option {option_id} type=END_TURN mainEntity= error=INVALID errorParam=")
            return
        self.line(OPTIONS, f"option {option_id} type=POWER mainEntity={self.bracket(key)} "
                           f"error={error or 'NONE'} errorParam=")
        for i, target in enumerate(targets):
            self.line(OPTIONS, f"target {i} entity={self.bracket(target)} error=NONE errorParam=")

    def send_option(self, option, target=0, position=0):
        """SendOption。目标和位置都不是负的: 正则里 selectedTarget、selectedPosition 只认数字。"""
        self.line(SENT_OPTION, f"selectedOption={option} selectedSubOption=-1 selectedTarget={target} "
                               f"selectedPosition={position}")

    def text(self):
        return "".join(self.lines)


class _Game:
    """照真实对局的次序走的一局。first、local 是玩家编号。手牌的先后记在 hand 里: 本地玩家的手牌位置
    每变一次都重新报(真实日志如此), 对手的只有开局发牌时报。"""

    def __init__(self, log, *, names, first, local, start, mode=("GT_RANKED", "FT_WILD")):
        self.log, self.names, self.first, self.local, self.mode = log, names, first, local, mode
        log.names, log.clock = names, datetime.strptime(start, "%H:%M:%S")
        self.hand = {1: [], 2: []}       # 玩家编号 → 手牌里的实体号, 从左到右
        self.count = 0                   # 选项号、选择号共用的计数
        self.turn = 0                    # 全局回合数
        self.hero, self.power = {}, {}

    @property
    def other(self):
        return 3 - self.local

    def card(self, key):
        return self.log.entities[key][0]

    def create(self):
        """CREATE_GAME、GameEntity、两个玩家、英雄和英雄技能; 先手是谁一开始就定下。"""
        log = self.log
        log.power("CREATE_GAME")
        log.power("GameEntity EntityID=1")
        log.tags(("TURN", 0))
        for number in (1, 2):
            self.hero[number], self.power[number] = 2 * number + 2, 2 * number + 3
            log.power(f"Player EntityID={number + 1} PlayerID={number} "
                      f"GameAccountId=[hi={2 * number - 1} lo={2 * number}]")
            log.tags(("PLAYER_ID", number), ("HERO_ENTITY", self.hero[number]), ("RESOURCES", 0))
        log.next_id = 4
        for number, (card, power) in HEROES.items():
            log.visible(card, number, "PLAY", CARDTYPE="HERO", HEALTH=30)
            log.visible(power, number, "PLAY", CARDTYPE="HERO_POWER")
        log.power(f"TAG_CHANGE Entity={self.first + 1} tag=CURRENT_PLAYER value=1")
        log.power(f"TAG_CHANGE Entity={self.first + 1} tag=FIRST_PLAYER value=1")

    def deck(self, number, cards):
        """牌库, 从上往下。cards 是每一张的卡牌 ID, None 是测试也不知道的牌。返回每一张的实体号。"""
        return [self.log.hidden(card, number) for card in cards]

    def to_hand(self, number, key, pos=None):
        """一张牌进手牌。本地玩家的牌进手牌时揭晓, 位置排到最后(或者 pos); 对手的牌只报进了手牌,
        位置只有 pos 不是 None 的时候才报。"""
        log, hand = self.log, self.hand[number]
        if number == self.local:
            pos = len(hand) + 1 if pos is None else pos
            if log.entities[key][1] is None:
                kind, cost = CARDS[self.card(key)][:2]
                stats = dict(zip(("ATK", "DURABILITY" if kind == "WEAPON" else "HEALTH"),
                                 CARDS[self.card(key)][2:]))
                log.show(key, CONTROLLER=number, CARDTYPE=kind, COST=cost, ZONE="HAND", **stats)
            else:
                log.tag(key, "ZONE", "HAND")
            log.tag(key, "ZONE_POSITION", pos)
        else:
            log.tag(key, "ZONE", "HAND")
            if pos is not None:
                log.tag(key, "ZONE_POSITION", pos)
        hand.insert((pos or len(hand) + 1) - 1, key)

    def from_hand(self, number, key, zone, pos=0):
        """一张牌离开手牌去 zone(在那儿是第 pos 位); 本地玩家手牌里排后面的牌往前挪。"""
        log, hand = self.log, self.hand[number]
        at = hand.index(key)
        log.tag(key, "ZONE", zone)
        if pos:
            log.tag(key, "ZONE_POSITION", pos)
        hand.remove(key)
        if number == self.local:
            for place, other in enumerate(hand[at:], at + 1):
                log.tag(other, "ZONE_POSITION", place)

    def deal(self, number, cards):
        """开局发到手的牌, 按手牌位置从左到右。实体号倒着发(排在最右边的先建), 所以实体号的次序和手牌位置
        不是一回事。"""
        keys = [self.log.hidden(card, number) for card in reversed(cards)]
        keys.reverse()
        for pos, key in enumerate(keys, 1):
            self.to_hand(number, key, pos)
        return keys

    def mulligan(self, keep, replace=None, offer=(1, 2), send=True):
        """换牌。offer 里的玩家各有一份 MULLIGAN 清单; send 时本地玩家发出留下的牌(SendChoices), 两边的
        结果都打印(EntitiesChosen), 然后换掉的回牌库、留下的被报成先回牌库再进手牌、再补抽。
        keep: {玩家编号: [留下的实体号]}; replace: {玩家编号: [补抽的实体号, 按先后]}。"""
        log = self.log
        keep, replace = keep or {}, replace or {}
        log.gtag("STEP", "BEGIN_MULLIGAN")
        for key, value in zip(("GameType", "FormatType"), self.mode):
            log.info(f"{key}={value}")
        for number in (1, 2):
            log.info(f"PlayerID={number}, PlayerName={log.names[number]}")
        ids = {}
        for number in offer:
            log.ptag(number, "MULLIGAN_STATE", "INPUT")      # 两份清单之间夹着 Power 行
            self.count += 1
            ids[number] = self.count
            log.choices(self.count, number, "MULLIGAN", list(self.hand[number]))
        if not send:
            return
        log.send_choices(ids[self.local], "MULLIGAN", keep[self.local])
        log.chosen(ids[self.local], self.local, keep[self.local])
        for number in offer:
            if number != self.local:
                log.chosen(ids[number], number, keep[number])
        for number in offer:
            for key in [key for key in self.hand[number] if key not in keep[number]]:
                self.from_hand(number, key, "DECK")
        for key in keep[self.local]:
            self.from_hand(self.local, key, "DECK")
            self.to_hand(self.local, key)
        for number in offer:
            for key in replace.get(number, ()):
                self.to_hand(number, key)

    def turn_start(self, number, mana, draw=None):
        """一个回合的开始: 轮到谁、第几回合、法力, 然后抽一张。"""
        if self.turn:
            self.log.gtag("STEP", "MAIN_NEXT")
            self.log.ptag(number, "CURRENT_PLAYER", 1)
            self.log.ptag(3 - number, "CURRENT_PLAYER", 0)
        self.turn += 1
        self.log.gtag("TURN", self.turn)
        self.log.gtag("STEP", "MAIN_ACTION")
        self.log.ptag(number, "RESOURCES", mana)
        self.log.ptag(number, "RESOURCES_USED", 0)
        if draw is not None:
            self.to_hand(number, draw)

    def coin(self, number):
        key = self.log.visible(COIN, number, "HAND", pos=len(self.hand[number]) + 1, CARDTYPE="SPELL", COST=0)
        self.hand[number].append(key)
        return key

    def options(self, playable, targets=None):
        """本地玩家的选项: 0 号是结束回合, 再是 playable 里的 (实体号, 报错名), 报错名 None 的是合法的。
        targets: {选项号: [能选的目标]}。"""
        self.log.line(OPTIONS, f"id={self.count + 1}")
        self.count += 1
        self.log.option(0, None, None)
        for index, (key, error) in enumerate(playable, 1):
            self.log.option(index, key, error, (targets or {}).get(index, ()))

    def send_option(self, option, target=0, position=0):
        """本地玩家发出一个选项: 选项号、目标(没有就是 0)、摆的位置。"""
        self.log.send_option(option, target, position)

    def end_turn(self):
        """本地玩家结束回合: 发结束回合的选项, 服务器报回合收尾。"""
        self.send_option(0)
        self.log.gtag("STEP", "MAIN_END")

    def reveal(self, keys):
        """本地玩家看到牌库里的这几张(比如看牌库底的三张): 原实体揭晓, 还留在牌库里。"""
        for key in keys:
            self.log.show(key, CONTROLLER=self.local, CARDTYPE=CARDS[self.card(key)][0],
                          COST=CARDS[self.card(key)][1], ZONE="DECK")

    def choose(self, originals, picked):
        """本地玩家回答一次一般选择: 提供的选项是替身(COPIED_FROM_ENTITY_ID、LINKED_ENTITY 指回原实体),
        发出选中的替身, 打印选择结果。originals 是原实体的实体号, picked 是选中的下标。返回替身的实体号。"""
        log = self.log
        stand_ins = [log.visible(self.card(key), self.local, "SETASIDE", CARDTYPE=CARDS[self.card(key)][0],
                                 LINKED_ENTITY=key, COPIED_FROM_ENTITY_ID=key) for key in originals]
        self.count += 1
        log.choices(self.count, self.local, "GENERAL", stand_ins, least=1)
        log.send_choices(self.count, "GENERAL", [stand_ins[picked]])
        log.chosen(self.count, self.local, [stand_ins[picked]])
        return stand_ins

    def end_game(self, winner):
        """输家认输。"""
        loser = 3 - winner
        self.log.ptag(loser, "PLAYSTATE", "CONCEDED")
        self.log.ptag(winner, "PLAYSTATE", "WON")
        self.log.ptag(loser, "PLAYSTATE", "LOST")
        self.log.gtag("STEP", "FINAL_GAMEOVER")


def _option_of(playable, key, nth=0):
    """playable 里 key 的第 nth 个选项是几号(结束回合是 0 号)。"""
    return [item[0] for item in playable].index(key) + nth + 1


def _opponent_plays(g, key, pos, nested=None, top=None):
    """对手打出一张随从: 一个顶层的 PLAY 块, 牌到块里才揭晓; 这个回合没有别的, 就结束了。nested 给了就是
    这个块里嵌着的两块: (块类型, 触发关键字) 的触发块, 和紧跟在它后面的一个 POWER 块(随从加 1 点攻击)。
    top 给了就在打出之前顶层还有一个这样的块, 里面动了一下对手的英雄技能。"""
    log = g.log
    if top is not None:
        log.block(top[0], g.power[g.other], trigger=top[1])
        log.tag(g.power[g.other], "EXHAUSTED", 1)
        log.end_block()
    log.block("PLAY", key)
    log.show(key, CONTROLLER=g.other, CARDTYPE="MINION", COST=CARDS[g.card(key)][1], ATK=CARDS[g.card(key)][2],
             HEALTH=CARDS[g.card(key)][3])
    g.from_hand(g.other, key, "PLAY", pos=pos)
    if nested is not None:
        log.block(nested[0], key, trigger=nested[1])
        log.end_block()
        log.block("POWER", key)
        log.tag(key, "ATK", CARDS[g.card(key)][2] + 1)
        log.end_block()
    log.ptag(g.other, "RESOURCES_USED", CARDS[g.card(key)][1])
    log.end_block()
    log.gtag("STEP", "MAIN_END")


def _mirror(log, *, names, first, local, start, offer=(1, 2), send=True, play=True, nested=None, top=None,
            mode=("GT_RANKED", "FT_WILD")):
    """一局照常走的镜像对局, 本地玩家赢。先手发 3 张、后手发 4 张; 每个回合开始抽一张; 本地玩家自己的
    第一个回合打出 TSC_908, 第二个回合什么都不打就结束; 对手每个回合打出一张随从。offer: 有 MULLIGAN
    清单的玩家; send: 本地玩家发没发留牌; play 为 False 时日志到换牌为止; nested、top: 对手的块里嵌着的
    两块、打出之前顶层的那一块(见 _opponent_plays); mode: 日志里的模式和赛制。返回 (对局对象, 实体号)。"""
    other, second = 3 - local, 3 - first
    g = _Game(log, names=names, first=first, local=local, start=start, mode=mode)
    g.create()
    deck = {local: g.deck(local, ["WW_441", "MIS_027", "BT_300", "LOOT_017"] + [None] * (23 - (local == second))),
            other: g.deck(other, [None] * (26 + (other == first)))}
    hand = {local: g.deal(local, ["CS2_168", "TSC_908", "LOOT_017"] + (["SW_075"] if local == second else [])),
            other: g.deal(other, ["CS2_168", "SW_075"] + [None] * (1 if other == first else 2))}
    swapper = hand[local][1]
    g.mulligan(keep={local: [swapper], other: hand[other][:-1]},
               replace={local: deck[local][:len(hand[local]) - 1], other: deck[other][:1]},
               offer=offer, send=send)
    if not play:
        return g, {"hand": hand, "deck": deck}
    draw_at, turns = {local: len(hand[local]) - 1, other: 1}, {local: 0, other: 0}
    for number in (first, second, first):                # 第 1 到 3 回合: 先手、后手、先手
        turns[number] += 1
        left = 1 if turns[number] == 1 else 3
        g.turn_start(number, left, draw=deck[number][draw_at[number]])
        draw_at[number] += 1
        if g.turn == 1:
            g.coin(second)                               # 第一回合开始时硬币给后手
        if number == other:
            _opponent_plays(g, hand[other][turns[other] - 1], turns[other], nested, top)
            continue
        if turns[local] == 1:                            # 自己的第一个回合: 打出手牌第一张(1 费的 TSC_908)
            playable = [(key, None if CARDS[g.card(key)][1] <= left else TOO_EXPENSIVE)
                        for key in g.hand[local]] + [(g.power[local], TOO_EXPENSIVE)]
            g.options(playable)
            g.send_option(_option_of(playable, swapper), position=1)
            log.block("PLAY", swapper)
            g.from_hand(local, swapper, "PLAY", pos=1)
            log.tag(swapper, "EXHAUSTED", 1)
            log.ptag(local, "RESOURCES_USED", 1)
            log.end_block()
            left = 0
        playable = [(key, None if CARDS[g.card(key)][1] <= left else TOO_EXPENSIVE)
                    for key in g.hand[local]] + [(g.power[local], None if left >= 2 else TOO_EXPENSIVE)]
        if turns[local] > 1:
            playable.insert(len(g.hand[local]), (swapper, None))    # 战场上的 TSC_908 可以攻击
        g.options(playable)
        g.end_turn()
    g.end_game(local)
    return g, {"hand": hand, "deck": deck}


def _swap_game(log):
    """本地玩家(Ann, 1 号, 先手)第一回合打出 TSC_908: 手牌换牌库底的三张; 下个回合用它攻击。返回实体号。"""
    g = _Game(log, names={1: ANN, 2: BOB}, first=1, local=1, start="10:00:00")
    g.create()
    top, bottom = g.deck(1, ["DAL_602", "CS2_168"] + [None] * 22), g.deck(1, ["SW_075", "LOOT_017", "MIS_027"])
    enemy_deck, hand = g.deck(2, [None] * 26), g.deal(1, ["TSC_908", "WW_441", "BT_300"])
    enemy = g.deal(2, ["CS2_168", "SW_075", None, None])
    g.mulligan(keep={1: hand, 2: enemy})                # 两边都不换
    g.turn_start(1, 1, draw=top[0])
    g.coin(2)
    swapper = hand[0]
    playable = [(key, None if CARDS[g.card(key)][1] <= 1 else TOO_EXPENSIVE) for key in g.hand[1]]
    playable.append((g.power[1], TOO_EXPENSIVE))
    g.options(playable)
    g.send_option(_option_of(playable, swapper), position=1)
    log.block("PLAY", swapper)
    g.from_hand(1, swapper, "PLAY", pos=1)
    log.tag(swapper, "EXHAUSTED", 1)
    log.ptag(1, "RESOURCES_USED", 1)
    for key in hand[1:]:                                # 战吼: 手牌回到牌库, 牌库底三张进手牌
        g.from_hand(1, key, "DECK")
    for key, pos in ((bottom[1], 2), (bottom[0], 1), (bottom[2], 3)):   # 进手牌的先后和手牌位置不是一个次序
        g.to_hand(1, key, pos=pos)
    log.end_block()
    playable = [(key, TOO_EXPENSIVE) for key in g.hand[1]] + [(g.power[1], TOO_EXPENSIVE)]
    g.options(playable)
    g.end_turn()
    g.turn_start(2, 1, draw=enemy_deck[0])
    _opponent_plays(g, enemy[0], 1)
    g.turn_start(1, 3, draw=top[1])
    playable = [(key, None) for key in g.hand[1]] + [(swapper, None), (g.power[1], None)]
    g.options(playable, {_option_of(playable, swapper): [g.hero[2]]})
    g.send_option(_option_of(playable, swapper), target=g.hero[2])
    log.block("ATTACK", swapper, target=log.bracket(g.hero[2]))
    log.tag(g.hero[2], "DAMAGE", 1)
    log.end_block()
    playable = [(key, None) for key in g.hand[1]] + [(g.power[1], None)]
    g.options(playable)
    g.end_turn()
    g.turn_start(2, 2, draw=enemy_deck[1])
    _opponent_plays(g, enemy[1], 2)
    g.end_game(1)
    return {"bottom": bottom, "top": top}


def _pick_game(log, *, order=(0, 1, 2), picked=1, rest=None, whole=True):
    """本地玩家(Ann, 1 号, 先手)第一回合打出 WW_092: 看牌库底的三张(自上而下 SW_075、TTN_463、WW_441, 最后
    那张是炉底燃料), 选一张。order 是选择提供的次序(这三张里的下标), picked 是选中的是第几个选项; 结算照选项
    的次序逐张来(两局真实对局都是这样): 轮到选中的就进手牌, 轮到没选中的就销毁, WW_441 被销毁后从牌库顶抽
    两张, 被它抽走的选项轮到时不再动。rest 是牌库底这一段上面的牌, 给空列表就是牌库里只剩这三张(不换牌、
    开局不抽)。whole 为 False(或者只剩这三张)时走到挑选就结束; 默认接着打下去: 第三回合打出 TLC_451 再
    交易一张牌, 对手第二回合打出 EX1_308, 弃掉刚抽的那张。返回实体号。"""
    g = _Game(log, names={1: ANN, 2: BOB}, first=1, local=1, start="10:00:00")
    g.create()
    rest = (["LOOT_017", "CS2_168", "CS2_168", "GDB_125", "SW_075", "MIS_027", "DAL_602", "LOOT_017", "SW_075"]
            + [None] * 15) if rest is None else rest
    deck = g.deck(1, rest + ["SW_075", "TTN_463", "WW_441"])
    enemy_deck = g.deck(2, [None, "BT_300"] + [None] * 24)
    hand, enemy = g.deal(1, ["WW_092", "TLC_451", "LOOT_017"]), g.deal(2, ["EX1_308", "SW_075", None, None])
    if rest:
        g.mulligan(keep={1: hand[:2], 2: enemy[:-1]}, replace={1: deck[:1], 2: enemy_deck[:1]})
        g.turn_start(1, 1, draw=deck[1])
    else:                                               # 牌库里只有那三张: 不换牌, 开局也不抽
        g.mulligan(keep={1: hand, 2: enemy[:-1]})
        g.turn_start(1, 1)
    g.coin(2)
    playable = [(key, None) for key in g.hand[1]] + [(g.power[1], TOO_EXPENSIVE)]
    g.options(playable)
    g.send_option(_option_of(playable, hand[0]), position=0)
    log.block("PLAY", hand[0])
    g.from_hand(1, hand[0], "GRAVEYARD")
    log.ptag(1, "RESOURCES_USED", 1)
    bottom = deck[len(rest):]
    g.reveal(bottom)                                    # 本地玩家看到牌库底的三张
    options = [bottom[index] for index in order]
    stand_ins = g.choose(options, picked=picked)
    at = 2 if rest else 0                               # 炉底燃料从牌库顶抽起
    for number, key in enumerate(options):
        if log.entities[key][2] != "DECK":              # 排在燃料后面的选项已经被它抽走: 轮到时不动
            continue
        if number == picked:
            g.to_hand(1, key)                           # 选中的原实体进手牌
        else:
            log.tag(key, "ZONE", "GRAVEYARD")           # 没选中的销毁
            if g.card(key) == "WW_441":
                for _ in range(2):
                    g.to_hand(1, deck[at])
                    at += 1
    for key in stand_ins:
        log.tag(key, "ZONE", "GRAVEYARD")
    log.end_block()
    if not whole or not rest:
        playable = [(key, None if CARDS[g.card(key)][1] == 0 else TOO_EXPENSIVE) for key in g.hand[1]]
        g.options(playable + [(g.power[1], TOO_EXPENSIVE)])
        g.end_turn()
        g.turn_start(2, 1, draw=enemy_deck[0])
        _opponent_plays(g, enemy[1], 1)
        g.end_game(1)
        return {"deck": deck, "enemy": enemy, "enemy_deck": enemy_deck}
    playable = [(key, TOO_EXPENSIVE) for key in g.hand[1]] + [(g.power[1], TOO_EXPENSIVE)]
    g.options(playable)
    g.end_turn()
    g.turn_start(2, 1, draw=enemy_deck[1])
    log.block("PLAY", enemy[0])
    log.show(enemy[0], CONTROLLER=2, CARDTYPE="SPELL", COST=1, ZONE="HAND")
    g.from_hand(2, enemy[0], "GRAVEYARD")
    log.show(enemy_deck[1], CONTROLLER=2, CARDTYPE="SPELL", COST=6, ZONE="HAND")   # 弃掉的那张先揭晓
    log.hide(enemy_deck[1], "GRAVEYARD")
    log.end_block()
    log.gtag("STEP", "MAIN_END")
    g.turn_start(1, 3, draw=deck[8])
    playable = [(key, None) for key in g.hand[1]] + [(g.power[1], None)]
    g.options(playable)
    g.send_option(_option_of(playable, hand[1]), position=0)
    log.block("PLAY", hand[1])
    g.from_hand(1, hand[1], "GRAVEYARD")
    middle = deck[4:7]                                 # 牌库中间的三张
    g.reveal(middle)
    stand_ins = g.choose(middle, picked=1)
    g.to_hand(1, middle[1])                            # 选中的牌从牌库进手牌
    for key in stand_ins:
        log.tag(key, "ZONE", "GRAVEYARD")
    log.end_block()
    tradeable = deck[3]
    playable = [(key, None) for key in g.hand[1] if key != tradeable]
    trade = len(playable) + 2                          # 可交易的牌有两个选项: 先打出, 后交易(目标是它自己)
    playable += [(tradeable, None), (tradeable, None), (g.power[1], None)]
    g.options(playable, {trade: [tradeable]})
    g.send_option(trade, target=tradeable)
    log.block("TRADE", tradeable)
    g.from_hand(1, tradeable, "DECK")                   # 这张牌回牌库
    log.block("POWER", tradeable, target=log.bracket(tradeable))
    g.to_hand(1, deck[7])                              # 再从牌库抽一张
    log.end_block()
    log.hide(tradeable, "DECK")
    log.end_block()
    log.ptag(1, "RESOURCES_USED", 1)
    playable = [(key, None) for key in g.hand[1]] + [(g.power[1], None)]
    g.options(playable)
    g.end_turn()
    g.turn_start(2, 2, draw=enemy_deck[2])
    _opponent_plays(g, enemy[1], 1)
    g.end_game(1)
    return {"deck": deck, "enemy": enemy, "enemy_deck": enemy_deck}


def _cycle_game(log):
    """本地玩家(Ann, 1 号, 先手)第一回合打出 CS2_168, 开局抽到的那张 LOOT_017 第三回合被洗回牌库又抽回来:
    同一张实体两次离开牌库, 牌库的已知组成里只记一份(洗回再抽的循环不重复记账)。"""
    g = _Game(log, names={1: ANN, 2: BOB}, first=1, local=1, start="10:00:00")
    g.create()
    deck = g.deck(1, ["LOOT_017", "DAL_602"] + [None] * 25)
    enemy_deck = g.deck(2, [None] * 26)
    hand, enemy = g.deal(1, ["CS2_168", "TSC_908"]), g.deal(2, ["SW_075", "CS2_120"])
    g.mulligan(keep={1: hand, 2: enemy})                # 两边都不换
    g.turn_start(1, 1, draw=deck[0])
    playable = [(key, None if CARDS[g.card(key)][1] <= 1 else TOO_EXPENSIVE) for key in g.hand[1]]
    g.options(playable + [(g.power[1], TOO_EXPENSIVE)])
    g.send_option(_option_of(playable, hand[0]))
    log.block("PLAY", hand[0])
    g.from_hand(1, hand[0], "PLAY", pos=1)
    log.ptag(1, "RESOURCES_USED", 1)
    log.end_block()
    g.options([(g.power[1], TOO_EXPENSIVE)])
    g.end_turn()
    g.turn_start(2, 1, draw=enemy_deck[0])
    _opponent_plays(g, enemy[0], 1)
    g.turn_start(1, 3)                                  # 那张还在牌库里(刚被洗回): 回合开始不抽
    g.from_hand(1, deck[0], "DECK")                     # 效果的前一半: 洗回牌库
    g.to_hand(1, deck[0])                               # 后一半: 同一张实体再抽上来
    g.options([(g.power[1], None)])
    g.end_turn()
    g.turn_start(2, 2, draw=enemy_deck[1])
    _opponent_plays(g, enemy[1], 1)
    g.end_game(1)


def _damage_game(log):
    """本地玩家(Ann, 1 号, 先手)第一回合打出 CS2_168, 第三回合装上武器 CS2_106, 第五回合先用武器砍了对面的英雄,
    再用自己的 CS2_168 撞对面的 CS2_120(自己死了, 对面剩 1 血)。日志里受伤、用掉耐久只改 DAMAGE, 不改
    HEALTH、DURABILITY。"""
    g = _Game(log, names={1: ANN, 2: BOB}, first=1, local=1, start="10:00:00")
    g.create()
    deck = g.deck(1, ["LOOT_017", "DAL_602", "MIS_027"] + [None] * 24)
    enemy_deck = g.deck(2, [None] * 26)
    hand, enemy = g.deal(1, ["CS2_168", "CS2_106"]), g.deal(2, ["SW_075", "CS2_120", None, None])
    g.mulligan(keep={1: hand, 2: enemy})                # 两边都不换
    g.turn_start(1, 1, draw=deck[0])
    g.coin(2)
    playable = [(key, None if CARDS[g.card(key)][1] <= 1 else TOO_EXPENSIVE) for key in g.hand[1]]
    g.options(playable + [(g.power[1], TOO_EXPENSIVE)])
    g.send_option(_option_of(playable, hand[0]))
    log.block("PLAY", hand[0])
    g.from_hand(1, hand[0], "PLAY", pos=1)
    log.ptag(1, "RESOURCES_USED", 1)
    log.end_block()
    g.options([(g.power[1], TOO_EXPENSIVE)])
    g.end_turn()
    g.turn_start(2, 1, draw=enemy_deck[0])
    _opponent_plays(g, enemy[0], 1)
    g.turn_start(1, 3, draw=deck[1])
    playable = [(key, None if CARDS[g.card(key)][1] <= 3 else TOO_EXPENSIVE) for key in g.hand[1]]
    g.options(playable + [(g.power[1], None)])
    g.send_option(_option_of(playable, hand[1]))
    log.block("PLAY", hand[1])
    g.from_hand(1, hand[1], "PLAY")
    log.ptag(1, "RESOURCES_USED", CARDS[g.card(hand[1])][1])
    log.end_block()
    g.options([(g.power[1], TOO_EXPENSIVE)])
    g.end_turn()
    g.turn_start(2, 2, draw=enemy_deck[1])
    _opponent_plays(g, enemy[1], 2)
    g.turn_start(1, 5, draw=deck[2])
    hero, axe, mine, theirs = g.hero[1], hand[1], hand[0], enemy[1]
    targets = [g.hero[2], enemy[0], theirs]
    playable = [(key, None) for key in g.hand[1]] + [(hero, None), (mine, None), (g.power[1], None)]
    g.options(playable, {_option_of(playable, hero): targets, _option_of(playable, mine): targets})
    g.send_option(_option_of(playable, hero), target=g.hero[2])      # 拿着武器砍对面的英雄
    log.block("ATTACK", hero, target=log.bracket(g.hero[2]))
    log.tag(g.hero[2], "DAMAGE", 3)
    log.tag(axe, "DAMAGE", 1)
    log.end_block()
    playable = [(key, None) for key in g.hand[1]] + [(mine, None), (g.power[1], None)]   # 英雄这回合攻击过了
    g.options(playable, {_option_of(playable, mine): targets})
    g.send_option(_option_of(playable, mine), target=theirs)          # CS2_168 撞 CS2_120
    log.block("ATTACK", mine, target=log.bracket(theirs))
    log.tag(theirs, "DAMAGE", 2)
    log.tag(mine, "DAMAGE", 3)
    log.end_block()
    log.deaths([mine])
    g.options([(key, None) for key in g.hand[1]] + [(g.power[1], None)])
    g.end_turn()
    g.turn_start(2, 3, draw=enemy_deck[2])
    log.gtag("STEP", "MAIN_END")                        # 对手什么都不做
    g.end_game(1)


def _chain_game(log, *, choose_first=False, end_turn=True):
    """本地玩家(Ann, 1 号, 先手)第一回合打出 LOOT_017, 日志里这一次动作带出第二个顶层的动作块: 又打出了
    TLC_451。choose_first 为 True 时中间隔着一次一般选择(选一张牌接着打出去)。end_turn 为 False 时这个回合
    自己结束了(比如烧绳): 本地玩家没发结束回合, 他的 option 步还开着对手就出了牌。"""
    g = _Game(log, names={1: ANN, 2: BOB}, first=1, local=1, start="10:00:00")
    g.create()
    deck, enemy_deck = g.deck(1, ["DAL_602"] + [None] * 26), g.deck(2, [None] * 26)
    hand, enemy = g.deal(1, ["LOOT_017", "TLC_451"]), g.deal(2, ["CS2_168", "SW_075", None, None])
    g.mulligan(keep={1: hand, 2: enemy})                # 两边都不换
    g.turn_start(1, 1, draw=deck[0])
    g.coin(2)
    playable = [(key, None) for key in g.hand[1]] + [(g.power[1], TOO_EXPENSIVE)]
    g.options(playable)
    g.send_option(_option_of(playable, hand[0]), position=0)
    log.block("PLAY", hand[0])
    g.from_hand(1, hand[0], "GRAVEYARD")
    log.ptag(1, "RESOURCES_USED", 1)
    if choose_first:
        g.choose([hand[1]], picked=0)                   # 选一张牌, 接着把它打出去
    log.end_block()
    log.block("PLAY", hand[1])                         # 这一次动作带出来的第二个顶层块
    g.from_hand(1, hand[1], "GRAVEYARD")
    log.end_block()
    if end_turn:
        g.options([(g.power[1], TOO_EXPENSIVE)])
        g.end_turn()
    else:
        log.gtag("STEP", "MAIN_END")
    g.turn_start(2, 1, draw=enemy_deck[0])
    _opponent_plays(g, enemy[0], 1)
    g.end_game(1)


def _ref(player, zone, kind, pos, card):
    """动作的来源或目标: 哪个玩家的、在哪个区、什么类型、第几位、哪张牌。"""
    return {"player": player, "zone": zone, "kind": kind, "pos": pos, "card": card}


def _minion(card, atk, health, pos, exhausted):
    return {"card": card, "kind": "MINION", "atk": atk, "health": health, "pos": pos, "taunt": False,
            "shield": False, "stealth": False, "frozen": False, "silenced": False, "immune": False,
            "exhausted": exhausted, "reborn": False, "windfury": False}


def _hero(card, health=30):
    return {"card": card, "atk": 0, "health": health, "armor": 0, "frozen": False, "immune": False}


class ReplayFromLogTests(LeagueCase):
    def _write(self, log, folder=SESSION_DIR):
        path = self.tmp_path / folder / "Power.log"
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(log.text(), encoding="utf-8")
        return path

    def _build(self, path, session="test-session"):
        """照 main 的做法: 逐局读出解析器再 build。不成记录的局是 None。"""
        return [replay.build(parser, skipped, session, index)
                for index, (parser, skipped) in enumerate(replay.read_log(path), 1)]

    def _main(self, *args):
        out = io.StringIO()
        with contextlib.redirect_stdout(out):
            self.assertEqual(replay.main([str(arg) for arg in args]), 0)
        return out.getvalue()

    def _mirror_record(self, **options):
        """一局镜像对局(Ann 1 号、先手、本地)写进临时目录再 build。返回 (记录, 实体号)。"""
        options = {"names": {1: ANN, 2: BOB}, "first": 1, "local": 1, "start": "10:00:00", **options}
        log = _Log()
        game, ids = _mirror(log, **options)
        return self._build(self._write(game.log))[0], ids

    # ---------- 1. 记录的字段 ----------

    def test_record_has_the_documented_fields(self):
        """format 是 solostone-replay/1; source 带会话、第几局、开始时刻和日志里的模式、赛制; 两个玩家
        各有英雄、英雄技能、是不是本地; 最后一步之后的状态记在 final; 赢家的编号在 result.winner;
        解析不了的行数记在 skipped_lines; 每种块出现过几次记在 block_types。字段就是 RECORD FORMAT
        列的那些, 一步不多一步不少。"""
        record, _ = self._mirror_record()
        self.assertEqual(set(record), RECORD_FIELDS)
        self.assertEqual(record["format"], "solostone-replay/1")
        self.assertEqual(record["source"], {"session": "test-session", "game": 1, "start": "10:00:00",
                                            "gametype": "GT_RANKED", "format": "FT_WILD"})
        self.assertEqual((record["first_player"], record["local_player"]), (1, 1))
        self.assertEqual(record["players"], {"1": {"hero": "HERO_07", "power": "HERO_07bp", "local": True},
                                             "2": {"hero": "HERO_08", "power": "HERO_08bp", "local": False}})
        self.assertEqual({number: list(entry) for number, entry in record["mulligan"].items()},
                         {"1": ["opening", "keep", "draws"], "2": ["opening", "keep", "draws"]})
        self.assertEqual(record["result"], {"winner": 1})
        self.assertEqual(record["skipped_lines"], 0)
        self.assertEqual(record["block_types"], {"PLAY": 2})              # 自己和对手各打出一次
        mine = {"mana": 3, "mana_left": 3, "hero": _hero("HERO_07"), "board": [_minion("TSC_908", 1, 3, 1, True)],
                "hand": ["WW_441", "MIS_027", "BT_300", "LOOT_017"], "costs": [3, 3, 6, 1],
                "power": {"card": "HERO_07bp", "used": False}, "weapon": None, "deck": 25, "secrets": 0}
        theirs = {"mana": 1, "mana_left": 0, "hero": _hero("HERO_08"),
                  "board": [_minion("CS2_168", 2, 1, 1, False)], "hand": [None, None, COIN, None, None],
                  "costs": [None, None, 0, None, None], "power": {"card": "HERO_08bp", "used": False},
                  "weapon": None, "deck": 25, "secrets": 0}
        self.assertEqual(record["final"], {"turn": 3, "p1": mine, "p2": theirs})
        self.assertEqual(record["final"], record["steps"][-1]["state"])     # 最后一步之后没有再变
        for step in record["steps"]:
            self.assertTrue(STEP_FIELDS - {"block", "choice"} <= set(step) <= STEP_FIELDS, step)   # 列的都在, 没列的没有
            self.assertEqual(set(step["state"]), {"turn", "p1", "p2"})
            for view in step["state"].values():
                if isinstance(view, dict):
                    self.assertEqual(set(view), VIEW_FIELDS)

    def test_deck_lists_carry_each_side_s_known_deck(self):
        """记录末尾给每一方一份牌库的已知组成(转换器派生, 重演方回填用): 开局发到的牌、换牌补抽、
        每一步的抽牌按出现先后, 可重复; 硬币不是牌库里的牌(建在手牌里), 不进清单; 没揭晓的牌(None)
        也不进——重演方拿填充卡补足那一格。"""
        record, _ = self._mirror_record()
        self.assertEqual(record["deck_lists"], {
            # 本地: 开局三张 + 换牌补抽两张 + 第 1/3 回合的抽牌
            "1": ["CS2_168", "TSC_908", "LOOT_017", "WW_441", "MIS_027", "BT_300", "LOOT_017"],
            # 对手: 开局四张里只揭晓过打出的那一张(别的牌日志从头到尾没翻面), 硬币不在
            "2": ["CS2_168"]})
        self.assertNotIn(COIN, [c for ids in record["deck_lists"].values() for c in ids])

    def test_deck_list_counts_a_returned_card_once(self):
        """牌库的已知组成按实体记, 不按离开事件记: 同一张牌洗回牌库又抽起来, 清单里只有一份。按事件记会把
        恩佐斯那类死了洗回、再抽起、再死的循环记成好几份, 回填出来的牌库比记录超发, 第一步的张数就错了。"""
        log = _Log()
        _cycle_game(log)
        record = self._build(self._write(log))[0]
        self.assertEqual(record["deck_lists"]["1"], ["CS2_168", "TSC_908", "LOOT_017"])
        self.assertEqual(record["deck_lists"]["2"], ["SW_075", "CS2_120"])

    # ---------- 2. 匿名 ----------

    def test_record_text_carries_no_player_name_or_account(self):
        """日志里有玩家名和账号; 记录的 JSON 文本里不能有: build 出来的、--out 写出去的、--dump 打印的都不含
        假名、井号、账号。日志的文件名、目录名也可能是人随手起的、带着名字: 不进记录的会话名、不进输出
        文件名、不进标准输出(换成 log- 加文件路径的摘要, 同一个文件总是同一个)。hslog 对付不了的一行会用
        告警打出原文: 不经 main、直接调 read_log 也不让它打出来。"""
        log = _Log()
        game, _ = _mirror(log, names={1: ANN, 2: BOB}, first=1, local=1, start="10:00:00")
        lines = game.log.lines
        at = next(i for i, line in enumerate(lines) if SENT_OPTION in line)
        lines.insert(at, f"D {lines[at].split()[1]} {POWER} - TAG_CHANGE Entity={ANN} tag=RESOURCES\n")   # 对不上正则
        self.assertIn(f"PlayerID=2, PlayerName={BOB}", log.text())     # 日志本身确实带着名字和账号
        self.assertIn("GameAccountId=[hi=3 lo=4]", log.text())
        path = self.tmp_path / f"games of {BOB}" / f"Power {ANN}.log"     # 目录名、文件名里也有名字
        path.parent.mkdir(parents=True)
        path.write_text(log.text(), encoding="utf-8")
        out, printed = self.tmp_path / "out", io.StringIO()
        with contextlib.redirect_stdout(printed):
            self.assertEqual(replay.main([str(path), "--out", str(out), "--dump", "--states"]), 0)
        session = replay.session_name(path)
        self.assertRegex(session, r"^log-[0-9a-f]{12}$")
        self.assertEqual(replay.session_name(path), session)             # 同一个文件: 同一个会话名
        self.assertNotEqual(replay.session_name(self.tmp_path / "Power.log"), session)
        with self.assertNoLogs(level="WARNING"):                         # 告警带原文: 一条也不打
            records = self._build(path, session=session)
        with self.assertLogs(level="WARNING") as spoken:                # 读完之后, 调用方自己的告警照常
            logging.warning("the caller's own warning")
        self.assertEqual([record.getMessage() for record in spoken.records], ["the caller's own warning"])
        pages = {"build": json.dumps(records, ensure_ascii=False),
                 "file names": " ".join(sorted(p.name for p in out.iterdir())),
                 "--out": "".join(p.read_text(encoding="utf-8") for p in out.iterdir()),
                 "stdout": printed.getvalue()}
        self.assertEqual(len(records), 1)
        self.assertEqual([p.name for p in out.iterdir()], [f"game-{session}-01.json"])
        for name, page in pages.items():
            for needle in (ANN, BOB, "#", "GameAccountId", "PlayerName", ".log", "games"):
                self.assertNotIn(needle, page, name)

    # ---------- 3. 按 CREATE_GAME 分局 ----------

    def test_games_split_at_create_game_with_a_fresh_parser_each(self):
        """CREATE_GAME 之前的内容不属于任何一局; 一个文件里有两局就按 CREATE_GAME 拆开, 每局一个新的
        解析器; 第二局里两个玩家的编号互换(Ann 从 1 号变成 2 号), 换牌、先手、本地、赢家仍归到对的编号。"""
        log = _Log(start="09:59:00")
        log.line("PowerTaskList.cpp:123", "id=64")                           # 不是 GameState 的行
        log.power(f"TAG_CHANGE Entity={ANN} tag=PLAYSTATE value=CONCEDED")   # 上一局掉在后面的尾巴
        log.info("GameType=GT_ARENA")
        _mirror(log, names={1: ANN, 2: BOB}, first=1, local=1, start="10:00:00")
        _mirror(log, names={1: BOB, 2: ANN}, first=1, local=2, start="11:00:00")
        parsers = [parser for parser, _ in replay.read_log(self._write(log))]
        self.assertEqual(len(parsers), 2)
        self.assertIsNot(parsers[0], parsers[1])         # 沿用同一个的话, 第二局里名字对不上编号, hslog 报错
        (clean,) = self._build(self._write(_mirror(_Log(), names={1: ANN, 2: BOB}, first=1, local=1,
                                                   start="10:00:00")[0].log))
        first, second = self._build(self._write(log))
        self.assertEqual(first, clean)                      # 前面那几行没算进来: 模式还是排位, Ann 还是赢
        self.assertEqual(second["source"], {"session": "test-session", "game": 2, "start": "11:00:00",
                                            "gametype": "GT_RANKED", "format": "FT_WILD"})
        self.assertEqual((second["first_player"], second["local_player"]), (1, 2))
        self.assertEqual(second["players"], {"1": {"hero": "HERO_07", "power": "HERO_07bp", "local": False},
                                             "2": {"hero": "HERO_08", "power": "HERO_08bp", "local": True}})
        self.assertEqual(second["mulligan"]["2"], {
            "opening": ["CS2_168", "TSC_908", "LOOT_017", "SW_075"], "keep": ["TSC_908"],
            "draws": [[2, "WW_441"], [2, "MIS_027"], [2, "BT_300"]]})      # Ann: 留牌来自 SendChoices
        self.assertEqual(second["mulligan"]["1"], {
            "opening": ["CS2_168", "SW_075", None], "keep": ["CS2_168", "SW_075"],       # Bob: 来自 ChosenEntities
            "draws": [[1, None], [1, None]]})                           # 他这局是先手: 补抽加开局抽的那张
        self.assertEqual(second["result"], {"winner": 2})
        self.assertEqual([(step["actor"], step["kind"]) for step in second["steps"]],
                         [(1, "block"), (1, "end_turn"), (2, "option"), (2, "end_turn"), (1, "block"),
                          (1, "end_turn")])

    # ---------- 4. 换牌 ----------

    def test_mulligan_lists_opening_keep_and_redraws(self):
        """开局发到的牌照 MULLIGAN 清单的次序(手牌位置); 本地玩家留下的来自 SendChoices, 对手留下的来自
        ChosenEntities; 补抽的张数等于发到而不留下的张数, 硬币不算补抽; 先手第一回合开局的那次抽牌记在
        换牌的 draws 里。"""
        record, _ = self._mirror_record()
        self.assertEqual(record["mulligan"]["1"], {
            # 照清单的次序, 也就是手牌从左到右(实体号是倒着的)
            "opening": ["CS2_168", "TSC_908", "LOOT_017"], "keep": ["TSC_908"],
            "draws": [[1, "WW_441"], [1, "MIS_027"], [1, "BT_300"]]})      # 两张补抽, 加开局抽的那张
        self.assertEqual(record["mulligan"]["2"], {
            "opening": ["CS2_168", None, None, None], "keep": ["CS2_168", None, None], "draws": [[2, None]]})
        for number in ("1", "2"):                        # 补抽 = 发到而不留下的; 先手多一张开局抽牌
            entry = record["mulligan"][number]
            self.assertEqual(len(entry["draws"]), len(entry["opening"]) - len(entry["keep"]) + (number == "1"))
        self.assertNotIn(COIN, [card for _, card in record["mulligan"]["2"]["draws"]])     # 硬币不算补抽
        self.assertIn([1, "BT_300"], record["mulligan"]["1"]["draws"])                     # 开局抽的那张
        self.assertNotIn([1, "BT_300"], [draw for step in record["steps"] for draw in step["draws"]])
        self.assertEqual(record["steps"][1]["draws"], [[2, None]])       # 对手第一回合抽的那张记在步里, 不在换牌里

    # ---------- 5. 不成记录的对局 ----------

    def test_game_without_two_mulligans_or_without_a_local_move_is_skipped(self):
        """只有一方有 MULLIGAN 清单, 或者本地玩家一步都没动过(没发留牌、没发选项): build 返回 None,
        main 把它计进跳过的局数, --out 也不给它写文件。"""
        for options in ({"offer": (1,)}, {"send": False, "play": False}):
            log = _Log()
            game, _ = _mirror(log, names={1: ANN, 2: BOB}, first=1, local=1, start="10:00:00", **options)
            path = self._write(game.log)
            self.assertEqual(self._build(path), [None], options)
            out = self.tmp_path / "out"
            summary = self._main(path, "--out", out)
            self.assertEqual(summary.strip(), "2026_12_09_10_00_00: 0 record(s), 1 game(s) skipped")
            self.assertEqual(list(out.iterdir()), [], options)
        record, _ = self._mirror_record()                      # 对照: 两边都换过、本地玩家动过, 才成记录
        self.assertEqual(len(record["steps"]), 5)

    def test_build_game_tells_why_a_game_is_skipped(self):
        """build_game 除了记录还给出不成记录的原因(记录库按原因计跳过的局); 成记录的原因是 None。"""
        for options, reason in (({"offer": (1,)}, "no_mulligan_for_both"),
                                ({"send": False, "play": False}, "local_player_never_acted")):
            log = _Log()
            game, _ = _mirror(log, names={1: ANN, 2: BOB}, first=1, local=1, start="10:00:00", **options)
            parser, skipped = next(iter(replay.read_log(self._write(game.log))))
            self.assertEqual(replay.build_game(parser, skipped, "s", 1), (None, reason), options)
        log = _Log()
        game, _ = _mirror(log, names={1: ANN, 2: BOB}, first=1, local=1, start="10:00:00")   # 对照: 成记录的局
        parser, skipped = next(iter(replay.read_log(self._write(game.log))))
        record, reason = replay.build_game(parser, skipped, "s", 1)
        self.assertEqual((reason, len(record["steps"])), (None, 5))

    def test_a_game_whose_players_are_not_numbered_1_and_2_is_skipped(self):
        """大厅里坐过别人的对局, 日志里的玩家编号是 1 和 3(见过一局, 没有模式、一局里 12 个 GAME_RESET):
        记录里的玩家编号就是日志里的, 引擎的重放器只认 1、2 号, 这样的局不成记录。"""
        game = replay._Game(None, 0)
        game.player_entities, game.local_player = {1: 11, 3: 12}, 1
        game.mulligans = {1: {"opening": [1]}, 3: {"opening": [2]}}
        self.assertEqual(game.skip_reason(), "player_numbers_not_1_and_2")
        game.player_entities = {1: 11, 2: 12}                 # 对照: 编号是 1、2, 其余条件也都满足
        self.assertIsNone(game.skip_reason())
        game.player_entities = {1: 11}                        # 只有一个玩家
        self.assertEqual(game.skip_reason(), "not_two_players")

    def test_a_battlegrounds_game_is_skipped_before_its_steps_are_read(self):
        """日志里 GameType 是战棋的局一上来就跳过, 一步都不攒(一局几百个动作块、几十个玩家): 原因是 battlegrounds。"""
        self.monkeypatch.setattr(replay._Game, "feed", mock.Mock(side_effect=AssertionError("the game was read")))
        log = _Log()
        game, _ = _mirror(log, names={1: ANN, 2: BOB}, first=1, local=1, start="10:00:00",
                          mode=("GT_BATTLEGROUNDS", "FT_WILD"))
        parser, skipped = next(iter(replay.read_log(self._write(game.log))))
        self.assertEqual(replay.build_game(parser, skipped, "s", 1), (None, "battlegrounds"))
        self.assertIsNone(replay.build(parser, skipped, "s", 1))

    # ---------- 6. 枚举表里没有的标签名 ----------

    def test_line_with_an_unlisted_tag_is_skipped_and_counted(self):
        """枚举表里没有的标签名: 那一行跳过, skipped_lines 加 1; 这一局其余的行照常解析(记录和没有
        这一行的那一局逐项相同)。"""
        self.assertFalse(hasattr(GameTag, UNLISTED_TAG))             # 前提: 这个标签名确实不在表里
        clean, _ = self._mirror_record()
        log = _Log()
        game, _ = _mirror(log, names={1: ANN, 2: BOB}, first=1, local=1, start="10:00:00")
        lines = game.log.lines
        at = next(i for i, line in enumerate(lines) if SENT_OPTION in line)
        lines.insert(at, f"D {lines[at].split()[1]} {POWER} - "
                         f"TAG_CHANGE Entity={ANN} tag={UNLISTED_TAG} value=1\n")
        (dirty,) = self._build(self._write(game.log))
        self.assertEqual(dirty, {**clean, "skipped_lines": 1})

    # ---------- 7. 步骤 ----------

    def test_steps_follow_the_local_player_and_the_opponent(self):
        """本地玩家发的 SendOption 是 option 步(打出)或 end_turn 步, 带合法动作(只收没有报错的选项);
        对手顶层的 PLAY 块是 block 步; 对手结束回合没有动作块, 在 GameEntity 的 STEP 变成 MAIN_END 时
        替他补一步 end_turn; 每一步的 state 是动作之前双方看得见的状态, 对手没揭晓的手牌是 null。"""
        record, _ = self._mirror_record()
        steps = record["steps"]
        self.assertEqual([(step["actor"], step["kind"], step.get("block"), step["turn"]) for step in steps],
                         [(1, "option", "PLAY", 1), (1, "end_turn", None, 1), (2, "block", "PLAY", 2),
                          (2, "end_turn", None, 2), (1, "end_turn", None, 3)])
        self.assertEqual(steps[0]["source"], _ref(1, "HAND", "MINION", 1, "TSC_908"))   # 动作那一刻的样子
        self.assertEqual((steps[0]["target"], steps[0]["position"], steps[0]["pick"]), (None, 1, None))
        self.assertEqual(steps[0]["legal"], [["MINION", "TSC_908"]])       # 法力不够的、结束回合的都不收
        self.assertEqual(steps[1]["legal"], [])
        self.assertEqual(steps[4]["legal"], [["SPELL", "WW_441"], ["SPELL", "MIS_027"], ["SPELL", "LOOT_017"],
                                             ["MINION", "TSC_908"], ["HERO_POWER", "HERO_07bp"]])
        self.assertEqual({key: steps[2][key] for key in STEP_FIELDS - {"state", "choice"}},
                         {"actor": 2, "kind": "block", "block": "PLAY",
                          "source": _ref(2, "HAND", "MINION", 1, "CS2_168"),
                          "target": None, "position": None, "pick": None, "branch": None, "legal": None,
                          "draws": [], "deck_bottom": None, "deck_out": None, "turn": 2})
        self.assertEqual({key: steps[3][key] for key in ("actor", "kind", "source", "legal", "draws", "turn")},
                         {"actor": 2, "kind": "end_turn", "source": None, "legal": None,
                          "draws": [[1, "LOOT_017"]], "turn": 2})
        before, after = steps[0]["state"], steps[1]["state"]             # 状态是动作之前的样子
        self.assertEqual((before["turn"], before["p1"]["mana_left"], before["p1"]["board"]), (1, 1, []))
        self.assertEqual(before["p1"]["hand"], ["TSC_908", "WW_441", "MIS_027", "BT_300"])
        self.assertEqual((after["p1"]["mana_left"], after["p1"]["hand"]), (0, ["WW_441", "MIS_027", "BT_300"]))
        self.assertEqual([m["card"] for m in after["p1"]["board"]], ["TSC_908"])
        self.assertEqual(steps[2]["state"]["p2"]["hand"], [None, None, None, COIN, None, None])   # 没揭晓的是 null
        self.assertEqual((steps[3]["state"]["p2"]["mana_left"], steps[3]["state"]["p2"]["hand"]),
                         (0, [None, None, COIN, None, None]))
        self.assertEqual([m["card"] for m in steps[3]["state"]["p2"]["board"]], ["CS2_168"])

    # ---------- 8. HIDE_ENTITY ----------

    def test_hidden_entity_takes_its_zone_from_the_line_and_keeps_its_card_id(self):
        """HIDE_ENTITY: 区域以这一行为准(弃掉的牌不再算在手牌里); 这张牌以前揭晓过的卡牌 ID 留着: 抽进
        手牌、后来被弃掉的牌, 在 draws 里仍然是它的卡牌 ID。"""
        log = _Log()
        _pick_game(log)
        (record,) = self._build(self._write(log))
        end_turn, play, close = record["steps"][2:5]
        self.assertEqual((end_turn["kind"], play["kind"], play["source"]["card"], close["kind"]),
                         ("end_turn", "block", "EX1_308", "end_turn"))
        self.assertEqual(end_turn["draws"], [[2, "BT_300"]])            # 对手这一回合抽的那张, 后来被弃掉
        self.assertEqual(play["state"]["p2"]["hand"], [None, None, None, COIN, None, None])   # 弃掉之前: 6 张
        self.assertEqual(close["state"]["p2"]["hand"], [None, None, COIN, None])              # 弃掉之后: 4 张
        self.assertEqual(close["state"]["p2"]["deck"], 25)              # 也没算进牌库
        self.assertNotIn("BT_300", record["final"]["p2"]["hand"])

    # ---------- 9. 牌库底 ----------

    def test_deck_bottom_is_set_only_for_the_swap_and_the_pick(self):
        """打出 TSC_908(交换)那一步的 deck_bottom 是这一步进手牌的那几张, 按手牌位置从左到右; 同一张牌在
        战场上的 ATTACK 没有 deck_bottom。打出 WW_092(挑选)那一步的 deck_bottom 是选择提供出来的那几张, 照
        提供的次序(真实对局按这个次序逐张结算): 选中的排在 WW_441 前面时选中的先进手牌, WW_441 被销毁后抽的
        两张是不带标记的普通抽牌; WW_441 排在最前时它抽的两张先进, 选中的最后进; 牌库里只剩这三张时, 被它
        抽走的另两张也带 "bottom"。选项是替身, 后面单独的 choice 步里记的是选中的原实体。打出别的牌(哪怕这
        一步里有牌在手牌和牌库之间来回)没有 deck_bottom。"""
        log = _Log()
        _swap_game(log)
        steps = self._build(self._write(log))[0]["steps"]
        swap, attack = steps[0], steps[4]
        self.assertEqual((swap["kind"], swap["block"], swap["source"]["card"]), ("option", "PLAY", "TSC_908"))
        self.assertEqual(swap["draws"], [[1, "LOOT_017", "bottom"], [1, "SW_075", "bottom"],
                                         [1, "MIS_027", "bottom"]])          # 按进手牌的先后, 都不用摆到牌库顶
        self.assertEqual(swap["deck_bottom"], {"1": ["SW_075", "LOOT_017", "MIS_027"]})     # 按手牌从左到右
        self.assertEqual((attack["kind"], attack["block"], attack["source"]["card"]),
                         ("option", "ATTACK", "TSC_908"))                # 同一张牌在战场上攻击
        self.assertEqual((attack["deck_bottom"], attack["draws"]), (None, []))
        self.assertEqual([step["deck_bottom"] for step in steps[1:4] + steps[5:]], [None] * 6)
        log = _Log()
        _pick_game(log)
        steps = self._build(self._write(log))[0]["steps"]
        self.assertEqual([(step["kind"], step["source"] and step["source"]["card"]) for step in steps],
                         [("option", "WW_092"), ("choice", None), ("end_turn", None), ("block", "EX1_308"),
                          ("end_turn", None), ("option", "TLC_451"), ("choice", None), ("option", "GDB_125"),
                          ("end_turn", None), ("block", "SW_075"), ("end_turn", None)])
        pick, choose, trade, after = steps[0], steps[1], steps[7], steps[8]
        self.assertEqual((pick["deck_bottom"], pick["draws"]),
                         ({"1": ["SW_075", "TTN_463", "WW_441"]}, []))    # 选择提供的次序
        self.assertEqual((choose["kind"], choose["choice"], choose["pick"], choose["deck_bottom"]),
                         ("choice", "GENERAL", ["TTN_463"], None))       # 替身的卡牌 ID; 牌库底记回打出那一步
        self.assertEqual(choose["draws"], [[1, "TTN_463", "bottom"], [1, "CS2_168"], [1, "GDB_125"]])
        self.assertNotIn("block", trade)                                # 交易不是一个动作块
        self.assertEqual((trade["deck_bottom"], trade["draws"]), (None, [[1, "LOOT_017"]]))
        self.assertEqual(trade["target"], trade["source"])              # 交易的目标是它自己
        self.assertEqual((after["state"]["p1"]["deck"], "GDB_125" in after["state"]["p1"]["hand"]),
                         (19, False))                                   # 它回了牌库: 抽一张、回一张, 张数没变
        for rest, draws, hand in (
                (None, [[1, "CS2_168"], [1, "GDB_125"], [1, "TTN_463", "bottom"]],      # 第二局真实对局的次序
                 ["TLC_451", "LOOT_017", "CS2_168", "CS2_168", "GDB_125", "TTN_463"]),
                ([], [[1, "SW_075", "bottom"], [1, "TTN_463", "bottom"]],              # 牌库里只剩这三张
                 ["TLC_451", "LOOT_017", "SW_075", "TTN_463"])):
            log = _Log()
            _pick_game(log, order=(2, 0, 1), picked=2, rest=rest, whole=False)   # 选项 WW_441、SW_075、TTN_463, 选最后一张
            play, choice, next_step = self._build(self._write(log))[0]["steps"][:3]
            self.assertEqual((play["source"]["card"], play["deck_bottom"], choice["deck_bottom"]),
                             ("WW_092", {"1": ["WW_441", "SW_075", "TTN_463"]}, None))
            self.assertEqual(choice["draws"], draws)
            self.assertEqual(next_step["state"]["p1"]["hand"], hand)    # 进手牌的先后照结算的次序

    # ---------- 10. 从牌库中间挑 ----------

    def test_picking_from_the_middle_of_the_deck_marks_the_draw_as_deck(self):
        """从牌库中间挑的选择(打出 TLC_451 之后的 choice 步): 选中的原实体进手牌, draws 里带 "deck";
        打出它的那一步和这一步都没有 deck_bottom。"""
        log = _Log()
        _pick_game(log)
        play, choose, after = self._build(self._write(log))[0]["steps"][5:8]
        self.assertEqual((play["source"]["card"], play["deck_bottom"], play["draws"]), ("TLC_451", None, []))
        self.assertEqual((choose["kind"], choose["pick"], choose["deck_bottom"]), ("choice", ["MIS_027"], None))
        self.assertEqual(choose["draws"], [[1, "MIS_027", "deck"]])
        self.assertIn("MIS_027", after["state"]["p1"]["hand"])         # 下一步开始时它已经在手牌里

    # ---------- 11. 手牌顺序 ----------

    def test_hand_order_follows_positions_and_puts_cards_without_one_last(self):
        """手牌顺序: 有位置标签的按位置排(本地玩家的手牌); 没有位置标签的(对手刚抽的牌)排在最后。"""
        record, _ = self._mirror_record()
        before, drawn = record["steps"][0]["state"], record["steps"][2]["state"]["p2"]
        self.assertEqual(before["p1"]["hand"], ["TSC_908", "WW_441", "MIS_027", "BT_300"])   # 按位置标签:
        self.assertEqual(before["p1"]["costs"], [1, 3, 3, 6])          # TSC_908 的实体号最大, 却在手牌第 1 位
        self.assertEqual(before["p2"]["hand"], [None, None, None, COIN, None])      # 补抽的那张实体号最小, 排最后
        self.assertEqual((drawn["hand"], drawn["costs"]),
                         ([None, None, None, COIN, None, None], [None, None, None, 0, None, None]))

    # ---------- 12. --game 和 --out ----------

    def test_game_option_selects_one_game_and_out_names_the_files(self):
        """--game N 只处理每个文件里的第 N 局(从 1 数); --out 把记录写成 game-<会话>-<NN>.json, 会话取日志
        目录名里 Hearthstone_ 后面那一截(年_月_日_时_分_秒); 目录名不是这个样子的(包括像 client 的目录名、
        后面却不是时刻的), 会话名是 log- 加文件路径的摘要, 文件名、目录名都不打出来; 不给 --out 就不写文件。"""
        log = _Log()
        _mirror(log, names={1: ANN, 2: BOB}, first=1, local=1, start="10:00:00")
        _mirror(log, names={1: BOB, 2: ANN}, first=1, local=2, start="11:00:00")
        path = self._write(log)
        records = self._build(path, session="2026_12_09_10_00_00")
        out = self.tmp_path / "out"
        summary = self._main(path, "--game", "2", "--out", out)
        written = out / "game-2026_12_09_10_00_00-02.json"
        self.assertEqual([p.name for p in out.iterdir()], [written.name])
        self.assertEqual(json.loads(written.read_text(encoding="utf-8")), records[1])
        self.assertEqual(summary.strip(), "2026_12_09_10_00_00: 1 record(s), 0 game(s) skipped")
        self._main(path, "--game", "1", "--out", out)
        self.assertEqual(sorted(p.name for p in out.iterdir()),
                         ["game-2026_12_09_10_00_00-01.json", written.name])
        first = json.loads((out / "game-2026_12_09_10_00_00-01.json").read_text(encoding="utf-8"))
        self.assertEqual(first, records[0])
        missing = self.tmp_path / "missing"
        summary = self._main(path, "--game", "3", "--out", missing)     # 没有第 3 局: 不成记录, 也不算跳过
        self.assertEqual((list(missing.iterdir()), summary.strip()),
                         ([], "2026_12_09_10_00_00: 0 record(s), 0 game(s) skipped"))
        plain = self._write(log, folder="logs")                         # 目录名里没有 Hearthstone_: 会话名是摘要
        session = replay.session_name(plain)
        self.assertRegex(session, r"^log-[0-9a-f]{12}$")
        summary = self._main(plain, "--out", self.tmp_path / "plain")   # 不给 --game: 两局都写
        self.assertEqual(sorted(p.name for p in (self.tmp_path / "plain").iterdir()),
                         [f"game-{session}-01.json", f"game-{session}-02.json"])
        self.assertIn(f"{session}: 2 record(s), 0 game(s) skipped", summary)
        self.assertIn("2026_12_09_10_00_00: 2 record(s) (not written), 0 game(s) skipped", self._main(path))
        look_alike = self._write(log, folder=f"Hearthstone_{ANN}")       # 像 client 的目录名, 后面却不是时刻
        self.assertRegex(replay.session_name(look_alike), r"^log-[0-9a-f]{12}$")

    # ---------- 13. 受伤 ----------

    def test_state_takes_damage_off_health_and_durability(self):
        """state 里的血量、耐久是 HEALTH、DURABILITY 减去 DAMAGE(日志里受伤、用掉耐久只改 DAMAGE): 英雄、
        随从受伤后的血量, 武器用掉一次后的耐久; 每一步看到的还是动作之前的数。"""
        log = _Log()
        _damage_game(log)
        (record,) = self._build(self._write(log))
        steps = record["steps"]
        self.assertEqual([(step["actor"], step["kind"], step.get("block"), (step["source"] or {}).get("card"),
                          (step["target"] or {}).get("card")) for step in steps],
                         [(1, "option", "PLAY", "CS2_168", None), (1, "end_turn", None, None, None),
                          (2, "block", "PLAY", "SW_075", None), (2, "end_turn", None, None, None),
                          (1, "option", "PLAY", "CS2_106", None), (1, "end_turn", None, None, None),
                          (2, "block", "PLAY", "CS2_120", None), (2, "end_turn", None, None, None),
                          (1, "option", "ATTACK", "HERO_07", "HERO_08"), (1, "option", "ATTACK", "CS2_168", "CS2_120"),
                          (1, "end_turn", None, None, None), (2, "end_turn", None, None, None)])
        self.assertEqual(steps[4]["source"], _ref(1, "HAND", "WEAPON", 1, "CS2_106"))
        self.assertEqual((steps[4]["state"]["p1"]["weapon"], steps[5]["state"]["p1"]["weapon"]),
                         (None, {"card": "CS2_106", "atk": 3, "durability": 2}))      # 装上之前、之后
        swing, ram, close = (step["state"] for step in steps[8:11])
        self.assertEqual(swing["p2"]["hero"], _hero("HERO_08"))                        # 砍之前: 满血
        self.assertEqual([(m["card"], m["health"]) for m in swing["p1"]["board"] + swing["p2"]["board"]],
                         [("CS2_168", 1), ("SW_075", 1), ("CS2_120", 3)])
        self.assertEqual(ram["p2"]["hero"], _hero("HERO_08", 27))                      # 砍之后: 30 - 3
        self.assertEqual(ram["p1"]["weapon"], {"card": "CS2_106", "atk": 3, "durability": 1})     # 2 - 1
        self.assertEqual([(m["card"], m["health"]) for m in close["p2"]["board"]],
                         [("SW_075", 1), ("CS2_120", 1)])                             # CS2_120 吃了 2 点
        self.assertEqual((close["p1"]["board"], close["p1"]["weapon"]["durability"], close["p2"]["hero"]["health"]),
                         ([], 1, 27))                                                  # 自己的随从死了

    # ---------- 14. 解析不了的 BLOCK_START ----------

    def test_block_start_that_cannot_be_parsed_keeps_the_block_tree(self):
        """BLOCK_START 解析不了不能像别的行一样一跳了之: 少了它, 它的 BLOCK_END 会把外面那一块关掉, 后面嵌着的
        块升到顶层, 多出一步、原来那一步被截断。表里没有的触发关键字、块类型换成中性的再解析: 记录和它们
        在表里时逐项相同, 这一行照旧计进 skipped_lines。顶层的块类型不在表里时换成 TRIGGER: 和别的触发块
        一样不单独成步。"""
        self.assertFalse(hasattr(GameTag, UNLISTED_KEYWORD))            # 前提: 这两个名字确实不在表里
        self.assertFalse(hasattr(BlockType, UNLISTED_BLOCK))
        clean, _ = self._mirror_record(nested=("TRIGGER", "BATTLECRY"))
        self.assertEqual([(step["actor"], step["kind"]) for step in clean["steps"]],
                         [(1, "option"), (1, "end_turn"), (2, "block"), (2, "end_turn"), (1, "end_turn")])
        self.assertEqual((clean["skipped_lines"], clean["block_types"]["TRIGGER"]), (0, 1))
        for nested in (("TRIGGER", UNLISTED_KEYWORD), (UNLISTED_BLOCK, "TAG_NOT_SET")):
            record, _ = self._mirror_record(nested=nested)
            self.assertEqual(record, {**clean, "skipped_lines": 1}, nested)
        # 顶层的块类型不在表里: 换成 TRIGGER, 和别的触发块一样不单独成步
        known, _ = self._mirror_record(top=("TRIGGER", "TAG_NOT_SET"))
        self.assertEqual(len(known["steps"]), 5)
        used = known["steps"][2]["state"]["p2"]["power"]["used"]         # 块里那一下照常记下
        self.assertEqual((known["block_types"]["TRIGGER"], used), (1, True))
        record, _ = self._mirror_record(top=(UNLISTED_BLOCK, "TAG_NOT_SET"))
        self.assertEqual(record, {**known, "skipped_lines": 1})

    # ---------- 15. 一次动作带出来的第二个顶层块 ----------

    def test_a_local_action_with_a_second_top_level_block_stays_one_step(self):
        """本地玩家的一次动作在日志里带出第二个顶层的动作块(打出之后又跟着一个块, 或者隔着一次一般选择):
        还是同一步(一次决定一步), 不单独成一步, 免得那一步开头的状态是结算到一半的。他的 option 步还开着
        的时候对手在顶层出的牌, 仍是对手的一步。"""
        for choose_first in (False, True):
            log = _Log()
            _chain_game(log, choose_first=choose_first)
            (record,) = self._build(self._write(log))
            steps = record["steps"]
            self.assertEqual([(step["actor"], step["kind"], step.get("block")) for step in steps],
                             [(1, "option", "PLAY")] + ([(1, "choice", None)] if choose_first else [])
                             + [(1, "end_turn", None), (2, "block", "PLAY"), (2, "end_turn", None)], choose_first)
            settled = steps[1 + choose_first]["state"]["p1"]             # 这一次动作结算完: 两张牌都打出去了
            self.assertEqual((settled["hand"], settled["mana_left"]), (["DAL_602"], 0))
            self.assertEqual(record["block_types"], {"PLAY": 3})          # 带出来的那个块也计了数
        log = _Log()
        _chain_game(log, end_turn=False)
        (record,) = self._build(self._write(log))
        # 他的 option 步还开着时对手在顶层出了牌: 那是对手的一步, 不并进来
        self.assertEqual([(step["actor"], step["kind"], step.get("block")) for step in record["steps"]],
                         [(1, "option", "PLAY"), (2, "block", "PLAY"), (2, "end_turn", None)])
