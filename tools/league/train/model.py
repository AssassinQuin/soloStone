"""网络：小的实体 Transformer。策略头给每个合法动作打分，价值头报胜率，换牌头给手牌每一行「留 / 不留」。

输入（一批决定）：状态行和动作行分开放。状态行 [批, 171]，每一行是「哪张卡 + 第二张卡 + 哪个原型 + 哪一种行 + 16 个数」；
动作行 [批, 512]，只有卡、第二卡和数（动作行没有行种类，种类嵌入里恒用 11；状态行里不再有种类 11），
经同一套嵌入拼在状态行序列后面（683 行一起过主干——这是「价值读全部行」的现状在新区间上的平移）。
行不够的地方补空行（valid / a_valid 为 0）；候选行没有原型（deck 是 -1）时 valid 也是 0，网络不读那一行。
deck_num [批, 9, 52] 是卡组画像：第 0 份是我的牌表，1–8 份按候选行次序；经一层线性投影加到我的卡组行
（固定块的第 9 行）和候选行（第 10 到 17 行）的行向量上。
数先做 sign(x)·log(1+|x|)：关键字的位能到 16384，压缩到 10 上下，小数几乎不变；这一步在模型里面，ONNX 那边也带着，
所以 C# 送进去的是原始的数。
卡牌身份嵌入和原型嵌入的初值都是小的 N(0, 0.02²)：没训练过的卡接近 0，行向量由内容那一半（类型、费用、身材、关键字）
决定；检查点按 ID 对齐时新卡拿的正是这个初值。

导出的 ONNX（C# 的 NeuralPolicy 按这些名字取；卡牌词表和原型名写在 metadata_props 里，键 card_vocab、arch_vocab、
deck_profile_len，C# 建会话时核对）：
  输入  card、card2、deck、kind  int64 [批, 171]；num  float [批, 171, 16]；valid  float [批, 171]；
        a_card、a_card2  int64 [批, 512]；a_num  float [批, 512, 16]；a_valid、is_action  float [批, 512]；
        deck_num  float [批, 9, 52]；deck_valid  float [批, 9]
  输出  logits  float [批, 683]（不是动作行是 -1e9；动作行是 171 之后的 512 个位置，C# 从 [171, 171+动作数) 读）；
        value  float [批]（胜率，0 到 1）；keep  float [批, 10]（换牌时手牌每一行留不留的分）；
        unseen  int64 [批]（输入里训练时没见过的卡有几张）
"""
from __future__ import annotations

import inspect
import math

import torch
from torch import nn

INPUTS = ("card", "card2", "deck", "num", "kind", "valid", "a_card", "a_card2", "a_num", "a_valid", "is_action",
          "deck_num", "deck_valid")
OUTPUTS = ("logits", "value", "keep", "unseen")
STATE_ROWS = 171     # Observation.MaxRows：FixedRows 18 + 手 10 + 场面 14 + 激活 1 + 计数 128
ACTION_ROWS = 512    # Observation.MaxActions
FIXED_ROWS = 18      # Observation.FixedRows：全局 0、资源 1–2、英雄技能武器 3–8、我的卡组 9、候选 10–17
CANDIDATE_START = 10  # 固定块里候选 8 行（种类 12）的起点
OWN_DECK_ROW = 9     # 我的卡组行（种类 16）：固定块的第 9 行
DECK_SLOTS = 9       # deck_num 的份数：0 我的牌表，1–8 候选行次序
HAND_OFFSET = FIXED_ROWS  # 手牌行从第 18 行起（格式 2 时是第 10 行）
HAND_ROWS = 10       # Observation.MaxHand
ACTION_KIND = 11     # 动作行在种类嵌入里的序号（状态行不再有种类 11）


def squashed(num: torch.Tensor) -> torch.Tensor:
    return num.sign() * torch.log1p(num.abs())


