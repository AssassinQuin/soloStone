"""注册训练、评估和导出命令。"""
from __future__ import annotations

from . import vc_runtime  # noqa: F401   必须在 torch 之前：见那个文件的说明

import argparse
import importlib.util
import json
import sys
import time
from collections import Counter, defaultdict
from pathlib import Path

import numpy as np
import torch

from .. import arena
from .fitting import fit
from . import batches as B
from . import corpus as datasets
from . import reporting, selection
from . import model as M
from . import samples as S
from . import winloss
from .batches import HOLDOUT_FRACTION, holdout_mask, iterate, predict, split_rule, targets, usable
from .checkpoints import load_model, read_checkpoint, save_model
from .evaluation import (FixedWinRate, _num, acceptance, agreement_rows, card_names, damage_controls, evaluate_models,
                         line_stats, owner_sources, print_evaluation, seat_games)
from .heads import HEAD_SETS, ALL_HEADS, OUTPUTS, head_set_name
from .model import INPUTS, Net, export

# ---- 命令 -----------------------------------------------------------------------------------

def evaluate(args) -> int:
    """评估表：留出的种子（切分规则从检查点读，几个模型不一致就报错）、几个模型并排。"""
    device = torch.device(args.device)
    paths = [Path(path) for path in args.models]
    checkpoints = [read_checkpoint(path) for path in paths]
    rules = {(c["split"].get("rule", "mod"), c["split"]["mod"], c["split"]["below"]) for c in checkpoints if c.get("split")}
    if len(rules) > 1:
        raise ValueError(f"the checkpoints were fitted on different holdout splits: {sorted(rules)}; the table would compare different decisions")
    rule, mod, below = rules.pop() if rules else ("hash", *split_rule(HOLDOUT_FRACTION))
    corpus = datasets.verify(args.corpus) if getattr(args, "corpus", None) else None
    if corpus:
        for path, checkpoint in zip(paths, checkpoints):
            if checkpoint.get("split") or corpus.partition_file is not None:
                corpus.check_parent(checkpoint, use=f"evaluation checkpoint {path}")
        if args.seats or (rule, mod, below) != ("hash", corpus.mod, corpus.below):
            raise ValueError("evaluate must use the locked seats and checkpoint split")
        s = corpus.load()
    else:
        if any((c.get("split") or {}).get("partition") for c in checkpoints):
            raise ValueError("a checkpoint with a deck partition requires evaluate --corpus; raw samples cannot exclude blind families")
        s = S.load(S.files_in(Path(args.samples)), seats=[int(x) for x in args.seats] if args.seats else None)
    kinds = s.row_kinds()
    strict = getattr(args, "strict_admission", False) or any(
        ((c.get("fit") or {}).get("admission") or {}).get("mode") == "strict" for c in checkpoints)
    if corpus and strict and not corpus.strict:
        raise ValueError("strict evaluation requires a strict corpus")
    if corpus:
        _, idx, _, admitted, admission, split = corpus.divide(s)
        hold_game, blind_game = split == datasets.VALIDATION, split == datasets.BLIND
    else:
        hold_game, blind_game = holdout_mask(s.seed, mod, below, rule=rule), np.zeros(s.games, dtype=bool)
        _, idx, admitted, admission = B.sample_partition(s, hold_game, strict=strict)
    train_game = ~hold_game & ~blind_game & admitted
    held_game = hold_game & admitted
    if admission is not None and not len(idx):
        raise ValueError(f"strict admission left no held-out decisions: {json.dumps(admission)}")
    routes = next((S.Routes.from_json(c["route"], s.vocab) for c in checkpoints if c.get("route")), None)
    t = targets(s, routes, horizon=any("horizon" in c.get("trained", []) for c in checkpoints))
    names = card_names(args.names)
    base = FixedWinRate(s, np.flatnonzero(train_game))(s, idx)
    controls = damage_controls(s, kinds, idx)
    labels, seen_labels = [], {}
    for path in paths:
        label = seen_labels.get(path.stem, 0)
        seen_labels[path.stem] = label + 1
        labels.append(path.stem if label == 0 else f"{path.stem}~{label}")
    models = [{"label": label, "head_set": c.get("head_set", "?"), "model": load_model(path, device, card_ids=s.vocab, arch_names=s.arch_names)}
              for label, path, c in zip(labels, paths, checkpoints)]
    result = evaluate_models(s, kinds, idx, t, base, controls, models, device, routes, names)
    if corpus:
        result["corpus_sha256"] = corpus.digest
    held_records = np.flatnonzero(held_game)
    if admission is not None:
        result["admission"] = admission
        print(f"admission: {json.dumps(admission)}", flush=True)
    result["held out"] = {"seeds": int(len(np.unique(s.seed[held_records]))), "records": int(len(held_records)),
                          "decisions": int(len(idx)), "train seeds": int(len(np.unique(s.seed[train_game]))),
                          "train records": int(train_game.sum())}
    result["split"] = {"mod": mod, "below": below, "rule": rule, "from checkpoints": any(c.get("split") for c in checkpoints)}
    if corpus and corpus.partition_file:
        result["split"].update(**corpus.split_identity(), blind=int((blind_game & admitted).sum()))
    fits = np.zeros(s.decisions, dtype=bool)
    fits[idx] = True
    result["dropped"] = {"over 512 actions": int((held_game[s.game] & ~fits & (s.action_lengths() > B.ACTION_ROWS)).sum()),
                         "over 171 rows": int((held_game[s.game] & (s.lengths() > B.STATE_ROWS)).sum())}
    result["line"] = {f"seat {seat}": line_stats(s, np.intersect1d(held_records, seat_games(s, int(seat))), int(seat)) for seat in np.unique(s.seat)}
    result["acceptance"] = acceptance(result)
    result["samples"] = s.tag
    print_evaluation(result)
    # 负责人真实对局的文件（tag 带 owner-replay，ReplaySamples 转出来的）单独一行吻合率：模型的镜子是负责人，
    # 不是模拟器里的老师。没有这样的文件就不出这一行。
    owners = owner_sources(s.tag)
    if owners:
        owner_idx = idx[np.isin(s.source[s.game[idx]], owners)]
        if len(owner_idx):
            agreed = {label: agreement_rows(predict(entry["model"], s, kinds, owner_idx, device, t=t)["logits"], s, owner_idx, s.label[owner_idx] >= 0)
                      for label, entry in zip(labels, models) if "logits" in entry["model"].output_names}
            result["owner agreement"] = agreed
            for label, row in agreed.items():
                print(f"负责人吻合率 {label} {_num(row['agreement'], 3)}（{row['decisions']} 个决定）")
    out = Path(args.out) if args.out else paths[0].with_suffix(".table.json")
    out.parent.mkdir(parents=True, exist_ok=True)
    result["coverage"] = reporting.coverage(s, t, idx)
    print("coverage: " + json.dumps(result["coverage"]))
    result = reporting.json_metrics(result)
    out.write_text(json.dumps(result, ensure_ascii=False, allow_nan=False, indent=1), encoding="utf-8")
    print(f"table written to {out}")
    print("RESULT " + json.dumps(result, ensure_ascii=False))
    return 0

