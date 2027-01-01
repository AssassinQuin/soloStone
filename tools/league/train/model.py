"""网络：小的实体 Transformer。主干只过 171 行状态行；动作行不进主干——它们是指针层的查询，对主干算好的
状态行做一层交叉注意力（4 头），每个动作一个分。

输入（一批决定）：状态行和动作行分开放。状态行 [批, 171]，每一行是「哪张卡 + 第二张卡 + 哪个原型 + 哪一种行 + 16 个数」；
动作行 [批, 512]，只有卡、第二卡和数（动作行没有行种类，种类嵌入里恒用 11；状态行里不再有种类 11），
经同一套嵌入嵌成查询向量。行不够的地方补空行（valid / a_valid 为 0）；候选行没有原型（deck 是 -1）时 valid 也是 0，
网络不读那一行。
deck_num [批, 9, 52] 是卡组画像：第 0 份是我的牌表，1–8 份按候选行次序；计数先和 num 一样做 sign(x)·log(1+|x|)
（裸计数能到 82，是别的项在初始时的约 5 倍，信念头因此学得慢；2026-12-19 压缩），再经一层线性投影加到我的卡组行
（固定块的第 9 行）和候选行（第 10 到 17 行）的行向量上。
数先做 sign(x)·log(1+|x|)：关键字的位能到 16384，压缩到 10 上下，小数几乎不变；这一步在模型里面，ONNX 那边也带着，
所以 C# 送进去的是原始的数。
卡牌身份嵌入和原型嵌入的初值都是小的 N(0, 0.02²)，训练时对它们不加权重衰减（decay_parameters 把两张表单列；
其余参数衰减 0.01）：没训练过的卡接近 0，行向量由内容那一半（类型、费用、身材、关键字）决定；检查点按 ID 对齐时
新卡拿的正是这个初值。
种类嵌入 18 行：状态行的 17 种 + 动作行的 11。

七个头（HEAD_OUTPUTS 是头到输出名的对照），全读主干算好的状态行（价值不读动作）：
  value   最终胜率     读全局行（第 0 行）。分布头（value_bins>1）对支持点报 softmax 后的期望，仍是 0 到 1 的标量，
          语义与旧标量头（value_bins=1，过 Sigmoid，历史检查点）一致——C# 评估器读的输出名字和形状都不变；
  policy  策略         指针层给每个动作一个分（logits），不是动作的位置是 -1e9；
  keep    换牌         读手牌 10 行，每行一个「留不留」的分；
  belief  信念         读候选 8 行：合法候选行上的 softmax，不是候选的行是 0；
  win_now 终结、lose_soon 威胁   读全局行，过 Sigmoid；
  route   路线         读全局行，分到 ROUTE_CLASSES 类；
  unseen  不学：数输入里训练时没见过的卡（seen 缓冲记着）。

头集（HEAD_SETS，12-16 第 6 节三个并排训练的网络）：value = 只有价值（V）、v1 = 今天的三个头（价值、策略、换牌）、
v2 = 七个头。plan 使用价值、策略、信念与回合窗口。头集的名字、各头默认损失权重和导出的输出次序都定义在 heads.py 的一张表里（HEAD_TABLE）。
Net(head_set=…) 统一构建各头参数（检查点的张量齐全，换了头集也能接着训），forward 只算
和导出当前头集里的头（set_heads）；一个头的损失权重是 0 时训练器把它从头集里拿掉，导出的 ONNX 就没有那个输出
（路线头可以整体摘掉，靠的是这个）。

身份 dropout（identity_dropout，缺省 0，关着）：训练期每个决定独立地以这个概率摘掉「对手候选身份」、再独立地以同一
概率摘掉「自己原型」（identity_masks 采样，drop_identity 摘，fit 每一步调一次）。价值头能从候选行的原型嵌入和画像直接
读出对阵先验，星形拓扑的数据（一个原型对其它所有原型）上这是一条捷径：对阵表不看局面就能排对绝大多数决定，价值头因此
不学局面。身份缺席时它只能从场面、英雄、双方打过的牌给价值，摘法就是评估消融「去掉身份的 Brier」量的那一种（drop_identity）。
forward 本身不变：推理、打分、导出、对拍都看不到这一步；检查点里没有它，fit 的记录里有。

损失旗标（loss_mode，缺省关）：fit 里开着时 forward 在输出元组末尾多回一个 value_logits（[批, value_bins]，未过
softmax），损失侧（batches._value_loss）拿它对 two-hot 标签做交叉熵。推理、打分、导出、对拍都缺省关：输出元组、
输出次序和数值与过去逐位一致；分布头的期望 value 本身不随旗标变。

规模三档（SIZES，(宽, 层数, 注意力头数)）：S=(96,3,4)、M=(128,4,4)、L=(192,6,8)；指针层恒 1 层 4 头。初值 M
（约 235 万参数，其中卡牌身份嵌入 11,523 × 128 = 148 万）。

导出的 ONNX（C# 的评估器按这些名字取；卡牌词表和原型名写在 metadata_props 里，键 card_vocab、arch_vocab、
deck_profile_len，C# 建会话时核对）：
  输入  card、card2、deck、kind  int64 [批, 171]；num  float [批, 171, 16]；valid  float [批, 171]；
        a_card、a_card2  int64 [批, 512]；a_num  float [批, 512, 16]；a_valid、is_action  float [批, 512]；
        deck_num  float [批, 9, 52]；deck_valid  float [批, 9]        （13 个输入照旧，头集不改输入）
  输出  只导出头集里的头，次序照 OUTPUTS：logits  float [批, 512]（动作段，与动作张量对齐；is_action 为 0 的位置是 -1e9；
        C# 只读前 ActionCount 个）；value、win_now、lose_soon  float [批]；keep  float [批, 10]；belief  float [批, 8]；
        route  float [批, ROUTE_CLASSES]；horizon float [批, 4]；unseen  int64 [批]（总是导出）
  元数据  card_vocab、arch_vocab（换行连接，次序同词表）、deck_profile_len，加 route_classes（route 的宽度）、
        route_centres（路线聚类，samples.Routes.to_json 的 JSON 串）、head_set、outputs（换行连接的输出名）。
"""
from __future__ import annotations