class Block(nn.Module):
    """一层自注意力（先归一化再算），掩码掉补的空行。"""

    def __init__(self, dim: int, heads: int):
        super().__init__()
        self.heads = heads
        self.norm = nn.LayerNorm(dim)
        self.qkv = nn.Linear(dim, 3 * dim)
        self.proj = nn.Linear(dim, dim)
        self.ff_norm = nn.LayerNorm(dim)
        self.ff = nn.Sequential(nn.Linear(dim, 4 * dim), nn.GELU(), nn.Linear(4 * dim, dim))

    def forward(self, x: torch.Tensor, valid: torch.Tensor) -> torch.Tensor:
        batch, rows, dim = x.shape
        q, k, v = self.qkv(self.norm(x)).chunk(3, dim=-1)
        split = lambda t: t.view(batch, rows, self.heads, dim // self.heads).transpose(1, 2)  # noqa: E731
        q, k, v = split(q), split(k), split(v)
        scores = q @ k.transpose(-2, -1) / math.sqrt(dim // self.heads)
        scores = scores.masked_fill(valid[:, None, None, :] == 0, -1e9)
        hidden = (scores.softmax(dim=-1) @ v).transpose(1, 2).reshape(batch, rows, dim)
        x = x + self.proj(hidden)
        return x + self.ff(self.ff_norm(x))


class Net(nn.Module):
    def __init__(self, vocab: int, width: int = 16, dim: int = 64, heads: int = 4, layers: int = 2, kinds: int = 17,
                 decks: int = 1, profiles: int = 52):
        # decks：原型词表大小（候选行、我的卡组行的 deck 嵌入）。必须显式给定：它随统计文件变，不吃默值。
        # profiles：卡组画像的长度（deck_num 最后一维）。
        super().__init__()
        self.vocab, self.width, self.dim, self.profiles = vocab, width, dim, profiles
        self.card = nn.Embedding(vocab + 1, dim, padding_idx=vocab)   # 序号 vocab 是「没有卡」
        self.deck = nn.Embedding(decks + 1, dim, padding_idx=decks)   # 序号 decks 是「不是候选行」（deck 是 -1 的行）
        self.kind = nn.Embedding(kinds, dim)
        self.num = nn.Linear(width, dim)
        self.profile = nn.Linear(profiles, dim)                       # deck_num 的投影
        self.blocks = nn.ModuleList(Block(dim, heads) for _ in range(layers))
        self.norm = nn.LayerNorm(dim)
        self.policy = nn.Linear(dim, 1)
        self.value = nn.Sequential(nn.Linear(dim, dim), nn.GELU(), nn.Linear(dim, 1))
        self.keep = nn.Linear(dim, 1)
        self.register_buffer("seen", torch.zeros(vocab, dtype=torch.float32))   # 训练时见过的是 1
        # 身份嵌入和原型嵌入都是小初值（N(0, 0.02²)）；「没有」的那一行保持 0。
        with torch.no_grad():
            for table in (self.card, self.deck):
                table.weight.normal_(0.0, 0.02)
                table.weight[table.padding_idx].zero_()

    def forward(self, card: torch.Tensor, card2: torch.Tensor, deck: torch.Tensor, num: torch.Tensor, kind: torch.Tensor,
                valid: torch.Tensor, a_card: torch.Tensor, a_card2: torch.Tensor, a_num: torch.Tensor, a_valid: torch.Tensor,
                is_action: torch.Tensor, deck_num: torch.Tensor, deck_valid: torch.Tensor):
        none = torch.full_like(card, self.vocab)
        x = self.card(torch.where(card < 0, none, card)) + self.card(torch.where(card2 < 0, none, card2))
        no_deck = torch.full_like(deck, self.deck.num_embeddings - 1)
        x = x + self.deck(torch.where(deck < 0, no_deck, deck)) + self.kind(kind) + self.num(squashed(num))
        # 卡组画像：我的卡组行（第 9 行）拿我的那份（deck_num 0），候选 8 行（第 10 到 17 行）拿各自的画像（deck_num 1–8）；
        # 无效的份（deck_valid 为 0，空出来的候选行）不添乱。
        profiles = self.profile(deck_num)
        delta = torch.cat([profiles.new_zeros(profiles.shape[0], OWN_DECK_ROW, self.dim),
                           profiles[:, :1], profiles[:, 1:]], dim=1)
        weight = torch.cat([deck_valid.new_zeros(deck_valid.shape[0], OWN_DECK_ROW),
                            deck_valid[:, :1], deck_valid[:, 1:]], dim=1)
        x = torch.cat([x[:, :FIXED_ROWS] + delta * weight[:, :, None], x[:, FIXED_ROWS:]], dim=1)
        # 动作行：同一套嵌入，行种类恒为 ACTION_KIND，原型恒是「没有」（补的空行是 0 向量，等价）。
        none_action = torch.full_like(a_card, self.vocab)
        actions = self.card(torch.where(a_card < 0, none_action, a_card)) + self.card(torch.where(a_card2 < 0, none_action, a_card2))
        actions = actions + self.kind(torch.full_like(a_card, ACTION_KIND)) + self.num(squashed(a_num))
        x = torch.cat([x, actions], dim=1)
        valid_all = torch.cat([valid, a_valid], dim=1)
        for block in self.blocks:
            x = block(x, valid_all)
        x = self.norm(x)
        is_action_all = torch.cat([torch.zeros_like(valid), is_action], dim=1)
        logits = self.policy(x).squeeze(-1) * is_action_all + (is_action_all - 1) * 1e9
        value = torch.sigmoid(self.value(x[:, 0])).squeeze(-1)
        keep = self.keep(x[:, HAND_OFFSET:HAND_OFFSET + HAND_ROWS]).squeeze(-1)
        unseen = (self.unseen_count(card, valid) + self.unseen_count(card2, valid)
                  + self.unseen_count(a_card, a_valid) + self.unseen_count(a_card2, a_valid))
        return logits, value, keep, unseen

    def unseen_count(self, card: torch.Tensor, valid: torch.Tensor) -> torch.Tensor:
        """输入里有几张卡是训练时没见过的（真行里、序号是词表里的、seen 是 0）。"""
        index = torch.where(card < 0, torch.zeros_like(card), card)
        return ((self.seen[index] == 0) & (card >= 0) & (valid > 0)).sum(dim=1).to(torch.int64)

    def mark_seen(self, cards: torch.Tensor):
        for index in cards.unique().tolist():
            if index >= 0:
                self.seen[index] = 1.0


def export(model: Net, path, card_vocab=None, arch_vocab=None, batch: str = "batch") -> None:
    """导出 ONNX：批的大小不定，状态 171 行、动作 512 行、画像 9 份都是固定形状（C# 那边补空）。
    card_vocab / arch_vocab 给了就写进 metadata_props（键 card_vocab、arch_vocab，换行连接，次序同词表），
    deck_profile_len 总是写；C# 的 NeuralPolicy 建会话时拿它们核对引擎的卡表和原型表。"""
    model = model.cpu().eval()
    sample = dict(
        card=torch.zeros(1, STATE_ROWS, dtype=torch.int64), card2=torch.zeros(1, STATE_ROWS, dtype=torch.int64),
        deck=torch.zeros(1, STATE_ROWS, dtype=torch.int64), num=torch.zeros(1, STATE_ROWS, model.width),
        kind=torch.zeros(1, STATE_ROWS, dtype=torch.int64), valid=torch.ones(1, STATE_ROWS),
        a_card=torch.zeros(1, ACTION_ROWS, dtype=torch.int64), a_card2=torch.zeros(1, ACTION_ROWS, dtype=torch.int64),
        a_num=torch.zeros(1, ACTION_ROWS, model.width), a_valid=torch.ones(1, ACTION_ROWS),
        is_action=torch.ones(1, ACTION_ROWS),
        deck_num=torch.zeros(1, DECK_SLOTS, model.profiles), deck_valid=torch.ones(1, DECK_SLOTS),
    )
    dynamic = {name: {0: batch} for name in INPUTS}
    dynamic.update({name: {0: batch} for name in OUTPUTS})
    # torch 2.9 起默认的导出器换成了新的；老一点的 torch（2.2）还不认这个参数。
    legacy = {"dynamo": False} if "dynamo" in inspect.signature(torch.onnx.export).parameters else {}
    with torch.no_grad():
        torch.onnx.export(model, tuple(sample[name] for name in INPUTS), str(path), input_names=list(INPUTS),
                          output_names=list(OUTPUTS), dynamic_axes=dynamic, opset_version=17, **legacy)
    import onnx   # 元数据这一步用 onnx 库补：训练环境里有；系统 Python 的导出测试本来就需要它。

    exported = onnx.load(str(path))

    def put(key: str, value: str) -> None:
        prop = exported.metadata_props.add()
        prop.key, prop.value = key, value

    if card_vocab is not None:
        put("card_vocab", "\n".join(card_vocab))
    if arch_vocab is not None:
        put("arch_vocab", "\n".join(arch_vocab))
    put("deck_profile_len", str(model.profiles))
    onnx.save(exported, str(path))