# ---- fit ------------------------------------------------------------------------------------

def freeze(args) -> int:
    report = datasets.freeze(args.out, args.samples, args.seats, args.holdout_frac, args.strict_admission,
                             partition=getattr(args, "partition", None))
    print(json.dumps(report, indent=2))
    return 0


# ---- export ---------------------------------------------------------------------------------

def export_aligned(args) -> int:
    """export 命令：把检查点对齐到给定的卡牌词表和原型词表（引擎现在的），写给模拟器用的三个文件。训练照旧在样本自己的
    词表上（状态行是按它编码的）；引擎的词表换了（皮肤英雄、皮肤技能、硬币这些别名并成了一张卡，又添了新卡）以后，模拟器
    装不下按样本词表导出的 ONNX（NeuralPolicy.Session 核对元数据里的词表），所以要按卡牌 ID 再对齐一遍（load_model）：
    两边都有的行是训过的那些，一位不差；词表里新来的行是网络自己的初值、seen 是 0；检查点有而词表没有的行丢掉，只数个数。
    原型按名字同理。路线聚类和类数按卡牌 ID 原样带着：词表里没有聚类点名叫的卡也不碍事（那一列的特征恒是 0，读作没见过），
    只在账里点出来。
    写 <out>.onnx（和 fit 导出的是同一张图；元数据 card_vocab / arch_vocab 就是这两个文件的内容）、<out>.pt（对齐后的检查点：
    parity、evaluate、下一轮的 --init 直接读）、<out>.json（对账：带过来多少、新来多少、丢掉多少，新来的和丢掉的 ID 都列出来）。
    这个 Python 里没有 onnx 时后两个照写、回 2：ONNX 要用训练的虚拟环境导。"""
    device = torch.device(args.device)
    cards, archs = read_vocab(args.card_vocab), read_vocab(args.arch_vocab)
    for what, names in (("card vocabulary", cards), ("archetype vocabulary", archs)):
        repeated = sorted(name for name, count in Counter(names).items() if count > 1)
        if repeated:
            raise ValueError(f"{what} names {', '.join(repeated)} twice; every line is one row of the model at the engine's index")
    if not cards:
        raise ValueError(f"{args.card_vocab}: the card vocabulary is empty")
    source = Path(args.model)
    saved = read_checkpoint(source)
    if saved.get("arch_names") is None:
        raise ValueError(f"{source}: the checkpoint names no archetypes; its deck table cannot be aligned by name")
    torch.manual_seed(args.seed)          # 新来的行是网络的初值：种子定了，同一份检查点、同一份词表导出的一模一样
    model = load_model(source, device, card_ids=cards, arch_names=archs)
    old_cards, old_archs, new_cards = set(saved["card_ids"]), set(saved["arch_names"]), set(cards)
    fresh = [card for card in cards if card not in old_cards]
    fresh_arch = [name for name in archs if name not in old_archs]
    route = saved.get("route")
    feature = sorted({card for deck in route["decks"].values() for card in deck["cards"]}) if route else []
    account = {
        "source": str(source), "seed": args.seed,
        "cards": {"total": len(cards), "carried": len(cards) - len(fresh), "fresh": len(fresh), "dropped": len(model.carried),
                  "fresh ids": fresh, "dropped ids": list(model.carried)},
        "archetypes": {"total": len(archs), "carried": len(archs) - len(fresh_arch), "fresh": len(fresh_arch),
                       "dropped": len(model.carried_arch), "fresh names": fresh_arch, "dropped names": list(model.carried_arch)},
        "route": {"classes": route["classes"] if route else 0, "feature cards": len(feature),
                  "feature cards missing": [card for card in feature if card not in new_cards]}}
    out = Path(args.out)
    out.parent.mkdir(parents=True, exist_ok=True)
    exported = None
    if importlib.util.find_spec("onnx") is None:
        print(f"onnx is not installed in this Python: {out.with_suffix('.onnx')} was not written (the aligned checkpoint and its account"
              f" were); export it with the training venv", flush=True)
    else:
        export(model, out.with_suffix(".onnx"), card_vocab=cards, arch_vocab=archs,
               metadata={"route_centres": json.dumps(route, ensure_ascii=False)} if route else None)
        exported = str(out.with_suffix(".onnx"))
    save_model(model, out.with_suffix(".pt"), cards, archs, **{key: saved[key] for key in ("split", "route", "weights", "fit") if key in saved},
               export=account)
    summary = {"model": str(out), "source": str(source), "onnx": exported, "checkpoint": str(out.with_suffix(".pt")),
               "card vocab": str(args.card_vocab), "arch vocab": str(args.arch_vocab), **account,
               "head_set": head_set_name(model.heads), "outputs": list(model.output_names)}
    summary = reporting.json_metrics(summary)
    out.with_suffix(".json").write_text(json.dumps(summary, ensure_ascii=False, allow_nan=False, indent=1), encoding="utf-8")
    missing = len(account["route"]["feature cards missing"])
    print(f"export: {len(cards):,} cards ({account['cards']['carried']:,} carried, {len(fresh)} fresh, {len(model.carried)} dropped);"
          f" {len(archs)} archetypes ({account['archetypes']['carried']} carried, {len(fresh_arch)} fresh, {len(model.carried_arch)} dropped);"
          f" route {account['route']['classes']} classes on {len(feature)} feature cards ({missing} not in this vocabulary);"
          f" heads {summary['head_set']}; wrote {exported or 'no .onnx (onnx missing)'}, {out.with_suffix('.pt')} and {out.with_suffix('.json')}",
          flush=True)
    print("RESULT " + json.dumps(summary, ensure_ascii=False))
    return 0 if exported else 2