import inspect
import math

import torch
from torch import nn

from .heads import (ACCEPTANCE_HEADS, DEFAULT_WEIGHTS, HEAD_OUTPUTS, HEAD_SETS, HEADS, HEAD_TABLE, OUTPUTS,
                    acceptance_eligible, head_set_arg, head_set_name, outputs_for)

INPUTS = ("card", "card2", "deck", "num", "kind", "valid", "a_card", "a_card2", "a_num", "a_valid", "is_action",
          "deck_num", "deck_valid")
STATE_ROWS = 171     # Observation.MaxRows：FixedRows 18 + 手 10 + 场面 14 + 激活 1 + 计数 128
ACTION_ROWS = 512    # Observation.MaxActions
FIXED_ROWS = 18      # Observation.FixedRows：全局 0、资源 1–2、英雄技能武器 3–8、我的卡组 9、候选 10–17
CANDIDATE_START = 10  # 固定块里候选 8 行（种类 12）的起点
OWN_DECK_ROW = 9     # 我的卡组行（种类 16）：固定块的第 9 行
DECK_SLOTS = 9       # deck_num 的份数：0 我的牌表，1–8 候选行次序
HAND_OFFSET = FIXED_ROWS  # 手牌行从第 18 行起
HAND_ROWS = 10       # Observation.MaxHand
MAX_CANDIDATES = 8   # Observation.MaxCandidates
ACTION_KIND = 11     # 动作行在种类嵌入里的序号（状态行不再有种类 11）
# 路线头的类数（模型常数）。第 7 步在第 0 轮采集的 9,002 份赢了的训练记录上量的组内离散曲线（18 张在至少 5% 的赢局里
# 打出过的卡 + 回合数，标准化；类数 1 到 12 的组内平方和占总方差的比例）：
#   1.000, 0.893, 0.858, 0.829, 0.806, 0.790, 0.776, 0.766, 0.757, 0.749, 0.741, 0.734
# 离首尾连线最远的一点在 4 类（knee）；四类读得出来：短局靠剑、恩佐斯站场不长打、两种长局。8 是第 3 步的占位值。
ROUTE_CLASSES = 4
SIZES = {"S": (96, 3, 4), "M": (128, 4, 4), "L": (192, 6, 8)}   # (dim, layers, heads)
VALUE_BINS = 17          # value 头分布支持点的个数：support_b = linspace(0,1,B)，B=17 时 0.5 恰是中间整格，平局整格落点
VALUE_GAMMA = 4.0        # 旧标量检查点迁移成分布头的 γ（迁移 logits_b = γ·s_b·z，单调性靠它；load_model 记进加载信息）
VALUE_PROBE_TOL = 0.05   # 迁移探针的收留线：迁移后新旧 value 的平均 |Δ| 小于它才收，超了降级（checkpoints.load_model）。
# 0.05 是实证值：γ 在 3–12 全族扫描里最优（γ=4）也只能到 0.0395——这套「支持点缩放」映射对校准过的旧标量头
# 到不了 0.02（越小的 γ 越平坦、对自信预测差越远）；0.05 仍能拦住真正装坏的迁移。


