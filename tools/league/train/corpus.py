"""冻结训练数据。路径相对清单，内容指纹与机器无关。"""
from dataclasses import dataclass
import hashlib
import json
import os
from pathlib import Path

from . import batches as B
from . import samples as S


@dataclass(frozen=True)
class Corpus:
    paths: tuple[Path, ...]
    seats: tuple[int, ...]
    mod: int
    below: int
    strict: bool
    digest: str

    def load(self):
        """只从通过清单校验的来源装载，按内容隔离解码缓存。"""
        return S.load(self.paths, seats=self.seats or None, corpus_hash=self.digest)

    def partition(self, samples):
        """冻结预检和训练共用切分、准入与空集检查。"""
        hold = B.holdout_mask(samples.seed, self.mod, self.below, rule="hash")
        train, test, admitted, report = B.sample_partition(samples, hold, strict=self.strict)
        if not len(train) or not len(test):
            raise ValueError(f"empty corpus split: train={len(train)}, holdout={len(test)}, admission={report}")
        return train, test, hold, admitted, report

    def check_parent(self, checkpoint):
        split = checkpoint.get("split") or {}
        if (split.get("rule"), split.get("mod"), split.get("below")) != ("hash", self.mod, self.below):
            raise ValueError("incompatible --init holdout split, possible training leakage")


def inspect(path, directories, seats, mod, below, strict):
    """重扫目录以发现增删。每份文件只保留名字、来源序号和内容摘要。"""
    paths, files, seen = [], [], set()
    for group, directory in enumerate(directories):
        inputs = S.files_in(path.parent / directory)
        if not inputs:
            raise ValueError(f"empty corpus directory: {directory}")
        for source in inputs:
            with source.open("rb") as stream:
                digest = hashlib.file_digest(stream, "sha256").hexdigest()
            if digest in seen:
                raise ValueError(f"duplicate corpus content: {source}")
            seen.add(digest)
            files.append([group, source.name, digest])
            paths.append(source)
    if not files or not 0 < below < mod or type(strict) is not bool:
        raise ValueError("invalid corpus settings")
    data = dict(format="solostone-corpus/1", files=files, seats=seats, mod=mod, below=below, strict=strict, rule="hash")
    digest = hashlib.sha256(json.dumps(data, sort_keys=True).encode()).hexdigest()
    return Corpus(tuple(paths), tuple(seats), mod, below, strict, digest), dict(data, directories=directories, sha256=digest)


def freeze(path, sources, seats, fraction, strict):
    """预检通过才创建清单，拒绝覆盖已有实验。"""
    if path.exists():
        raise FileExistsError(path)
    directories = [Path(os.path.relpath(source, path.parent)).as_posix() for source in sources]
    corpus, manifest = inspect(path, directories, seats, *B.split_rule(fraction), strict)
    samples = corpus.load()
    train, test, _, _, report = corpus.partition(samples)
    counts = {}
    for name, idx in (("train", train), ("holdout", test)):
        counts[name] = dict(decisions=len(idx), visits=sum(1 for _ in B.visit_rows(samples, idx)))
    path.parent.mkdir(parents=True, exist_ok=True)
    with path.open("x", encoding="utf-8") as stream:
        json.dump(manifest, stream, indent=2)
    return dict(sha256=corpus.digest, files=len(corpus.paths), admission=report, **counts)


def verify(path):
    """训练前重建清单，任何不一致均中止。"""
    saved = json.loads(path.read_text(encoding="utf-8"))
    corpus, current = inspect(path, saved["directories"], saved["seats"], saved["mod"], saved["below"], saved["strict"])
    if current != saved:
        raise ValueError("corpus differs from lock: check files, seats, split and admission")
    return corpus
