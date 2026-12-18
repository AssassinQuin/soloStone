"""价值网络的训练器（V2 路径）。只读模拟器写的样本文件，不碰引擎。

- samples.py  读 solostone-samples/4（sim/league/Samples.cs 写的），整理成数组；路线标签（赢局按终局痕迹聚类，Routes）也在这里
- model.py    小的实体 Transformer：主干只看状态行，动作行做指针式的交叉注意力；七个头（价值、策略、换牌、终结、威胁、路线、
              信念），头集 value / v1 / v2 选算哪些；导出 ONNX（词表、路线类数写在元数据里）
- train.py    命令：fit（留出按种子切；V、现状、V2 三个头集并排各训一次）、evaluate（评估表和 12-16 的五条验收线）、
              parity（torch 对 onnxruntime，对模拟器的 dump）、export（检查点按卡牌 ID 对齐到引擎现在的词表再导出）、winloss、bench
- fixture.py  生成 proof 用的、没有网络的小模型（tiny-evaluator.onnx）
- winloss.py  野猪术的每一局怎么赢、怎么输，按对手的原型分
- vc_runtime.py 这台宿主机的运行库垫片：导入 torch 之前先把新的 VC++ 运行库和解释器目录里那一份 OpenMP 运行库按完整路径装进进程
              （train.py 和它的测试都先导入它；别的地方要用 torch 也先导入它）

依赖 torch、onnx、onnxruntime、numpy；宿主机的系统 Python 只有 torch 和 numpy，其余在训练用的虚拟环境里（不入库）。
"""