# ---- parity ---------------------------------------------------------------------------------

DUMP_OUTPUTS = ("logits", "value", "win_now", "lose_soon", "keep", "belief", "route", "horizon")


def dump_batch(record: dict) -> dict:
    """模拟器 --dump-model 写的一行（C# 的键名：Card、Card2、Deck、Num、Hand、Mine、Theirs、Counts 是状态行，
    ActionCard、ActionCard2、ActionNum 是动作张量，DeckProfiles、DeckValid 是卡组画像）摆成网络的 13 个输入
    （状态行补到 171、动作行补到 512）。补的空行照模拟器的摆法：没有卡是 -1、种类 0；候选行没有原型时 valid 也是 0。"""
    hand, mine, theirs, counts = (record[key] for key in ("Hand", "Mine", "Theirs", "Counts"))
    actions = len(record["ActionCard"])
    n = S.FIXED_ROWS + S.ACTIVATION_ROWS + hand + mine + theirs + counts
    if min(hand, mine, theirs, counts) < 0 or n > B.STATE_ROWS or actions > B.ACTION_ROWS:
        raise ValueError("dump exceeds state or action bounds")
    for key, size in (("Card", n), ("Card2", n), ("Deck", n), ("ActionCard2", actions)):
        if np.shape(record.get(key)) != (size,):
            raise ValueError(f"dump expects {size} entries in {key}")
    card, card2 = np.full((1, B.STATE_ROWS), -1, dtype=np.int64), np.full((1, B.STATE_ROWS), -1, dtype=np.int64)
    deck = np.full((1, B.STATE_ROWS), -1, dtype=np.int64)
    num = np.zeros((1, B.STATE_ROWS, S.WIDTH), dtype=np.float32)
    kind = np.zeros((1, B.STATE_ROWS), dtype=np.int64)
    valid = np.zeros((1, B.STATE_ROWS), dtype=np.float32)
    a_card, a_card2 = np.full((1, B.ACTION_ROWS), -1, dtype=np.int64), np.full((1, B.ACTION_ROWS), -1, dtype=np.int64)
    a_num = np.zeros((1, B.ACTION_ROWS, S.WIDTH), dtype=np.float32)
    a_valid, action = np.zeros((1, B.ACTION_ROWS), dtype=np.float32), np.zeros((1, B.ACTION_ROWS), dtype=np.float32)
    card[0, :n], card2[0, :n], deck[0, :n] = record["Card"], record["Card2"], record["Deck"]
    num[0, :n] = np.array(record["Num"], dtype=np.float32).reshape(n, S.WIDTH)
    kind[0, :n] = S.row_kinds(np.arange(n), hand, mine, theirs, counts)
    valid[0, :n] = 1
    valid[0, :n][(kind[0, :n] == S.CANDIDATE_KIND) & (deck[0, :n] < 0)] = 0
    if actions:
        a_card[0, :actions], a_card2[0, :actions] = record["ActionCard"], record["ActionCard2"]
        a_num[0, :actions] = np.array(record["ActionNum"], dtype=np.float32).reshape(actions, S.WIDTH)
        a_valid[0, :actions] = 1
        action[0, :actions] = 1
    # 缺失画像不能推断为全零，否则无法证明两端输入相同。
    if "DeckProfiles" not in record or "DeckValid" not in record:
        raise ValueError("dump requires DeckProfiles and DeckValid")
    deck_num = np.array(record["DeckProfiles"], dtype=np.float32).reshape(1, 9, S.PROFILE_LEN)
    deck_valid = np.array(record["DeckValid"], dtype=np.float32).reshape(1, 9)
    return dict(card=card, card2=card2, deck=deck, num=num, kind=kind, valid=valid, a_card=a_card, a_card2=a_card2,
                a_num=a_num, a_valid=a_valid, is_action=action, deck_num=deck_num, deck_valid=deck_valid)


