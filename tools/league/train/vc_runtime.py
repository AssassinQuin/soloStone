"""导入 torch 和 onnxruntime 之前，先按完整路径把 System32 里的 VC++ 运行库装进进程。
这台机器的 Python 是 anaconda 的：它目录里自带一份旧的 MSVCP140.dll（14.27，2020 年），Python 进程先在自己的目录里找依赖，
onnxruntime 1.32 要新的运行库，不先装新的，import onnxruntime 在旧的那份里崩掉（2026-12-14，重启以后出现）。
torch 自己也要这一份运行库：它先导入了，旧的就已经装进来了，所以这一步要在 torch 之前。
用法：先导入这个模块（tools/league/train/train.py 和它的测试都是这样）。System32 里没有更新的那一份就什么都不做。"""
import ctypes
import os
import sys

SYSTEM = os.path.join(os.environ.get("SystemRoot", r"C:\Windows"), "System32", "msvcp140.dll")
BESIDE = os.path.join(os.path.dirname(sys.executable), "msvcp140.dll")     # Python 自己目录里的那一份
MSVCP140 = ""


def version(path: str) -> tuple:
    """文件的版本（四个数）；读不到给 (0, 0, 0, 0)。"""
    size = ctypes.windll.version.GetFileVersionInfoSizeW(path, 0)
    if not size:
        return 0, 0, 0, 0
    data = ctypes.create_string_buffer(size)
    if not ctypes.windll.version.GetFileVersionInfoW(path, 0, size, data):
        return 0, 0, 0, 0
    pointer, length = ctypes.c_void_p(), ctypes.c_uint()
    if not ctypes.windll.version.VerQueryValueW(data, "\\", ctypes.byref(pointer), ctypes.byref(length)):
        return 0, 0, 0, 0
    return tuple((ctypes.c_ulong * 4).from_address(pointer.value))


if os.name == "nt" and os.path.isfile(SYSTEM) and (not os.path.isfile(BESIDE) or version(SYSTEM) > version(BESIDE)):
    try:
        ctypes.WinDLL(SYSTEM, winmode=0)       # 按完整路径装：之后按名字要 MSVCP140.dll 的，用的都是这一份
        MSVCP140 = SYSTEM
    except OSError as error:
        print(f"could not preload {SYSTEM}: {error}", file=sys.stderr)
