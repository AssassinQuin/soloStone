"""野猪术军师的训练器（方案第 1 段的第 5 个单元）。只读模拟器写的样本文件，不碰引擎。

- samples.py  读 solostone-samples/1（sim/league/Samples.cs 写的），整理成数组
- model.py    小的实体 Transformer：策略头给每个合法动作打分，价值头报胜率，换牌头给手牌每一行「留 / 不留」；导出 ONNX
- train.py    命令：fit（克隆老师）、evaluate（吻合率、Brier、每局的线统计）、parity（和 C# 那一边对拍）
- fixture.py  生成 proof 用的、没有网络的小模型

依赖 torch、onnx、onnxruntime、numpy；宿主机的系统 Python 没有前三个，放在单独的虚拟环境里跑（不入库）。
"""