def parity(args) -> int:
    """随机批固定种子 0，裸样本取前 --limit 个可用决定，清单模式从准入的训练和验证决定中等距抽取。
    给了 --dump 再和模拟器里 ONNX Runtime 算出来的逐个决定、逐个输出比（dump 的值四舍五入到 6 位小数）。
    模型按 ONNX 元数据里的词表对齐装载，两边吃的是同一套卡牌序号；比的是 ONNX 实际导出的那些输出。
    过线是逐输出的最大偏差 < --tol（缺省 1e-4；ort_pack.py 的 fp16 旁挂对 fp32 用 2e-2）。"""
    import onnxruntime

    if not np.isfinite(args.tol) or args.tol <= 0 or args.limit <= 0:
        raise ValueError("parity requires a positive limit and a finite positive tolerance")
    if args.corpus and args.seats:
        raise ValueError("the corpus already fixes the seats")
    device = torch.device(args.device)
    torch.backends.cuda.matmul.allow_tf32 = False            # 对拍按严格的单精度比：TF32 只是 fit 的开关
    torch.set_float32_matmul_precision("highest")
    given = Path(args.model)
    model_path = given.with_suffix("") if given.suffix == ".pt" else given      # 给前缀或 <前缀>.pt 都行
    torch_path = model_path.with_suffix(".pt")
    if model_path.name.endswith(".fp16.onnx"):      # fp16 旁挂文件（ort_pack.py 造的）没有自己的 .pt：torch 参考是同前缀去掉 .fp16 的检查点
        torch_path = model_path.with_name(model_path.name.removesuffix(".fp16.onnx") + ".pt")
    session = onnxruntime.InferenceSession(str(model_path.with_suffix(".onnx")), providers=["CPUExecutionProvider"])
    meta = session.get_modelmeta().custom_metadata_map
    names = meta["outputs"].split("\n") if meta.get("outputs") else list(OUTPUTS)
    card_ids = meta["card_vocab"].split("\n") if meta.get("card_vocab") else None
    arch_names = meta["arch_vocab"].split("\n") if meta.get("arch_vocab") else None
    model = load_model(torch_path, device, card_ids=card_ids, arch_names=arch_names)
    if list(model.output_names) != names:
        raise ValueError(f"{model_path.with_suffix('.onnx')}: its metadata lists outputs {names}, the checkpoint's heads give {list(model.output_names)}")
    worst = defaultdict(float)

    batches = real = files = 0

    def torch_outputs(arrays):
        with torch.no_grad():
            values = model(**{key: torch.from_numpy(value).to(device) for key, value in arrays.items()})
        return {name: value.cpu().numpy() for name, value in zip(names, values, strict=True)}

    def compare(key, mine, theirs):
        mine, theirs = np.asarray(mine, dtype=np.float64), np.asarray(theirs, dtype=np.float64)
        if mine.shape != theirs.shape:
            raise ValueError(f"{key}: shape mismatch {mine.shape} vs {theirs.shape}")
        gap = float(np.abs(mine - theirs).max(initial=0))
        if not np.isfinite(gap):
            raise ValueError(f"{key}: non-finite output")
        worst[key] = max(worst[key], gap)

    def against_onnx(arrays: dict, what: str) -> None:
        nonlocal batches
        values = torch_outputs(arrays)
        batches += 1
        for name, theirs in zip(names, session.run(names, arrays), strict=True):
            mine = values[name]
            if name == "unseen":
                if mine.shape != theirs.shape:
                    raise ValueError("unseen: shape mismatch")
                worst[f"{what}: unseen onnx against torch (decisions that differ)"] += int((mine != theirs).sum())
            else:
                compare(f"{what}: {name} onnx against torch", mine, theirs)

    rng = np.random.default_rng(0)
    against_onnx(bench_feeds(rng, 4, len(card_ids) if card_ids else model.vocab, len(arch_names) if arch_names else model.deck.num_embeddings - 1),
                 "random batch")
    if args.samples or args.corpus:
        if args.corpus:
            corpus = datasets.verify(args.corpus)
            corpus.check_parent(read_checkpoint(torch_path), use="parity checkpoint")
            s = corpus.load()
            train, test, *_ = corpus.divide(s)
            idx = np.sort(np.concatenate((train, test)))
            if len(idx) > args.limit:
                idx = idx[np.linspace(0, len(idx) - 1, args.limit, dtype=np.int64)]
        else:
            s = S.load(S.files_in(Path(args.samples)), seats=[int(x) for x in args.seats] if args.seats else None)
            idx = usable(s)[:args.limit]
        real = len(idx)
        if not real:
            raise ValueError("parity: no usable decisions")
        files = len(np.unique(s.source[s.game[idx]]))
        if card_ids is not None and list(card_ids) != list(s.vocab):
            same = min(len(card_ids), len(s.vocab))
            first = next((k for k in range(same) if card_ids[k] != s.vocab[k]), same)
            theirs = s.vocab[first] if first < len(s.vocab) else "（样本词表到此为止）"
            mine = card_ids[first] if first < len(card_ids) else "（模型词表到此为止）"
            raise ValueError(
                f"{model_path.with_suffix('.onnx')}: its vocabulary ({len(card_ids)} cards) differs from the samples' "
                f"({len(s.vocab)}), first at index {first} ({theirs} against {mine}); the samples' batch numbers are "
                f"indices of the samples' own vocabulary, so this comparison is meaningless. An engine-aligned model "
                f"(tools/train_league.py export) takes parity --dump: the simulator feeds the engine's encoding.")
        for part in iterate(s, s.row_kinds(), idx, 64, "cpu", trim=False):      # ONNX 是满形状：171 行、512 个动作
            against_onnx({key: value.numpy() for key, value in part.tensors.items()}, "real batch")
    records = 0
    if args.dump:
        for line in Path(args.dump).read_text(encoding="utf-8").splitlines():
            if not line.lstrip().startswith("{"):
                continue
            record = json.loads(line)
            arrays = dump_batch(record)
            for name, value in torch_outputs(arrays).items():
                if name == "unseen":
                    continue
                if name not in record:
                    raise ValueError(f"dump decision {records + 1}: missing {name}")
                expected = value[0, :len(record["ActionCard"])] if name == "logits" else value[0]
                compare(f"{name} torch against the simulator", expected, record[name])
            records += 1
        if not records:
            raise ValueError("parity: dump contains no decisions")
    differences = {key: value for key, value in worst.items() if "unseen" not in key}
    mismatches = sum(value for key, value in worst.items() if "unseen" in key)
    ok = max(differences.values(), default=0.0) < args.tol and mismatches == 0
    print("parity: " + "; ".join(f"{key} {value:.2e}" if "unseen" not in key else f"{key} {int(value)}" for key, value in worst.items())
          + f"; dump decisions {records}; {'ok' if ok else 'FAILED'}")
    result = json.dumps({"model": str(model_path), "outputs": names, "dump decisions": records, "real decisions": real,
                         "real files": files, "onnx batches": batches, "worst differences": dict(worst), "ok": ok}, allow_nan=False)
    if args.out:
        with args.out.open("x", encoding="utf-8") as stream:
            stream.write(result + "\n")
    print("RESULT " + result)
    return 0 if ok else 1

