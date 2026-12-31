"""训练器的命令行（只读样本文件，不碰引擎）。入口是 tools/train_league.py：

  python -I -B tools/train_league.py freeze --samples <目录> --out <语料.json>
  python -I -B tools/train_league.py fit --corpus <语料.json> --out <前缀> [--heads value|v1|v2] [--init <上一轮.pt>] [--epochs 40]
  python -I -B tools/train_league.py evaluate --models <V.pt> <v1.pt> <v2.pt> --samples <目录> [--out <表.json>]
  python -I -B tools/train_league.py parity --model <前缀.pt> [--dump <模拟器 --dump-model 写的文件>] [--samples <目录>]
  python -I -B tools/train_league.py export --model <检查点.pt> --card-vocab <引擎的卡牌词表> --arch-vocab <引擎的原型词表> --out <前缀>
  python -I -B tools/train_league.py winloss --run <一轮的目录> --seed <起始种子>
  python -I -B tools/train_league.py bench --sizes S,M,L --card-vocab <文件> --arch-vocab <文件> --out <目录> [--device cpu]

fit        七个头一起训（V2 路径第 7 步）。--heads 选头集：value 只有价值（V）、v1 是今天的三个头（价值、策略、换牌）、
           v2 是七个头（再加终结、威胁、路线、信念）。留出先按牌表家族留出（freeze --partition，文件摘要进锁和检查点），再按种子切
           （holdout_mask：一条规则，每个命令都用它）：同一个种子的所有记录——两个座位、先后手——在同一边。损失是各头的损失按权重相加（DEFAULT_WEIGHTS，
           --weights 改）：价值在 two-hot 分布头（value_bins>1）下是多分类交叉熵（对标量支持点分布）、旧标量头是二分类交叉熵，终结、威胁、换牌是二分类交叉熵，策略、信念、路线是多分类交叉熵；没有标签的决定不进
           对应那一项。AdamW 3e-4、权重衰减 0.01（两张嵌入表不衰减）、一批 512 个决定、梯度裁剪 1.0；留出指标（搜索策略默认 visits，其他默认 pooled）
           连续 --patience 轮无改善就停，读数最好的那一轮存下来。
           三个网络并排（12-16 第 6 节）：同一份数据、同一种子切分、同一组超参数各训一次（--heads value、v1、v2），
           只回答「辅助头有没有拖累价值头」——evaluate 把它们放进一张表。
           --init 从上一轮的检查点接着训（自博弈每一轮都这样）：检查点按卡牌 ID、原型名对齐，路线的聚类中心也带过来
           （类号的含义不变，新出现的牌表才新聚一套）。
           样本走磁盘缓存（samples.py：第一次见到一份文件清单时流式地建 private/train-run/cache/ 下的一个目录，以后内存映射），
           第 0 轮那样放不进内存的集合也训得动。三个开关都记在检查点的 fit 块里：--prefetch（缺省开）后台线程先把后面两批
           建好送上去，主线程发下一步的核不用等这一步算完（送上去的张量、每一步的损失和当场建的一位不差，有探针）；
           --tf32（缺省开）CUDA 上的矩阵乘用 TF32，损失照旧是单精度（对拍不用它）；--buckets（缺省关）按长度分桶：每 epoch
           把打乱后的决定每 64 批一段，段里按（状态行带、动作行带）稳定排序再切批、换牌的决定撒进每一批、批的次序再打乱，
           补的空行少、一轮快三四成——可是在分片上两种排法都量到更差（M 档 V2 两个 epoch 的分片实测）：按长短细排的留出
           Brier 0.2097 对 0.2045、吻合 0.791 对 0.818、整手留对 0.295 对 1.000（换牌的挤成几批纯换牌的）；分带的三个种子
           Brier 0.209 到 0.210，对不分桶的 0.202 到 0.206，吻合 0.80 对 0.81 到 0.82。一批里长短相近的决定多来自同一局、
           同一个阶段，梯度的噪声大了。拿速度换质量要显式开它。
           写三个文件：<前缀>.pt（检查点：张量、卡牌 ID、原型名、路线聚类、切分规则、训练记录）、<前缀>.onnx
           （给模拟器的评估器，词表和路线类数写在元数据里；只有头集里的头的输出）、<前缀>.json（这些数字）。
evaluate   评估表（12-16 第 6 节、12-17 第 7 节），全部在留出的种子上：固定胜率基线、Brier 和对数损失按阶段和对方
           原型、校准十档、终结和威胁的 AUC 加只看伤害的对照、路线准确率和每一类的代表卡、信念的首选命中率和锁定、
           12-16 第 8 节五条验收线各自的过没过。--models 给几个模型就并排几列。
parity    torch 对 onnxruntime：一批随机输入；给了 --samples 再加一批真实决定；给了 --dump 再和模拟器算出来的逐个决定比。
export    把检查点对齐到引擎现在的词表（export_aligned）：训练在样本自己的词表上，可引擎的词表换了（别名并成一张卡、添了
          新卡）以后模拟器装不下按样本词表导出的 ONNX。按卡牌 ID、原型名对齐后写 <前缀>.onnx（元数据里的 card_vocab /
          arch_vocab 就是那两个文件的内容）、<前缀>.pt（对齐后的检查点：parity、evaluate、下一轮的 --init 直接读）和
          <前缀>.json（带过来、新来、丢掉各多少，新来的和丢掉的 ID 都列出来）。fit 结束时提醒这一步。
winloss   这一轮里野猪术的每一局是怎么赢、怎么输的，按对手的原型分开数（winloss.py）。
bench     每档规模一个未训练的模型导出 ONNX，onnxruntime 量一次推理的耗时。不读样本文件。

答案里的下标是合法清单里的下标，也就是动作块里的第几个动作：logits 与动作张量一一对齐，打分和交叉熵都直接按这个
下标 gather。标签列（答案、输赢、往后模拟、原型、路线类）都不在模型的输入张量里：输入只有 model.INPUTS 那 13 个名字。
torch 和 onnxruntime 不在系统 Python 里，用训练用的虚拟环境。
"""

