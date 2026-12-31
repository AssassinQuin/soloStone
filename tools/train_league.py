"""训练器的入口：把 tools 放进 sys.path，再交给 league.train.cli（隔离模式下 -m 找不到 tools，所以从这儿进）。

  python -I -B tools/train_league.py freeze --samples <目录> --out <语料.json>
  python -I -B tools/train_league.py fit --corpus <语料.json> --out <前缀> [--heads value|v1|v2] [--init <上一轮.pt>] [--epochs 40]
  python -I -B tools/train_league.py arena --candidate <新.onnx> --champion <基准.onnx> --seed <起始种子> --out <新目录>
  python -I -B tools/train_league.py evaluate --models <V.pt> <v1.pt> <v2.pt> --samples <目录> [--out <表.json>]
  python -I -B tools/train_league.py parity --model <前缀> [--dump <模拟器 --dump-model 写的文件>] [--samples <目录>]
  python -I -B tools/train_league.py export --model <检查点.pt> --card-vocab <引擎的卡牌词表> --arch-vocab <引擎的原型词表> --out <前缀>
  python -I -B tools/train_league.py winloss --run <一轮的目录> --seed <起始种子>
  python -I -B tools/train_league.py bench --sizes S,M,L --card-vocab <文件> --arch-vocab <文件> --out <目录>

torch、onnx、onnxruntime 只在训练用的虚拟环境里（private/ 下，不入库），用那个环境的 python 跑；
三个网络并排：同一份 --corpus 各跑一次 fit，--heads 换成 value、v1、v2，--out 换三个前缀，再一起交给 evaluate。
"""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))

def main():
    # 竞技场只调模拟器，容器无需加载训练侧的 torch。
    if len(sys.argv) > 1 and sys.argv[1] in ("arena", "review"):
        import argparse
        from league import arena
        parser = argparse.ArgumentParser()
        arena.register(parser.add_subparsers(required=True))
        args = parser.parse_args()
        return args.work(args)
    from league.train.cli import main as train
    return train()


if __name__ == "__main__":
    sys.exit(main())
