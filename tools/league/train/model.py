"""网络：小的实体 Transformer。主干只过 171 行状态行；动作行不进主干——它们是指针层的查询，对主干算好的
状态行做一层交叉注意力（4 头），每个动作一个分。

输入（一批决定）：状态行和动作行分开放。状态行 [批, 171]，每一行是「哪张卡 + 第二张卡 + 哪个原型 + 哪一种行 + 16 个数」；
动作行 [批, 512]，只有卡、第二卡和数（动作行没有行种类，种类嵌入里恒用 11；状态行里不再有种类 11），
经同一套嵌入嵌成查询向量。行不够的地方补空行（valid / a_valid 为 0）；候选行没有原型（deck 是 -1）时 valid 也是 0，
网络不读那一行。
deck_num [批, 9, 52] 是卡组画像：第 0 份是我的牌表，1–8 份按候选行次序；经一层线性投影加到我的卡组行
（固定块的第 9 行）和候选行（第 10 到 17 行）的行向量上。
数先做 sign(x)·log(1+|x|)：关键字的位能到 16384，压缩到 10 上下，小数几乎不变；这一步在模型里面，ONNX 那边也带着，
所以 C# 送进去的是原始的数。
卡牌身份嵌入和原型嵌入的初值都是小的 N(0, 0.02²)：没训练过的卡接近 0，行向量由内容那一半（类型、费用、身材、关键字）
决定；检查点按 ID 对齐时新卡拿的正是这个初值。
种类嵌入 18 行：状态行的 17 种 + 动作行的 11。

七个头，全读主干算好的状态行（价值不读动作）：
  value / win_now / lose_soon  读全局行（第 0 行），过 Sigmoid 报 0 到 1；
  keep                         读手牌 10 行，每行一个「留不留」的分；
  belief                       读候选 8 行：合法候选行上的 softmax，不是候选的行是 0；
  route                        读全局行，分到 ROUTE_CLASSES（8）类；
  unseen                       不学：数输入里训练时没见过的卡（seen 缓冲记着）。
策略不打分表了——分数出自指针层（旧 的逐行 policy 线性层删掉）。

规模三档（SIZES，(宽, 层数, 注意力头数)）：S=(96,3,4)、M=(128,4,4)、L=(192,6,8)；指针层恒 1 层 4 头。

导出的 ONNX（C# 的评估器按这些名字取；卡牌词表和原型名写在 metadata_props 里，键 card_vocab、arch_vocab、
deck_profile_len，C# 建会话时核对）：
  输入  card、card2、deck、kind  int64 [批, 171]；num  float [批, 171, 16]；valid  float [批, 171]；
        a_card、a_card2  int64 [批, 512]；a_num  float [批, 512, 16]；a_valid、is_action  float [批, 512]；
        deck_num  float [批, 9, 52]；deck_valid  float [批, 9]
  输出  logits  float [批, 512]（动作段，与动作张量对齐；is_action 为 0 的位置是 -1e9；C# 只读前 ActionCount 个）；
        value、win_now、lose_soon  float [批]；keep  float [批, 10]；belief  float [批, 8]；route  float [批, 8]；
        unseen  int64 [批]（输入里训练时没见过的卡有几张）
"""
from __future__ import annotations

import inspect
import math

import torch
from torch import nn

INPUTS = ("card", "card2", "deck", "num", "kind", "valid", "a_card", "a_card2", "a_num", "a_valid", "is_action",
          "deck_num", "deck_valid")
OUTPUTS = ("logits", "value", "win_now", "lose_soon", "keep", "belief", "route", "unseen")
STATE_ROWS = 171     # Observation.MaxRows：FixedRows 18 + 手 10 + 场面 14 + 激活 1 + 计数 128
ACTION_ROWS = 512    # Observation.MaxActions
FIXED_ROWS = 18      # Observation.FixedRows：全局 0、资源 1–2、英雄技能武器 3–8、我的卡组 9、候选 10–17
CANDIDATE_START = 10  # 固定块里候选 8 行（种类 12）的起点
OWN_DECK_ROW = 9     # 我的卡组行（种类 16）：固定块的第 9 行
DECK_SLOTS = 9       # deck_num 的份数：0 我的牌表，1–8 候选行次序
HAND_OFFSET = FIXED_ROWS  # 手牌行从第 18 行起（格式 2 时是第 10 行）
HAND_ROWS = 10       # Observation.MaxHand
MAX_CANDIDATES = 8   # Observation.MaxCandidates
ACTION_KIND = 11     # 动作行在种类嵌入里的序号（状态行不再有种类 11）
ROUTE_CLASSES = 8    # route 头的类数（builder 补定，step 7 聚类时可改）
SIZES = {"S": (96, 3, 4), "M": (128, 4, 4), "L": (192, 6, 8)}   # (dim, layers, heads)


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