from __future__ import annotations

from . import vc_runtime  # noqa: F401   必须在 torch 之前：见那个文件的说明

import sys

from . import model as M
from . import samples as S
from . import winloss
from .batches import (ACTION_ROWS, BUCKET_BATCHES, BUCKET_ROWS, HOLDOUT_FRACTION, LABEL_CHUNK, PREFETCH_DEPTH, PHASES,
                      STATE_ROWS, TRIM_BATCHES, Batch, Targets, agreement_rows, batch_indices, brief, bucketed,
                      holdout_mask, is_mulligan, iterate, log_loss, loss_of, mulligan_row, predict, prefetch, score,
                      split_rule, stage_of, targets, training_cards, usable)
from .checkpoints import load_model, read_checkpoint, save_model
from .cli import (DUMP_OUTPUTS, bench, bench_feeds, dump_batch, evaluate, export_aligned, heads_arg, int_list,
                  main, parity, read_vocab, sizes_arg, time_session, weights)
from .evaluation import (BASE_MIN_GAMES, FEW, MY_HERO, MY_RESOURCE, MY_WEAPON, NAMES_FILE, STAGES, THEIR_HERO,
                         THEIR_RESOURCE, THEIR_WEAPON, FixedWinRate, acceptance, auc, calibration, card_names,
                         damage_controls, evaluate_models, evaluation_groups, line_stats, named, owner_sources,
                         print_evaluation, seat_games)
from .heads import (DEFAULT_WEIGHTS, HEAD_OUTPUTS, HEAD_SETS, HEAD_TABLE, HEADS, OUTPUTS, acceptance_eligible,
                    head_set_arg, head_set_name, outputs_for)
from .model import HAND_ROWS, INPUTS, Net, export

if __name__ == "__main__":
    sys.exit(main())
