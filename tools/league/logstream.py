#!/usr/bin/env python3
"""日志转发器：把 private/logs/ 下所有任务日志流式打到 stdout，供 docker logs 收集。

负责人 2026-12-21 定「所有容器运行都要 docker log 输出」：一次性 --rm 容器退出即删、
docker logs 留不住它们，所以各模式照旧只写文件（历史在文件），本转发器作为与 dev 锁无关的
常驻 sidecar（容器名 solostone-logs，由 container.sh/resident.sh 自动拉起）用轮询 tail 把
文件流转进 docker logs。标准库实现，每 2 秒扫一遍，记住每个文件的读取偏移；新文件自动纳管。
"""
import sys
import time
from pathlib import Path

ROOT = Path("/src/private/logs") if Path("/src/private/logs").is_dir() else Path("private/logs")
POLL_SECONDS = 2.0


def scan():
    """返回 {路径: 当前大小}；文件被截断（logsetup 不会，但防万一）时按 0 重新读。"""
    files = {}
    if not ROOT.is_dir():
        return files
    for p in sorted(ROOT.rglob("*.log")):
        try:
            files[p] = p.stat().st_size
        except OSError:
            pass
    return files


def main():
    # 开场纳管只记位置不回放：历史在文件里（docker logs 是活流，与 resident_console.sh 的「开场不回放」同一规矩）；
    # 启动后才出现的文件从头读，防「建文件到写完」整个落进一次轮询间隔的短任务被漏掉。
    offsets = scan()
    sys.stderr.write(f"logstream: watching {ROOT}\n")
    sys.stderr.flush()
    while True:
        time.sleep(POLL_SECONDS)
        now = scan()
        for path, size in now.items():
            start = offsets.get(path, 0)
            if start > size:
                start = 0
            if size > start:
                with open(path, encoding="utf-8", errors="replace") as fh:
                    fh.seek(start)
                    chunk = fh.read()
                    if chunk:
                        sys.stdout.write(chunk)
                        if not chunk.endswith("\n"):
                            sys.stdout.write("\n")
                        sys.stdout.flush()
            offsets[path] = size
        gone = set(offsets) - set(now)
        for path in gone:
            offsets.pop(path)
        time.sleep(POLL_SECONDS)


if __name__ == "__main__":
    main()