class Pointer(nn.Module):
    """指针层：动作行当查询，对主干算好的状态行做一层交叉注意力（4 头），每个动作一个分。没有 动作数² 那一项。"""

    def __init__(self, dim: int, heads: int = 4):
        super().__init__()
        self.heads = heads
        self.norm_q, self.norm_kv = nn.LayerNorm(dim), nn.LayerNorm(dim)
        self.q = nn.Linear(dim, dim)
        self.kv = nn.Linear(dim, 2 * dim)
        self.proj = nn.Linear(dim, dim)
        self.score = nn.Linear(dim, 1)

    def forward(self, q: torch.Tensor, kv: torch.Tensor, kv_valid: torch.Tensor) -> torch.Tensor:
        b, n, d = q.shape
        r = kv.shape[1]
        h = d // self.heads
        qq = self.q(self.norm_q(q)).view(b, n, self.heads, h).transpose(1, 2)
        k, v = self.kv(self.norm_kv(kv)).chunk(2, dim=-1)
        k = k.view(b, r, self.heads, h).transpose(1, 2)
        v = v.view(b, r, self.heads, h).transpose(1, 2)
        scores = qq @ k.transpose(-2, -1) / math.sqrt(h)
        scores = scores.masked_fill(kv_valid[:, None, None, :] == 0, -1e9)
        attn = (scores.softmax(dim=-1) @ v).transpose(1, 2).reshape(b, n, d)
        return self.score(attn + self.proj(attn))       # [批, 动作数, 1]


class Net(nn.Module):
    def __init__(self, vocab: int, width: int = 16, dim: int = 64, heads: int = 4, layers: int = 2, kinds: int = 18,
                 decks: int = 1, profiles: int = 52, route_classes: int = ROUTE_CLASSES):
        # decks：原型词表大小（候选行、我的卡组行的 deck 嵌入）。必须显式给定：它随统计文件变，不吃默值。
        # profiles：卡组画像的长度（deck_num 最后一维）。
        # kinds：种类嵌入的行数，18 = 状态行的 17 种 + 动作行的 11。
        # route_classes：route 头的类数。
        super().__init__()
        self.vocab, self.width, self.dim, self.profiles = vocab, width, dim, profiles
        self.card = nn.Embedding(vocab + 1, dim, padding_idx=vocab)   # 序号 vocab 是「没有卡」
        self.deck = nn.Embedding(decks + 1, dim, padding_idx=decks)   # 序号 decks 是「不是候选行」（deck 是 -1 的行）
        self.kind = nn.Embedding(kinds, dim)
        self.num = nn.Linear(width, dim)
        self.profile = nn.Linear(profiles, dim)                       # deck_num 的投影
        self.blocks = nn.ModuleList(Block(dim, heads) for _ in range(layers))
        self.norm = nn.LayerNorm(dim)
        self.pointer = Pointer(dim, 4)
        self.value = nn.Sequential(nn.Linear(dim, dim), nn.GELU(), nn.Linear(dim, 1))
        self.win_now = nn.Sequential(nn.Linear(dim, dim), nn.GELU(), nn.Linear(dim, 1))
        self.lose_soon = nn.Sequential(nn.Linear(dim, dim), nn.GELU(), nn.Linear(dim, 1))
        self.keep = nn.Linear(dim, 1)
        self.belief = nn.Linear(dim, 1)
        self.route = nn.Linear(dim, route_classes)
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
        # 主干只过 171 行状态行；动作行不进主干。
        for block in self.blocks:
            x = block(x, valid)
        h = self.norm(x)
        # 动作行：同一套嵌入（种类恒为 ACTION_KIND，原型恒是「没有」，补的空行是 0 向量），当指针层的查询。
        none_action = torch.full_like(a_card, self.vocab)
        actions = self.card(torch.where(a_card < 0, none_action, a_card)) + self.card(torch.where(a_card2 < 0, none_action, a_card2))
        actions = actions + self.kind(torch.full_like(a_card, ACTION_KIND)) + self.num(squashed(a_num))
        logits = self.pointer(actions, h, valid).squeeze(-1)                    # [批, 512]
        logits = logits * is_action + (is_action - 1) * 1e9                     # 不是动作的位置是 -1e9
        value = torch.sigmoid(self.value(h[:, 0])).squeeze(-1)
        win_now = torch.sigmoid(self.win_now(h[:, 0])).squeeze(-1)
        lose_soon = torch.sigmoid(self.lose_soon(h[:, 0])).squeeze(-1)
        keep = self.keep(h[:, HAND_OFFSET:HAND_OFFSET + HAND_ROWS]).squeeze(-1)
        cand = self.belief(h[:, CANDIDATE_START:CANDIDATE_START + MAX_CANDIDATES]).squeeze(-1)   # [批, 8]
        mask = deck_valid[:, 1:]                                                # 候选 8 行的有效位
        belief = torch.softmax(cand.masked_fill(mask == 0, -1e9), dim=1) * mask  # 不是候选的是 0
        route = self.route(h[:, 0])
        unseen = (self.unseen_count(card, valid) + self.unseen_count(card2, valid)
                  + self.unseen_count(a_card, a_valid) + self.unseen_count(a_card2, a_valid))
        return logits, value, win_now, lose_soon, keep, belief, route, unseen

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
    8 个输出（logits 是动作段 [批, 512]，不是动作的位置是 -1e9）。card_vocab / arch_vocab 给了就写进
    metadata_props（键 card_vocab、arch_vocab，换行连接，次序同词表），deck_profile_len 总是写；
    C# 的评估器建会话时拿它们核对引擎的卡表和原型表。"""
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