# ---- bench ----------------------------------------------------------------------------------

def read_vocab(path: str) -> list[str]:
    """词表文件：一行一个 ID（fixture.py 的 --card-vocab / --arch-vocab 同一款：去空白，跳过空行）。"""
    return [line.strip() for line in Path(path).read_text(encoding="utf-8").splitlines() if line.strip()]


def sizes_arg(text: str) -> list[str]:
    """--sizes：逗号隔开的规模名，必须是 SIZES 的键。"""
    names = [x.strip().upper() for x in text.split(",") if x.strip()]
    unknown = [x for x in names if x not in M.SIZES]
    if unknown:
        raise argparse.ArgumentTypeError(f"unknown size {', '.join(unknown)}: SIZES holds {', '.join(sorted(M.SIZES))}")
    return names


def int_list(text: str) -> list[int]:
    """--batch：逗号隔开的整数。"""
    out = [int(x) for x in text.split(",") if x.strip()]
    if not out:
        raise argparse.ArgumentTypeError("no batch size given")
    return out


def weights(text: str) -> dict:
    """--weights：头名=权重，逗号隔开，例如 route=0,belief=0.5。没给的头用 DEFAULT_WEIGHTS。"""
    out = {}
    for item in text.split(","):
        if item.strip():
            head, weight = item.split("=")
            if head.strip() not in ALL_HEADS:
                raise argparse.ArgumentTypeError(f"unknown head {head.strip()!r}: the heads are {', '.join(ALL_HEADS)}")
            out[head.strip()] = float(weight)
    return out


def heads_arg(text: str) -> tuple:
    try:
        return M.head_set_arg(text)
    except ValueError as error:
        raise argparse.ArgumentTypeError(str(error)) from None


def bench_feeds(rng: np.random.Generator, batch: int, vocab: int, decks: int) -> dict:
    """满形状的随机输入（状态 171 行、动作 512 行全部有效）：量的是最坏形状的一次推理，不是真实局面的行数。"""
    card = rng.integers(-1, vocab, (batch, B.STATE_ROWS))
    card2 = rng.integers(-1, vocab, (batch, B.STATE_ROWS))
    deck = rng.integers(-1, max(1, decks), (batch, B.STATE_ROWS))
    num = rng.standard_normal((batch, B.STATE_ROWS, S.WIDTH)).astype(np.float32)
    kind = rng.integers(0, S.KINDS, (batch, B.STATE_ROWS))
    a_card = rng.integers(-1, vocab, (batch, B.ACTION_ROWS))
    a_card2 = rng.integers(-1, vocab, (batch, B.ACTION_ROWS))
    a_num = rng.standard_normal((batch, B.ACTION_ROWS, S.WIDTH)).astype(np.float32)
    deck_num = rng.standard_normal((batch, 9, S.PROFILE_LEN)).astype(np.float32)
    valid = np.ones((batch, B.STATE_ROWS), dtype=np.float32)
    a_valid = np.ones((batch, B.ACTION_ROWS), dtype=np.float32)
    is_action = np.ones((batch, B.ACTION_ROWS), dtype=np.float32)
    deck_valid = np.ones((batch, 9), dtype=np.float32)
    return dict(zip(INPUTS, (card.astype(np.int64), card2.astype(np.int64), deck.astype(np.int64), num,
                             kind.astype(np.int64), valid, a_card.astype(np.int64), a_card2.astype(np.int64),
                             a_num, a_valid, is_action, deck_num, deck_valid)))


