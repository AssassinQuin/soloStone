"""导入 torch 和 onnxruntime 之前，先按完整路径把 System32 里的 VC++ 运行库装进进程。
这台机器的 Python 是 anaconda 的：它目录里自带一份旧的 MSVCP140.dll（14.27，2020 年），Python 进程先在自己的目录里找依赖，
onnxruntime 1.32 要新的运行库，不先装新的，import onnxruntime 在旧的那份里崩掉（2026-12-14，重启以后出现）。
torch 自己也要这一份运行库：它先导入了，旧的就已经装进来了，所以这一步要在 torch 之前。
同一个 anaconda 还带着两份 OpenMP 运行库：它的 numpy 是按 MKL 编的（用 Library\\bin 里的 libiomp5md.dll），torch 自带另一份
同名的 libiomp5md.dll。torch 先装了它那一份以后，numpy 第一次走 BLAS（矩阵乘）就把第二份也装进来，进程当场退出：
「OMP: Error #15: Initializing libiomp5md.dll, but found libiomp5md.dll already initialized」（2026-12-19：训练器的单元测试
死在路线聚类的第一次矩阵乘上）。做法同上：先按完整路径把解释器自己目录里那一份装进进程，之后按名字要 libiomp5md.dll 的
（torch 的、MKL 的）用的都是它——进程里只有一份。只在解释器目录里有这一份时才做：训练用的虚拟环境的目录里没有，那边不动。
用法：先导入这个模块（tools/league/train/train.py 和它的测试都是这样）。System32 里没有更新的那一份、解释器目录里没有
libiomp5md.dll，就什么都不做。"""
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

OPENMP = os.path.join(os.path.dirname(sys.executable), "Library", "bin", "libiomp5md.dll")   # anaconda 的那一份
if os.name == "nt" and os.path.isfile(OPENMP):
    try:
        ctypes.WinDLL(OPENMP, winmode=0)       # 按完整路径装：之后按名字要 libiomp5md.dll 的，用的都是这一份
    except OSError as error:
        print(f"could not preload {OPENMP}: {error}", file=sys.stderr)
