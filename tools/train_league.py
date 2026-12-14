"""训练器的入口：把 tools 放进 sys.path，再交给 league.train.train（隔离模式下 -m 找不到 tools，所以从这儿进）。

  python -I -B tools/train_league.py fit --samples <目录> --out <模型.onnx> [--extra <目录>] [--epochs 12]
  python -I -B tools/train_league.py evaluate --model <模型.pt> --samples <目录>
  python -I -B tools/train_league.py parity --model <模型.pt> --dump <模拟器 --dump-model 写的文件>
  python -I -B tools/train_league.py winloss --run <一轮的目录> --seed <起始种子>

torch、onnx、onnxruntime 只在训练用的虚拟环境里（private/ 下，不入库），用那个环境的 python 跑。
"""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))

from league.train.train import main  # noqa: E402

if __name__ == "__main__":
    sys.exit(main())