def time_session(session, feeds: dict, runs: int) -> tuple[float, float]:
    """预热 10 次后量 runs 次 session.run（全部输出一次拿）：返回（中位、均值），秒。"""
    for _ in range(10):
        session.run(None, feeds)
    times = []
    for _ in range(runs):
        at = time.perf_counter()
        session.run(None, feeds)
        times.append(time.perf_counter() - at)
    return float(np.median(times)), float(np.mean(times))


def bench(args) -> int:
    """三个规模的时延基准（不读样本文件）：每档一个未训练的 v2 模型（torch.manual_seed(0)），export 出带词表元数据的
    ONNX，onnxruntime 单线程（IntraOpNumThreads=1，和调研口径一致）量一次推理：单条（批 1）和批 32 / 64 的平均
    每条，预热 10 次、量 --runs 次取中位和均值。每档一行，最后 RESULT 一行 JSON。"""
    import onnxruntime

    card_ids = read_vocab(args.card_vocab)
    arch_names = read_vocab(args.arch_vocab)
    out = Path(args.out)
    out.mkdir(parents=True, exist_ok=True)
    device = torch.device(args.device)
    rng = np.random.default_rng(0)
    results = {}
    for size in args.sizes:
        dim, layers, heads = M.SIZES[size]
        torch.manual_seed(0)
        model = Net(len(card_ids), dim=dim, heads=heads, layers=layers, decks=max(1, len(arch_names))).to(device)
        path = out / f"{size}.onnx"
        export(model, path, card_vocab=card_ids, arch_vocab=arch_names)
        options = onnxruntime.SessionOptions()
        options.intra_op_num_threads = 1
        session = onnxruntime.InferenceSession(str(path), sess_options=options, providers=["CPUExecutionProvider"])
        single = time_session(session, bench_feeds(rng, 1, len(card_ids), len(arch_names)), args.runs)
        leaves = {b: time_session(session, bench_feeds(rng, b, len(card_ids), len(arch_names)), args.runs) for b in args.batch}
        parameters = sum(p.numel() for p in model.parameters())
        results[size] = {"parameters": parameters,
                         "single ms": round(single[0] * 1e3, 3), "single mean ms": round(single[1] * 1e3, 3),
                         **{f"batch {b} ms/leaf": round(leaves[b][0] * 1e3 / b, 4) for b in args.batch},
                         **{f"batch {b} mean ms/leaf": round(leaves[b][1] * 1e3 / b, 4) for b in args.batch}}
        line = f"{size}: {parameters:,} parameters; single {single[0] * 1e3:.2f} ms (mean {single[1] * 1e3:.2f} ms)"
        for b in args.batch:
            line += f"; batch {b}: {leaves[b][0] * 1e3 / b:.3f} ms/leaf (mean {leaves[b][1] * 1e3 / b:.3f} ms)"
        print(line, flush=True)
    print("RESULT " + json.dumps({"sizes": results, "batches": args.batch, "runs": args.runs}))
    return 0

# ---- 命令行 ---------------------------------------------------------------------------------

def train_round(args, parser) -> int:
    """一轮只用一份严格清单，保留失败阶段的文件，禁止覆盖旧实验。"""
    directory = args.out
    directory.mkdir(parents=True, exist_ok=False)
    corpus = directory / "corpus.json"
    prefix = directory / "model"
    print(f"[1/4] freeze {corpus}", flush=True)
    report = datasets.freeze(corpus, args.samples, args.seats, args.holdout_frac, True,
                             partition=getattr(args, "partition", None))
    print(json.dumps(report, indent=2))
    print(f"[2/4] fit {prefix}", flush=True)
    options = argparse.Namespace(**vars(args))
    options.out, options.corpus = str(prefix), corpus
    result = fit(options)
    if result:
        return result
    print("[3/4] evaluate", flush=True)
    evaluation = parser.parse_args(["evaluate", "--corpus", str(corpus), "--models", str(prefix.with_suffix(".pt")),
                                    "--out", str(directory / "evaluation.json"), "--device", args.device])
    result = evaluate(evaluation)
    if result:
        return result
    print("[4/4] parity", flush=True)
    check = parser.parse_args(["parity", "--model", str(prefix), "--corpus", str(corpus), "--out", str(directory / "parity.json")])
    return parity(check)