def squashed(num: torch.Tensor) -> torch.Tensor:
    return num.sign() * torch.log1p(num.abs())


def drop_identity(tensors: dict, opponent: torch.Tensor, own: torch.Tensor) -> dict:
    """把一批输入里的身份按决定摘掉，回新的输入表（没改的张量原样共享）。opponent / own 是 [批, 1] 的 bool，为真的决定
    摘掉那一段。训练期的身份 dropout（fit）和评估的消融列（evaluation）走的是同一个函数，训练时看到的输入分布就是
    「去掉身份的 Brier」量的那一种。
      对手候选身份  候选 8 行（第 10 到 17 行）整行作废：deck 置 -1、valid 置 0、deck_valid 的 1 到 8 份置 0。不只摘原型嵌入：
                    候选行的第 0 格是占比、换牌时第 4 格就是归一化的先验，都随原型而定，留着这一行就还是身份。
      自己原型      我的卡组行（第 9 行）deck 置 -1、deck_valid 第 0 份置 0（画像的投影连同它的偏置一起不添）；牌数和单卡
                    最多几张留在 num 里。"""
    batch = tensors["deck"].shape[0]
    opponent = torch.broadcast_to(opponent.reshape(batch, 1), (batch, MAX_CANDIDATES))
    own = own.reshape(batch)
    deck, valid, deck_valid, deck_num = tensors["deck"], tensors["valid"], tensors["deck_valid"], tensors["deck_num"]
    out = dict(tensors)
    out["deck"] = deck.clone()
    # 与 Observation.ZoneOriginalDeck 一致，屏蔽牌表副本，同时保留当前手牌与剩余牌库。
    original = (tensors["kind"] == 10) & (tensors["num"][:, :, 0] == 8)
    out["valid"] = valid.masked_fill(original & own[:, None], 0)
    out["deck_valid"] = deck_valid.clone()
    out["deck_num"] = deck_num.clone()
    rows = slice(CANDIDATE_START, CANDIDATE_START + MAX_CANDIDATES)
    out["deck"][:, rows] = torch.where(opponent, -1, deck[:, rows])
    out["valid"][:, rows] = torch.where(opponent, torch.zeros_like(valid[:, rows]), valid[:, rows])
    out["deck_valid"][:, 1:] = torch.where(opponent, torch.zeros_like(deck_valid[:, 1:]), deck_valid[:, 1:])
    out["deck"][:, OWN_DECK_ROW] = torch.where(own, -1, deck[:, OWN_DECK_ROW])
    out["deck_valid"][:, 0] = torch.where(own, torch.zeros_like(deck_valid[:, 0]), deck_valid[:, 0])
    out["deck_num"][:, 0] = torch.where(own[:, None], torch.zeros_like(deck_num[:, 0]), deck_num[:, 0])
    return out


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
                 decks: int = 1, profiles: int = 52, route_classes: int = ROUTE_CLASSES, value_bins: int = VALUE_BINS,
                 head_set: str | tuple = "v2"):
        # decks：原型词表大小（候选行、我的卡组行的 deck 嵌入）。必须显式给定：它随统计文件变，不吃默值。
        # profiles：卡组画像的长度（deck_num 最后一维）。
        # kinds：种类嵌入的行数，18 = 状态行的 17 种 + 动作行的 11。
        # route_classes：route 头的类数。
        # value_bins：value 头的输出宽度。1 = 旧标量头（过 Sigmoid，历史检查点的形状）；>1 = 分布头（softmax 期望）。
        # head_set：HEAD_SETS 的名字，或者一份头名（set_heads 的写法）：forward 和导出算哪些头。
        super().__init__()
        self.mechanics = None
        self.vocab, self.width, self.dim, self.profiles = vocab, width, dim, profiles
        self.value_bins = int(value_bins)
        self.card = nn.Embedding(vocab + 1, dim, padding_idx=vocab)   # 序号 vocab 是「没有卡」
        self.deck = nn.Embedding(decks + 1, dim, padding_idx=decks)   # 序号 decks 是「不是候选行」（deck 是 -1 的行）
        self.kind = nn.Embedding(kinds, dim)
        self.num = nn.Linear(width, dim)
        self.profile = nn.Linear(profiles, dim)                       # deck_num 的投影
        self.blocks = nn.ModuleList(Block(dim, heads) for _ in range(layers))
        self.norm = nn.LayerNorm(dim)
        self.pointer = Pointer(dim, 4)
        self.value = nn.Sequential(nn.Linear(dim, dim), nn.GELU(), nn.Linear(dim, self.value_bins))
        self.win_now = nn.Sequential(nn.Linear(dim, dim), nn.GELU(), nn.Linear(dim, 1))
        self.lose_soon = nn.Sequential(nn.Linear(dim, dim), nn.GELU(), nn.Linear(dim, 1))
        self.keep = nn.Linear(dim, 1)
        self.belief = nn.Linear(dim, 1)
        self.route = nn.Linear(dim, route_classes)
        self.register_buffer("seen", torch.zeros(vocab, dtype=torch.float32))   # 训练时见过的是 1
        # 分布支持点：不进检查点（persistent=False，旧检查点 strict 装载不认它），跟着模型走设备。
        self.register_buffer("support", torch.linspace(0.0, 1.0, self.value_bins), persistent=False)
        # 身份嵌入和原型嵌入都是小初值（N(0, 0.02²)）；「没有」的那一行保持 0。
        with torch.no_grad():
            for table in (self.card, self.deck):
                table.weight.normal_(0.0, 0.02)
                table.weight[table.padding_idx].zero_()
        self.horizon = nn.Linear(dim, 4)
        self.set_heads(head_set_arg(head_set) if isinstance(head_set, str) else head_set)
        self.identity_dropout = 0.0   # 身份 dropout 的概率（训练期 fit 用；0 关着，见模块说明）
        self.loss_mode = False        # 分布头的损失旗标（训练期 fit 用；关着 forward 不多回 value_logits，见模块说明）
        self.value_init = None        # load_model 记的 value 头装载路径（迁移/降级/原生），fit 抄进 fit_record

    def set_heads(self, names) -> None:
        """forward 和导出算哪些头（头名，见 HEAD_OUTPUTS）。unseen 不学，永远有。"""
        names = tuple(names)                      # 生成器只走得一遍：先落成元组
        unknown = [name for name in names if name not in HEAD_OUTPUTS]
        if unknown:
            raise ValueError(f"unknown heads {unknown}: the heads are {', '.join(HEAD_OUTPUTS)}")
        self.heads = frozenset(names)

    def identity_masks(self, count: int, device) -> tuple[torch.Tensor, torch.Tensor]:
        """训练期的身份 dropout 采样：每个决定独立地以 identity_dropout 的概率摘掉对手候选身份、再独立地以同一概率摘掉
        自己原型。回两张 [批, 1] 的 bool（摘对手的、摘自己的），给 drop_identity。随机数走 torch 的全局种子（fit 定的）。"""
        p = float(self.identity_dropout)
        if not 0.0 <= p <= 1.0:
            raise ValueError(f"identity_dropout must be in [0, 1], got {p:g}")
        return torch.rand(count, 1, device=device) < p, torch.rand(count, 1, device=device) < p

    @property
    def output_names(self) -> tuple:
        """forward 回的输出，次序照头集表里的 outputs 顺序：头集里的头的输出加 unseen。导出的 ONNX 也是这些。"""
        return outputs_for(self.heads)

    def enable_mechanics(self, ids, expected=None):
        """按当前词表对齐静态特征，保留原始身份和已见标志。"""
        from .mechanics import table
        if len(ids) != self.vocab:
            raise ValueError("mechanism vocabulary mismatch")
        matrix, info = table(ids)
        if expected is not None and expected != info:
            raise ValueError("card feature contract changed")
        self.mechanics = info
        self.register_buffer("static_cards", matrix.to(self.card.weight.device), persistent=False)
        self.effect = nn.Linear(matrix.shape[1], self.dim, bias=False).to(self.card.weight.device)

    def shared_cards(self):
        # 未见 ID 没有训练过的残差。推理仍独立报告 unseen，不能把共享特征当作训练暴露。
        return self.effect(self.static_cards) + self.card.weight * torch.cat(
            (self.seen, self.seen.new_zeros(1)))[:, None]

    def decay_parameters(self) -> tuple[list, list]:
        """(衰减的参数, 不衰减的参数)：卡牌身份嵌入和原型嵌入两张表不衰减（它们的初值本来就小，衰减只会把没训过的行
        一点点抹掉，没有好处），其余参数衰减。"""
        free = {id(parameter) for parameter in (self.card.weight, self.deck.weight)}
        parameters = list(self.parameters())
        return [parameter for parameter in parameters if id(parameter) not in free], \
            [parameter for parameter in parameters if id(parameter) in free]

    def forward(self, card: torch.Tensor, card2: torch.Tensor, deck: torch.Tensor, num: torch.Tensor, kind: torch.Tensor,
                valid: torch.Tensor, a_card: torch.Tensor, a_card2: torch.Tensor, a_num: torch.Tensor, a_valid: torch.Tensor,
                is_action: torch.Tensor, deck_num: torch.Tensor, deck_valid: torch.Tensor,
                loss_logits: dict | None = None, card_mask_seed=None, card_mask_rate=0.0):
        # 激活前的分数只交给本次损失计算，不能缓存计算图或改变推理、导出的输出元组。
        shared = self.effect(self.static_cards) if self.mechanics else None

        def encode(ids):
            index = torch.where(ids < 0, torch.full_like(ids, self.vocab), ids)
            identity = self.card(index)
            if shared is None:
                return identity
            keep = torch.cat((self.seen, self.seen.new_zeros(1)))[index]
            if self.training and card_mask_seed is not None:
                # 对局种子和卡 ID 决定遮蔽，跨批次、两座、状态行与动作行一致。
                key = (index * 1000003 + card_mask_seed[:, None]) % 2147483647
                key = ((key ^ (key >> 16)) * 48271) % 2147483647
                keep = keep * (key >= card_mask_rate * 2147483647)
            return shared[index] + identity * keep.unsqueeze(-1)

        x = encode(card) + encode(card2)
        no_deck = torch.full_like(deck, self.deck.num_embeddings - 1)
        x = x + self.deck(torch.where(deck < 0, no_deck, deck)) + self.kind(kind) + self.num(squashed(num))
        # 卡组画像：我的卡组行（第 9 行）拿我的那份（deck_num 0），候选 8 行（第 10 到 17 行）拿各自的画像（deck_num 1–8）；
        # 无效的份（deck_valid 为 0，空出来的候选行）不添乱。
        profiles = self.profile(squashed(deck_num))
        delta = torch.cat([profiles.new_zeros(profiles.shape[0], OWN_DECK_ROW, self.dim),
                           profiles[:, :1], profiles[:, 1:]], dim=1)
        weight = torch.cat([deck_valid.new_zeros(deck_valid.shape[0], OWN_DECK_ROW),
                            deck_valid[:, :1], deck_valid[:, 1:]], dim=1)
        x = torch.cat([x[:, :FIXED_ROWS] + delta * weight[:, :, None], x[:, FIXED_ROWS:]], dim=1)
        # 主干只过 171 行状态行；动作行不进主干。
        for block in self.blocks:
            x = block(x, valid)
        h = self.norm(x)
        state = h[:, 0]
        out, extra = {}, []                                   # extra：loss_mode 开着时多回的 value_logits
        if "policy" in self.heads:
            # 动作行：同一套嵌入（种类恒为 ACTION_KIND，原型恒是「没有」，补的空行是 0 向量），当指针层的查询。
            actions = encode(a_card) + encode(a_card2)
            actions = actions + self.kind(torch.full_like(a_card, ACTION_KIND)) + self.num(squashed(a_num))
            logits = self.pointer(actions, h, valid).squeeze(-1)                # [批, 512]
            out["logits"] = logits * is_action + (is_action - 1) * 1e9             # 不是动作的位置是 -1e9
        if "value" in self.heads:
            raw = self.value(state)                                        # [批, value_bins]
            if self.value_bins == 1:
                if loss_logits is not None:
                    loss_logits["value_logits"] = raw.squeeze(-1)
                out["value"] = torch.sigmoid(raw).squeeze(-1)              # 旧标量头：与过去的网络逐位一致
            else:
                # 分布头：标量期望 Σ softmax(logits_b)·support_b——对外的输出名字、形状、语义照旧，C# 一行不改。
                # softmax 固定在单精度（损失段在 autocast 外读 logits；这条写法将来加 autocast 也不破）。
                out["value"] = (torch.softmax(raw.float(), dim=1) * self.support).sum(dim=1)
                if self.loss_mode:
                    extra.append(raw)
        for name in ("win_now", "lose_soon"):
            if name in self.heads:
                raw = getattr(self, name)(state).squeeze(-1)
                if loss_logits is not None:
                    loss_logits[name + "_logits"] = raw
                out[name] = torch.sigmoid(raw)
        if "keep" in self.heads:
            out["keep"] = self.keep(h[:, HAND_OFFSET:HAND_OFFSET + HAND_ROWS]).squeeze(-1)
        if "belief" in self.heads:
            cand = self.belief(h[:, CANDIDATE_START:CANDIDATE_START + MAX_CANDIDATES]).squeeze(-1)   # [批, 8]
            mask = deck_valid[:, 1:]                                                # 候选 8 行的有效位
            masked = cand.masked_fill(mask == 0, -1e9)
            if loss_logits is not None:
                loss_logits["belief_logits"] = masked
                loss_logits["belief_mask"] = mask
            out["belief"] = torch.softmax(masked, dim=1) * mask  # 不是候选的是 0
        if "horizon" in self.heads:
            # 按互斥的终局窗口分配概率，较长的获胜窗口包含较短的窗口。
            raw = self.horizon(state)
            if loss_logits is not None:
                loss_logits["horizon_logits"] = raw
            now, loss, near, later = torch.sigmoid(raw).unbind(1)
            loss = (1 - now) * loss
            near = now + (1 - now - loss) * near
            later = near + (1 - near - loss) * later
            out["horizon"] = torch.stack((now, loss, near, later), dim=1)
        if "route" in self.heads:
            out["route"] = self.route(state)
        if "policy" not in self.heads:
            # 没有策略头时动作张量 a_num 和 is_action 不参与计算，导出器会把它们从输入表里去掉；C# 的评估器按名字喂
            # 13 个输入，所以让状态的输出形式上依赖它们：加一个恒为 0 的数（输入表照旧 13 个，数一个不变）。
            tie = 0.0 * (a_num[:, :, :1].sum() + is_action[:, :1].sum())
            for name in ("value", "win_now", "lose_soon"):
                if name in out:
                    out[name] = out[name] + tie
        # unseen 数的是输入里的卡（动作张量的也数），不随头集变。
        out["unseen"] = (self.unseen_count(card, valid) + self.unseen_count(card2, valid)
                         + self.unseen_count(a_card, a_valid) + self.unseen_count(a_card2, a_valid))
        return tuple(out[name] for name in self.output_names) + tuple(extra)

    def unseen_count(self, card: torch.Tensor, valid: torch.Tensor) -> torch.Tensor:
        """输入里有几张卡是训练时没见过的（真行里、序号是词表里的、seen 是 0）。"""
        index = torch.where(card < 0, torch.zeros_like(card), card)
        return ((self.seen[index] == 0) & (card >= 0) & (valid > 0)).sum(dim=1).to(torch.int64)

    def mark_seen(self, cards: torch.Tensor):
        for index in cards.unique().tolist():
            if index >= 0:
                self.seen[index] = 1.0


