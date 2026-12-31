"""给 build_gate.sh 按引用顺序列出仓库项目和内容摘要。"""
from __future__ import annotations

import hashlib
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


def build_order(projects):
    """依赖的内容改变时，引用方也须刷新输出目录内的 DLL 副本。"""
    done = {}

    def visit(project):
        if project in done:
            return done[project]
        files, references = project_inputs(project)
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


if __name__ == "__main__":
    for path, value in build_order(Path(p) for p in sys.stdin.read().splitlines() if p).items():
        print(value.hex(), path, sep="\t")
