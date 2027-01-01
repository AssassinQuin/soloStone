"""统一日志的唯一定义处（负责人 2026-12-20/21：日志统一格式、带日期和返回信息；全项目只在 Python 这里维护）。

根、域、命名、标准头、每行日期、收尾行（exit/duration）和保留期都在这里——bash 脚本只调它，不自己拼格式。
根和保留期来自同目录 logging.conf。域固定四个：container（exec/detach/每次容器调用）、replay（重演长跑）、
train（训练/采样长跑）、gauge（量具与清单类输出）。凡是经 docker 跑的任务，日志都落在这个根下；
常驻容器主进程（resident_console.sh）把根下所有 *.log 的增量实时打进容器 stdout，所以 docker logs -f 看得到全部日志。

用法（Python 侧）:
    from tools.league.logsetup import job_path, prune, call, attach
    path = job_path("train", "round1-fit", "fit --heads value")   # 建目录、写标准头、返回路径
    attach("train", "round1-fit", "fit --heads value")            # 把本进程 stdout/stderr 同时镜像进日志
    rc = call("container", "call", ["timeout", "1500", "docker", ...])  # 跑子进程并写日志，stdout 原样透传
命令行（bash 脚本用）:
    python -I -B tools/league/logsetup.py --call <域> <名字> -- <命令…>   # 跑任务：标准头 + 每行 UTC 日期 + 收尾行
    python -I -B tools/league/logsetup.py --say <文本…>                   # 打印一条带 UTC 日期的标准行
    python -I -B tools/league/logsetup.py --root                         # 打印统一日志根的绝对路径
    python -I -B tools/league/logsetup.py --path train round1-fit ["命令"]   # 建日志并打印路径（bash 重定向用）
    python -I -B tools/league/logsetup.py --prune [--days N]                 # 保留期清理（console 循环每小时调）
    python -I -B tools/league/logsetup.py --stamp                            # stdin 每行加 UTC 日期前缀（已有的原样）

标准行格式（全项目统一）: '<UTC ISO8601> <文本>'；收尾行: '# <UTC ISO8601> | exit=<码> | duration=<秒>s'。
"""
from __future__ import annotations

import argparse
import codecs
import os
import re
import subprocess
import sys
import time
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


_ISO_PREFIX = re.compile(r"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}Z ")
_SEP = re.compile(r"\r\n|\r|\n")


def now_iso() -> str:
    """UTC 标准时间戳（日志每行的日期前缀）。"""
    return datetime.now(timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ")


def stamp_line(line: str) -> str:
    """给一行日志加 UTC 日期前缀；已经有前缀的行原样返回（重复走不叠加）。"""
    return line if _ISO_PREFIX.match(line) else f"{now_iso()} {line}"


def stamp_stream(source, sink) -> None:
    """流式把 source 的每一行加 UTC 日期前缀写到 sink（已有前缀的行原样）。"""
    for line in source:
        sink.write(stamp_line(line))
        sink.flush()


def call(domain: str, name: str, command: list[str]) -> int:
    """跑一条子进程命令并把它变成一次任务日志：标准头 + 每行带 UTC 日期（stdout 原样给调用方）+ 收尾 exit/duration。
    按块读输出（进度条的 \\r 也不等换行，流式不卡）；日志按 \\n / \\r 切成带日期的行。返回子进程退出码。"""
    if not command:
        sys.stderr.write("logsetup: --call needs a command\n")
        return 2
    path = job_path(domain, name, " ".join(command))
    if os.environ.get("SOLOSTONE_TEST_LOG") == "1":
        print(f"timing: log {path}", file=sys.stderr, flush=True)
    started = time.monotonic()
    rc = 0
    try:
        # 子进程的字节按 UTF-8 解码（见下面 decoder）；容器里的 Linux 子进程默认就是 UTF-8，Windows 宿主的
        # Python 子进程文本模式默认用 locale（cp936），中文输出会解码成乱码——显式对齐到 UTF-8。
        env = dict(os.environ)
        env["PYTHONIOENCODING"] = "utf-8"
        # Windows 的 CreateProcess 拒绝带正斜杠的相对路径可执行文件（WinError 2，文件明明在），
        # 存在的路径先转绝对；裸命令名（走 PATH）不动。
        if os.path.isfile(command[0]):
            command[0] = os.path.abspath(command[0])
        proc = subprocess.Popen(command, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, env=env)
    except OSError as exc:
        message = f"logsetup: cannot start {command[0]}: {exc}\n"
        sys.stdout.write(message)
        sys.stdout.flush()
        with path.open("a", encoding="utf-8", newline="\n") as handle:
            handle.write(stamp_line(message))
        rc = 127
    else:
        decoder = codecs.getincrementaldecoder("utf-8")("replace")
        pending = ""
        try:
            with path.open("a", encoding="utf-8", newline="\n") as handle:
                while True:
                    chunk = os.read(proc.stdout.fileno(), 65536)
                    if not chunk:
                        break
                    text = decoder.decode(chunk)
                    if not text:
                        continue
                    sys.stdout.write(text)
                    sys.stdout.flush()
                    pending += text
                    parts = _SEP.split(pending)
                    if len(parts) > 1:
                        for part in parts[:-1]:
                            handle.write(stamp_line(part + "\n"))
                        handle.flush()
                        pending = parts[-1]
                tail = decoder.decode(b"", final=True) + pending
                if tail:
                    handle.write(stamp_line(tail + "\n"))
                    handle.flush()
            proc.stdout.close()
            rc = proc.wait()
        finally:
            if proc.poll() is None:
                proc.terminate()
    with path.open("a", encoding="utf-8", newline="\n") as handle:
        handle.write(f"# {now_iso()} | exit={rc} | duration={int(time.monotonic() - started)}s\n")
    return rc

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
    # 流式模式在 argparse 之前分派：--call 后面整串是子进程命令，不归 argparse 管。
    if argv and argv[0] in ("--call", "--say"):
        if hasattr(sys.stdout, "reconfigure"):
            sys.stdout.reconfigure(encoding="utf-8", errors="replace")
        if argv[0] == "--say":
            sys.stdout.write(f"{now_iso()} {' '.join(argv[1:])}\n")
            return 0
        rest = argv[1:]
        if len(rest) < 3:
            sys.stderr.write("logsetup: --call <domain> <name> -- <command...>\n")
            return 2
        domain, name = rest[0], rest[1]
        command = rest[3:] if rest[2] == "--" else rest[2:]
        try:
            return call(domain, name, command)
        except ValueError as exc:
            sys.stderr.write(f"logsetup: {exc}\n")
            return 2
    parser = argparse.ArgumentParser(description="the unified log setup: one place defines root, domains, naming, header, line stamps, footer and retention")
    parser.add_argument("--path", nargs="+", metavar="ARG",
                        help="job_path arguments: domain name [command]; prints the created path (for bash redirection)")
    parser.add_argument("--prune", action="store_true", help="delete *.log past the retention period under the log root")
    parser.add_argument("--days", type=int, default=None, help="override the retention period (with --prune)")
    parser.add_argument("--stamp", action="store_true", help="read stdin and print each line with a UTC timestamp prefix")
    parser.add_argument("--root", action="store_true", help="print the unified log root")
    args = parser.parse_args(argv)
    if args.root:
        print(log_root())
        return 0
    if args.stamp:
        for stream in (sys.stdin, sys.stdout):
            if hasattr(stream, "reconfigure"):
                stream.reconfigure(encoding="utf-8", errors="replace")
        stamp_stream(sys.stdin, sys.stdout)
        return 0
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