def export(model: Net, path, card_vocab=None, arch_vocab=None, batch: str = "batch", metadata: dict | None = None) -> None:
    """导出 ONNX：批的大小不定，状态 171 行、动作 512 行、画像 9 份都是固定形状（C# 那边补空）。
    13 个输入照旧；输出是模型当前头集的输出（model.output_names，次序照 OUTPUTS）。
    card_vocab / arch_vocab 给了就写进 metadata_props（键 card_vocab、arch_vocab，换行连接，次序同词表），
    deck_profile_len、route_classes、head_set、outputs 总是写；metadata 是再添的键值（route_centres 等）。
    C# 的评估器建会话时拿这些核对引擎的卡表和原型表。"""
    model = model.cpu().eval()
    feature_info = model.mechanics
    if feature_info:
        # 导出副本只查一次融合后的表，不改训练器持有的权重。
        import copy
        model = copy.deepcopy(model)
        with torch.no_grad():
            model.card.weight.copy_(model.shared_cards())
        model.mechanics = None
    sample = dict(
        card=torch.zeros(1, STATE_ROWS, dtype=torch.int64), card2=torch.zeros(1, STATE_ROWS, dtype=torch.int64),
        deck=torch.zeros(1, STATE_ROWS, dtype=torch.int64), num=torch.zeros(1, STATE_ROWS, model.width),
        kind=torch.zeros(1, STATE_ROWS, dtype=torch.int64), valid=torch.ones(1, STATE_ROWS),
        a_card=torch.zeros(1, ACTION_ROWS, dtype=torch.int64), a_card2=torch.zeros(1, ACTION_ROWS, dtype=torch.int64),
        a_num=torch.zeros(1, ACTION_ROWS, model.width), a_valid=torch.ones(1, ACTION_ROWS),
        is_action=torch.ones(1, ACTION_ROWS),
        deck_num=torch.zeros(1, DECK_SLOTS, model.profiles), deck_valid=torch.ones(1, DECK_SLOTS),
    )
    outputs = list(model.output_names)
    dynamic = {name: {0: batch} for name in INPUTS}
    dynamic.update({name: {0: batch} for name in outputs})
    # torch 2.9 起默认的导出器换成了新的；老一点的 torch（2.2）还不认这个参数。
    legacy = {"dynamo": False} if "dynamo" in inspect.signature(torch.onnx.export).parameters else {}
    # fit 传来的分布头还会返回训练用分数。导出器会自动给额外返回值命名，不能只靠 output_names 截断。
    loss_mode = model.loss_mode
    try:
        model.loss_mode = False
        with torch.no_grad():
            torch.onnx.export(model, tuple(sample[name] for name in INPUTS), str(path), input_names=list(INPUTS),
                              output_names=outputs, dynamic_axes=dynamic, opset_version=17, **legacy)
    finally:
        model.loss_mode = loss_mode
    import onnx   # 元数据这一步用 onnx 库补：训练环境里有；系统 Python 的导出测试本来就需要它。

    exported = onnx.load(str(path))
    if [item.name for item in exported.graph.output] != outputs:
        raise ValueError("ONNX output names differ from the model's inference heads")

    def put(key: str, value: str) -> None:
        prop = exported.metadata_props.add()
        prop.key, prop.value = key, value

    if feature_info:
        for key, value in feature_info.items():
            put("card_features_" + key, value)
    if card_vocab is not None:
        put("card_vocab", "\n".join(card_vocab))
    if arch_vocab is not None:
        put("arch_vocab", "\n".join(arch_vocab))
    put("deck_profile_len", str(model.profiles))
    put("route_classes", str(model.route.out_features))
    put("head_set", head_set_name(model.heads))
    put("outputs", "\n".join(outputs))
    for key, value in (metadata or {}).items():
        put(key, value)
    onnx.save(exported, str(path))
