"""网络：小的实体 Transformer。策略头给每个合法动作打分，价值头报胜率，换牌头给手牌每一行「留 / 不留」。

输入（一批决定，每个决定 Rows 行）：每一行是「哪张卡 + 第二张卡 + 哪个原型 + 哪一种行 + 16 个数」。行不够的地方
补空行（valid 为 0）；候选行没有原型（deck 是 -1）时 valid 也是 0，网络不读那一行。
数先做 sign(x)·log(1+|x|)：关键字的位能到 16384，压缩到 10 上下，小数几乎不变；这一步在模型里面，ONNX 那边也带着，
所以 C# 送进去的是原始的数。

导出的 ONNX（C# 的 NeuralPolicy 按这些名字取）：
  输入  card、card2、deck、kind  int64 [批, Rows]；num  float [批, Rows, 16]；valid、is_action  float [批, Rows]
  输出  logits  float [批, Rows]（不是动作行是 -1e9）；value  float [批]（胜率，0 到 1）；
        keep    float [批, 10]（换牌时手牌每一行留不留的分）；unseen  int64 [批]（输入里训练时没见过的卡有几张）
"""
from __future__ import annotations

import inspect
import math

import torch
from torch import nn

INPUTS = ("card", "card2", "deck", "num", "kind", "valid", "is_action")
OUTPUTS = ("logits", "value", "keep", "unseen")
HAND_OFFSET = 10     # Observation.FixedRows（头部 7 行 + 候选三行）：手牌行从第 10 行起
HAND_ROWS = 10       # Observation.MaxHand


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
    def __init__(self, vocab: int, width: int = 16, dim: int = 64, heads: int = 4, layers: int = 2, kinds: int = 14, decks: int = 1):
        # decks：原型词表大小（候选行的 deck 嵌入）。必须显式给定：它随统计文件变，不吃默值。
        super().__init__()
        self.vocab, self.width, self.dim = vocab, width, dim
        self.card = nn.Embedding(vocab + 1, dim, padding_idx=vocab)   # 序号 vocab 是「没有卡」
        self.deck = nn.Embedding(decks + 1, dim, padding_idx=decks)   # 序号 decks 是「不是候选行」（deck 是 -1 的行）
        self.kind = nn.Embedding(kinds, dim)
        self.num = nn.Linear(width, dim)
        self.blocks = nn.ModuleList(Block(dim, heads) for _ in range(layers))
        self.norm = nn.LayerNorm(dim)
        self.policy = nn.Linear(dim, 1)
        self.value = nn.Sequential(nn.Linear(dim, dim), nn.GELU(), nn.Linear(dim, 1))
        self.keep = nn.Linear(dim, 1)
        self.register_buffer("seen", torch.zeros(vocab, dtype=torch.float32))   # 训练时见过的是 1

    def forward(self, card: torch.Tensor, card2: torch.Tensor, deck: torch.Tensor, num: torch.Tensor, kind: torch.Tensor,
                valid: torch.Tensor, is_action: torch.Tensor):
        none = torch.full_like(card, self.vocab)
        x = self.card(torch.where(card < 0, none, card)) + self.card(torch.where(card2 < 0, none, card2))
        no_deck = torch.full_like(deck, self.deck.num_embeddings - 1)
        x = x + self.deck(torch.where(deck < 0, no_deck, deck)) + self.kind(kind) + self.num(squashed(num))
        for block in self.blocks:
            x = block(x, valid)
        x = self.norm(x)
        logits = self.policy(x).squeeze(-1) * is_action + (is_action - 1) * 1e9
        value = torch.sigmoid(self.value(x[:, 0])).squeeze(-1)
        keep = self.keep(x[:, HAND_OFFSET:HAND_OFFSET + HAND_ROWS]).squeeze(-1)
        unseen = self.unseen_count(card, valid) + self.unseen_count(card2, valid)
        return logits, value, keep, unseen

    def unseen_count(self, card: torch.Tensor, valid: torch.Tensor) -> torch.Tensor:
        """输入里有几张卡是训练时没见过的（真行里、序号是词表里的、seen 是 0）。"""
        index = torch.where(card < 0, torch.zeros_like(card), card)
        return ((self.seen[index] == 0) & (card >= 0) & (valid > 0)).sum(dim=1).to(torch.int64)

    def mark_seen(self, cards: torch.Tensor):
        for index in cards.unique().tolist():
            if index >= 0:
                self.seen[index] = 1.0


def export(model: Net, path, rows: int, batch: str = "batch") -> None:
    """导出 ONNX：批的大小不定，行的数目固定（C# 那边补到 Rows）。"""
    model = model.cpu().eval()
    sample = dict(
        card=torch.zeros(1, rows, dtype=torch.int64), card2=torch.zeros(1, rows, dtype=torch.int64),
        deck=torch.zeros(1, rows, dtype=torch.int64), num=torch.zeros(1, rows, model.width),
        kind=torch.zeros(1, rows, dtype=torch.int64), valid=torch.ones(1, rows), is_action=torch.ones(1, rows),
    )
    dynamic = {name: {0: batch} for name in INPUTS}
    dynamic.update({name: {0: batch} for name in ("logits", "value", "keep", "unseen")})
    # torch 2.9 起默认的导出器换成了新的；老一点的 torch（2.2）还不认这个参数。
    legacy = {"dynamo": False} if "dynamo" in inspect.signature(torch.onnx.export).parameters else {}
    with torch.no_grad():
        torch.onnx.export(model, tuple(sample[name] for name in INPUTS), str(path), input_names=list(INPUTS), output_names=list(OUTPUTS),
                          dynamic_axes=dynamic, opset_version=17, **legacy)