def fit_options(run, device):
    run.add_argument("--heads", type=heads_arg, default=HEAD_SETS["v2"], help="value (V), v1 (value, policy, keep), v2 (seven), plan (value, policy, belief, horizon), or head names joined by '+'")
    run.add_argument("--weights", type=weights, default={}, help="head weights, e.g. route=0,belief=0.5; a head with weight 0 is not trained or exported")
    run.add_argument("--unimplemented-weight", type=float, default=1.0,
                     help="weight for decisions whose action rows carry an unimplemented card (implemented-dump.tsv);"
                          " 1 keeps every decision, which is the default")
    run.add_argument("--implemented-dump", default=None, help="the implemented-census TSV; default the one defshape.py names")
    run.add_argument("--criticality-weight", type=float, default=0.0,
                     help="weight decisions by how decided their root visits are: w = 1 + alpha*(1 - normalised entropy"
                          " of the visits), renormalised to mean 1 over all decisions; 0 (default) leaves every weight"
                          " alone; multiplies --unimplemented-weight when both are on")
    run.add_argument("--waste-manifest", default=None,
                     help="mana_waste.py's manifest (solostone-mana-waste/1): every game whose wasted mana exceeds"
                          " the manifest's threshold gets each of its decisions' weight multiplied by --waste-factor;"
                          " files the manifest does not name are untouched, which is also the default")
    run.add_argument("--waste-factor", type=float, default=0.25,
                     help="weight for the waste manifest's flagged games (default 0.25); multiplies"
                          " --unimplemented-weight and --criticality-weight when they are on")
    run.add_argument("--epochs", type=int, default=40, help="epoch cap (default 40)")
    run.add_argument("--also", default="", choices=tuple(selection.METRICS), help="also write a second checkpoint set selected by another metric (suffix -<metric>); e.g. --also pooled keeps the value-calibrated pick next to the visits pick")
    run.add_argument("--batch", type=int, default=512)
    run.add_argument("--lr", type=float, default=3e-4)
    run.add_argument("--decay", type=float, default=0.01, help="AdamW weight decay; the two embedding tables always get 0")
    run.add_argument("--clip", type=float, default=1.0)
    run.add_argument("--patience", type=int, default=5, help="stop when the held-out selection reading (--select) has not improved for this many epochs")

    run.add_argument("--size", choices=sorted(M.SIZES), default="M")
    run.add_argument("--init", help="continue from this checkpoint (.pt): weights aligned by card ID and archetype name, route centres carried")
    run.add_argument("--seed", type=int, default=1)
    run.add_argument("--device", default=device)
    run.add_argument("--buckets", action=argparse.BooleanOptionalAction, default=False,
                     help="length-bucketed batches (default off: measured worse at two epochs on the shard, held-out Brier 0.209 against 0.2045,"
                          " for 35 s against 50 s an epoch): every 64 batches' decisions are sorted into bands of 8 state rows and of action"
                          " rows by powers of two, mulligan decisions are spread over every batch, the batch order is shuffled")
    run.add_argument("--tf32", action=argparse.BooleanOptionalAction, default=True,
                     help="TF32 for matmuls on CUDA; losses stay fp32; recorded in the checkpoint")
    run.add_argument("--prefetch", action=argparse.BooleanOptionalAction, default=True,
                     help="build the next batches in a background thread while the GPU works")
    run.add_argument("--card-features", action="store_true", help="share static card mechanics across IDs")
    run.add_argument("--card-mask", type=float, default=0., help="per-game probability of masking a card ID residual")
    run.add_argument("--identity-dropout", type=float, default=0.0,
                     help="training-time identity dropout: each decision loses its opponent-candidate identity, and separately its own"
                          " archetype identity, with this probability, so the value head must also read the board (default 0, off);"
                          " inference, scoring and export are unchanged")
    run.add_argument("--value-gamma", type=float, default=4.0, help="旧标量检查点迁移成分布头的 γ；γ 越小迁移探针越容易过线（真实数据上 4.0 探到 0.0395，3.0 理论上限 0.016）")
    run.add_argument("--value-lambda", type=float, default=1.0,
                     help="价值目标的 λ 混合：target = λ·终局两热 + (1−λ)·搜索根值单点（search_value 非 NaN 的决定，"
                          "质量放到根值四舍五入到的支持点上；NaN 的决定照旧纯终局）。1.0（缺省）逐位现状；"
                          "只作用于分布头的交叉熵路")
    run.add_argument("--select", choices=tuple(selection.METRICS),
                     help="defaults to visits for search policy training, pooled Brier otherwise")


