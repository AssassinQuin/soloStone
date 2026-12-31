"""给 build_gate.sh 按引用顺序列出仓库项目和内容摘要。"""
from __future__ import annotations

import hashlib
import subprocess
import os
from pathlib import Path
import sys
import xml.etree.ElementTree as ET


def project_inputs(project: Path):
    """SDK 默认源码、嵌入资源和仓库级构建设置共同影响输出。"""
    files = {project}
    for directory, dirs, names in os.walk(project.parent):
        dirs[:] = [d for d in dirs if d not in ("bin", "obj")]
        files.update(Path(directory) / name for name in names if name.endswith((".cs", ".resx")))
    for base in project.parents:
        for name in ("Directory.Build.props", "Directory.Build.targets", "Directory.Packages.props", "global.json"):
            if (base / name).is_file():
                files.add(base / name)
    references = []
    for item in ET.parse(project).iter():
        name = item.tag.rsplit("}", 1)[-1]
        if name not in ("ProjectReference", "EmbeddedResource") or "Include" not in item.attrib:
            continue
        pattern = item.attrib["Include"].replace("\\", "/")
        if name == "ProjectReference":
            references.append(Path(os.path.normpath(project.parent / pattern)))
        else:
            files.update(Path(os.path.normpath(f)) for f in project.parent.glob(pattern))
    return sorted(files), references


def build_order(projects, dependencies=None):
    """依赖的内容改变时，引用方也须刷新输出目录内的 DLL 副本。"""
    done = {}

    def visit(project):
        if project in done:
            return done[project]
        files, references = project_inputs(project)
        if dependencies is not None:
            dependencies[project] = references
        digest = hashlib.sha256()
        for ref in references:
            digest.update(visit(ref))
        for path in files:
            digest.update(os.fsencode(path) + b"\0")
            digest.update(hashlib.sha256(path.read_bytes()).digest())
        done[project] = digest.digest()
        return done[project]

    for project in projects:
        visit(project)
    return done


def verify_build(projects, cache):
    """仅在源码稳定、输出存在且引用副本与原件相同时发布构建凭据。"""
    dependencies = {}
    inputs = build_order(projects, dependencies)
    if not inputs:
        raise RuntimeError("build-gate: no projects found")
    outputs = {}
    stamps = {}
    rebuilt = 0
    for project, source in inputs.items():
        name = project.stem
        directory = cache / "artifacts/bin" / name / "release"
        dll = directory / (name + ".dll")
        stamp = cache / "sourcehash" / project.with_suffix(".sha256")
        references = {key: value for ref in dependencies[project] for key, value in outputs[ref].items()}

        def fingerprint():
            if not dll.is_file():
                return None
            for filename, expected in references.items():
                copy = directory / filename
                if not copy.is_file() or hashlib.sha256(copy.read_bytes()).digest() != expected:
                    return None
            return hashlib.sha256(dll.read_bytes()).digest()

        actual = fingerprint()
        if actual is None or not stamp.is_file() or stamp.read_text() != (source + actual).hex():
            print(f"build-gate: rebuilding {project}", flush=True)
            subprocess.run(["dotnet", "build", str(project), "-c", "Release", "--no-dependencies",
                            "--no-incremental", "--nologo", "-v", "minimal"], check=True)
            rebuilt += 1
            actual = fingerprint()
            if actual is None:
                raise RuntimeError(f"build-gate: missing or inconsistent DLLs in {directory}")
            stamps[stamp] = (source + actual).hex()
        outputs[project] = {**references, dll.name: actual}
    if rebuilt and inputs != build_order(projects):
        raise RuntimeError("build-gate: sources changed during compilation, retry")
    for stamp, value in stamps.items():
        stamp.parent.mkdir(parents=True, exist_ok=True)
        tmp = stamp.with_suffix(".tmp")
        tmp.write_text(value)
        tmp.replace(stamp)
    print(f"build-gate: verified {len(inputs)} projects, rebuilt {rebuilt}", flush=True)


def gate():
    # 常驻容器的并发 exec 共享输出。锁随进程退出释放，失败时不留下占用标记。
    import fcntl
    cache = Path(os.environ["SOLOSTONE_BUILD_CACHE"])
    cache.mkdir(parents=True, exist_ok=True)
    with (cache / "build.lock").open("a") as lock:
        fcntl.flock(lock, fcntl.LOCK_EX)
        projects = [Path(line) for line in sys.stdin.read().splitlines() if line]
        verify_build(projects, cache)


if __name__ == "__main__" and sys.argv[1:] == ["--verify"]:
    gate()
elif __name__ == "__main__":
    for path, value in build_order(Path(p) for p in sys.stdin.read().splitlines() if p).items():
        print(value.hex(), path, sep="\t")
