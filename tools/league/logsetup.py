"""统一日志的唯一定义处（负责人 2026-12-20：专门模块做专门事，日志全项目一个定义，不留历史债）。

根、域、命名、标准头、保留期都在这里；bash 侧（resident.sh / container.sh / resident_console.sh）
source 同一份 tools/league/logging.conf 拿根和保留期，只做传输（tee、尾随、docker logs 镜像）。
域固定四个：container（exec/detach/每次容器调用的 tee）、replay（重演长跑）、train（训练/采样长跑）、
gauge（量具与清单类输出）。历史日志（旧 container-logs、旧 trace 目录）迁进或清出这个根之后，
全项目不再有第二个写日志的地方。

用法（Python 侧）:
    from tools.league.logsetup import job_path, prune        # 或 -m 兼容的直接 import
    path = job_path("train", "round1-fit", "fit --heads value")   # 建目录、写标准头、返回路径
    open(path, "a", encoding="utf-8").write(...)              # 长跑自己 append
命令行:
    python -I -B tools/league/logsetup.py --path train round1-fit ["命令"]   # 打印路径（bash 重定向用）
    python -I -B tools/league/logsetup.py --prune [--days N]                 # 保留期清理（console 循环每小时调）
"""
from __future__ import annotations

import argparse
import sys
from datetime import datetime, timezone
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
CONF = Path(__file__).resolve().parent / "logging.conf"




def _conf() -> dict[str, str]:
    """logging.conf 的 KEY=VALUE（# 开头的行跳过）。文件不存在时给默认值。"""
    values = {"SOLOSTONE_LOGS_DIR": "private/logs", "SOLOSTONE_LOG_DAYS": "14",
              "SOLOSTONE_LOG_DOMAINS": "container,replay,train,gauge"}
    try:
        for line in CONF.read_text(encoding="utf-8").splitlines():
            line = line.strip()
            if not line or line.startswith("#") or "=" not in line:
                continue
            key, value = line.split("=", 1)
            values[key.strip()] = value.strip()
    except OSError:
        pass
    return values

def domains() -> tuple[str, ...]:
    """日志域：配置文件的 SOLOSTONE_LOG_DOMAINS（不硬编码）。"""
    return tuple(d.strip() for d in _conf()["SOLOSTONE_LOG_DOMAINS"].split(",") if d.strip())


DOMAINS = domains()

def log_root() -> Path:
    """统一日志根：环境变量优先，conf 兜底。"""
    import os
    return ROOT / os.environ.get("SOLOSTONE_LOGS_DIR", _conf()["SOLOSTONE_LOGS_DIR"])


def retention_days() -> int:
    import os
    raw = os.environ.get("SOLOSTONE_LOG_DAYS", _conf()["SOLOSTONE_LOG_DAYS"])
    try:
        return int(raw)
    except ValueError:
        return 14


def _stamp() -> str:
    return datetime.now(timezone.utc).strftime("%Y%m%dT%H%M%SZ")


def job_path(domain: str, name: str, command: str | None = None) -> Path:
    """一次运行的一个日志文件：<根>/<域>/<UTC戳>-<名字>.log，首行标准头（只在新建时写，追加不重复）。
    目录不存在就建。"""
    if domain not in DOMAINS:
        raise ValueError(f"log domain must be one of {DOMAINS}: {domain}")
    path = log_root() / domain / f"{_stamp()}-{name}.log"
    path.parent.mkdir(parents=True, exist_ok=True)
    if not path.exists():
        header = f"# {datetime.now(timezone.utc).strftime('%Y-%m-%dT%H:%M:%SZ')} | {domain}/{name}"
        if command:
            header += f" | {command}"
        with path.open("a", encoding="utf-8", newline="\n") as handle:
            handle.write(header + "\n")
    return path


def prune(days: int | None = None, root: Path | None = None) -> list[Path]:
    """删日志根里过了保留期的 *.log（只限这一个根，别处永远不碰）。返回删掉的路径。"""
    days = retention_days() if days is None else days
    base = root or log_root()
    if not base.exists():
        return []
    cutoff = datetime.now(timezone.utc).timestamp() - days * 86400
    removed: list[Path] = []
    for domain in DOMAINS:
        for path in (base / domain).rglob("*.log"):
            try:
                if path.stat().st_mtime < cutoff:
                    path.unlink()
                    removed.append(path)
            except OSError:
                continue
    return removed


class Tee:
    """把一个流同时写进原来的流和日志文件（write 返回长度、flush 透传，print/tqdm 都照常工作）。"""

    def __init__(self, *streams):
        self._streams = streams

    def write(self, text):
        written = 0
        for stream in self._streams:
            written = stream.write(text) or written
        return written

    def flush(self):
        for stream in self._streams:
            stream.flush()

    def isatty(self):
        return bool(self._streams and getattr(self._streams[0], "isatty", lambda: False)())


def attach(domain: str, name: str, command: str | None = None) -> Path:
    """开一个任务日志并把 stdout/stderr 同时镜像进去（训练这类长跑用；返回路径，打印在哪儿都照旧）。"""
    path = job_path(domain, name, command)
    handle = path.open("a", encoding="utf-8", newline="\n")
    sys.stdout = Tee(sys.stdout, handle)
    sys.stderr = Tee(sys.stderr, handle)
    return path


def _main(argv: list[str]) -> int:
    parser = argparse.ArgumentParser(description="the unified log setup: one place defines root, domains, naming, header and retention")
    parser.add_argument("--path", nargs="+", metavar="ARG",
                        help="job_path arguments: domain name [command]; prints the created path (for bash redirection)")
    parser.add_argument("--prune", action="store_true", help="delete *.log past the retention period under the log root")
    parser.add_argument("--days", type=int, default=None, help="override the retention period (with --prune)")
    args = parser.parse_args(argv)
    if args.prune:
        removed = prune(args.days)
        print(f"pruned {len(removed)} log(s) older than {args.days if args.days is not None else retention_days()}d under {log_root()}")
        return 0
    if args.path:
        print(job_path(*args.path))
        return 0
    parser.print_help()
    return 2


if __name__ == "__main__":
    sys.exit(_main(sys.argv[1:]))