def main(argv=None) -> int:
    parser = argparse.ArgumentParser(description="train the league's policy and value network from simulator samples")
    commands = parser.add_subparsers(dest="command", required=True)
    device = "cuda" if torch.cuda.is_available() else "cpu"
    arena.register(commands)
    from . import exposure, gpu_fit, gpu_infer
    from .. import gpu_report
    exposure.register(commands)
    gpu_fit.register(commands)
    gpu_infer.register(commands)
    gpu_report.register(commands)
    source = commands.add_parser("freeze", help="validate and lock sample sources, seats and split")
    source.add_argument("--samples", nargs="+", required=True, type=Path)
    source.add_argument("--out", type=Path, required=True)
    source.add_argument("--seats", nargs="+", type=int, choices=(1, 2), default=[])
    source.add_argument("--holdout-frac", type=float, default=HOLDOUT_FRACTION)
    source.add_argument("--strict-admission", action=argparse.BooleanOptionalAction, default=True)
    source.add_argument("--partition", type=Path,
                        help="deck partition file (solostone-deck-partition/1): families marked validation or blind are held out"
                             " before the seed split; the file's sha256 goes into the lock and the checkpoint")
    source.set_defaults(work=freeze)
    run = commands.add_parser("fit", help="fit a verified corpus, write .pt, .onnx and .json")
    run.add_argument("--corpus", type=Path, required=True)
    run.add_argument("--out", required=True, help="output path prefix")
    fit_options(run, device)
    cycle = commands.add_parser("round", help="strict freeze, fit, held-out evaluation and ONNX parity")
    cycle.add_argument("--samples", nargs="+", required=True, type=Path)
    cycle.add_argument("--seats", nargs="+", type=int, choices=(1, 2), default=[])
    cycle.add_argument("--holdout-frac", type=float, default=HOLDOUT_FRACTION)
    cycle.add_argument("--partition", type=Path,
                       help="deck partition file (solostone-deck-partition/1): families marked validation or blind are held out"
                            " before the seed split; the file's sha256 goes into the lock and the checkpoint")
    cycle.add_argument("--out", type=Path, required=True, help="new run directory")
    fit_options(cycle, device)
    cycle.set_defaults(work=train_round, heads=heads_arg("plan"))
    run.set_defaults(work=fit)
    look = commands.add_parser("evaluate", help="the evaluation table on the held-out seeds, several models side by side")
    look.add_argument("--models", nargs="+", required=True, help="checkpoints (.pt), e.g. V.pt v1.pt v2.pt")
    evaluation_input = look.add_mutually_exclusive_group(required=True)
    evaluation_input.add_argument("--samples")
    evaluation_input.add_argument("--corpus", type=Path)
    look.add_argument("--seats", nargs="*")
    look.add_argument("--strict-admission", action="store_true",
                      help="apply strict admission to the table (also enabled by any strict checkpoint)")
    look.add_argument("--out", help="where to write the table (JSON); default <first model>.table.json")
    look.add_argument("--names", help="cards.zh.json for official card names in the route table (default facts/league/source/cards.zh.json)")
    look.add_argument("--device", default=device)
    look.set_defaults(work=evaluate)
    check = commands.add_parser("parity", help="torch against onnxruntime on a random batch, a real batch and a simulator dump")
    check.add_argument("--model", required=True, help="a fitted prefix: reads <model>.pt and <model>.onnx (an exported prefix works too)")
    check.add_argument("--dump", help="what the simulator's --dump-model wrote")
    source = check.add_mutually_exclusive_group()
    source.add_argument("--samples", help="a directory of sample files: the first --limit usable decisions are checked too")
    source.add_argument("--corpus", type=Path, help="sample up to --limit admitted train and validation decisions across the lock")
    check.add_argument("--out", type=Path, help="write the parity report to JSON")
    check.add_argument("--seats", nargs="*")
    check.add_argument("--limit", type=int, default=2048)
    check.add_argument("--tol", type=float, default=1e-4,
                       help="per-output max deviation that counts as a pass (default keeps the old 1e-4; the fp16 sidecar gate passes 2e-2)")
    check.add_argument("--device", default="cpu")
    check.set_defaults(work=parity)
    hand = commands.add_parser("export", help="align a checkpoint to the engine's current vocabularies by card ID and archetype name;"
                                             " writes .onnx, .pt and .json")
    hand.add_argument("--model", required=True, help="a fitted checkpoint (.pt)")
    hand.add_argument("--card-vocab", required=True, help="the engine's card vocabulary: one card ID a line, in the engine's order")
    hand.add_argument("--arch-vocab", required=True, help="the engine's archetype names: one a line, in its order")
    hand.add_argument("--out", required=True, help="path prefix: <out>.onnx, <out>.pt and <out>.json are written")
    hand.add_argument("--seed", type=int, default=0, help="seed of the fresh rows for ids the checkpoint lacks")
    hand.add_argument("--device", default="cpu")
    hand.set_defaults(work=export_aligned)
    how = commands.add_parser("winloss", help="how the Boarlock games of a simulator run were won and lost, by archetype")
    how.add_argument("--run", required=True, help="the run's directory: t-<i>.tsv and shard<i>of6-<seed>-seat<n>.ls5")
    how.add_argument("--seed", type=int, required=True)
    how.set_defaults(work=lambda args: winloss.show(args.run, args.seed))
    mark = commands.add_parser("bench", help="ONNX latency per size on untrained nets (seed 0), onnxruntime single-thread")
    mark.add_argument("--sizes", type=sizes_arg, default="S,M,L", help="comma-separated SIZES keys (default S,M,L)")
    mark.add_argument("--card-vocab", required=True, help="one card id per line (fixture.py's --card-vocab format)")
    mark.add_argument("--arch-vocab", required=True, help="one archetype name per line (fixture.py's --arch-vocab format)")
    mark.add_argument("--out", required=True, help="directory the per-size .onnx files are written to")
    mark.add_argument("--device", default="cpu")
    mark.add_argument("--batch", type=int_list, default=[32, 64], help="comma-separated batch sizes (default 32,64)")
    mark.add_argument("--runs", type=int, default=200, help="timed runs per measurement, after 10 warmups")
    mark.set_defaults(work=bench)
    args = parser.parse_args(argv)
    if args.work in (fit, train_round):
        if args.epochs < 1 or args.batch < 1:
            raise ValueError("--epochs and --batch must both be positive")
        if args.device == "cpu":
            print("fit is using CPU", file=sys.stderr)
        # 统一日志（tools/league/logsetup.py 是唯一定义处）：fit 这类长跑自己落一份 train 域的任务日志，
        # stdout/stderr（tqdm 的进度条在内）同时镜像进去；stdout 照旧流向调用方，重定向不重定向都有一份。
        from .. import logsetup
        path = logsetup.attach("train", args.command, "train_league.py " + args.command)
        print(f"job log: {path}", flush=True)
    if args.work is train_round:
        return train_round(args, parser)
    return args.work(args)
