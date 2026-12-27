# SoloStone 项目绑定（autonomous-mode 的适配层）

通用纪律在 [SKILL.md](../SKILL.md)；本文件是本仓库的绑定：「全绿」定义、管线命令、路径、账目口径。其他项目照这个结构写自己的绑定文件。

## 「全绿」定义（发车前闸）

- LeagueProofs 全绿：`dotnet run -c Release --project tests/league/LeagueProof.csproj`（容器内；GPU 节流的机器上 proof 已自钉 CPU）
- 工具单测全绿：`python -I -B -m unittest discover -s tests/league-tools -p "test_*.py"`
- 词表闸一致（sample.sh 自带预检，会拦词表漂移）
- 数字一律 `python -I -B tools/league/numbers.py --gauge` 出，不手抄
- 注释格式闸干净：`python -I -B tools/league/format_lint.py --diff` 0 红（日期戳/文件头；pre-commit 钩子已装机）

## 训练循环管线（worked example；流程与判定线在记忆 self-training-loop 与 tracker §9，不在此重复）

脚本在 `private/train-run/loop/`，全部 `--round N` 派生：

| 阶段 | 发车 | 闸门核什么 |
|---|---|---|
| 采样 | `sample.sh --round N` | 局数=4200 / 任务数=表行数 / finished 行齐 / 无截断（`.ls4` 开局即建，数文件≠完成） |
| fit | `fit-container.sh --round N` | RESULT JSON 指标落表、`--init` 链未断、早停理由合理 |
| A/B | `ab.sh --round N` | 行数=配对×2×局数、先手配平 |
| 诊断 | `diagnostics.py --round N` | critical 警报=0 才进分析（critical=退出 1） |

## 长跑与巡检

- 日志统一 `private/logs/<域>/`（UTC 戳 + exit/duration 尾行），`docker logs -f solostone-logs` 一条流
- 状态文件 `private/train-run/round<N>/status.json`（stage/pid/ts）；巡检只读状态文件三选一：推进/修复/静默，不拉全日志
- 并发 2-8，负载自适应（21 个并发 mcts 碾碎 6 核 CPU、GPU 饿到 1% 的教训）；宿主 CPU/GPU 上限 80%（`lib.sh` 的 `admit`/`load_guard`）
- 「最低任务」配招（负责人 2026-12-27 定）：负责人要玩游戏会说「最低任务」——长跑发车一律压到单车道（basesample `WAVE=1`）+ 按需 `SOLOSTONE_ADMIT_SKIP_MEM/CPU=1` 维豁免（留痕在 admit 行）；其余时候发车默认动态自适应（WAVE 波屏障按宿主 CPU 与 VM 内存自调，basesample/loop 两个采样脚本都有）。
- VM 内存档位（负责人 2026-12-27 授权）：仅训练、无其他服务时 VM 可提高——`private/train-run/loop/vmmem.sh 10` 切 10GB（切档在 WSL 空闲边界做，`wsl --shutdown` 杀容器，先停 driver 与 resident）；10GB 档采样 `WAVE_MAX=6`，6GB 档 `WAVE_MAX=4`（余量口径：每任务峰值实测 ~1.15GB，并发×峰值对 VM 上限算）。游戏/其他服务在场回 6GB。
- 发车自证四件（发车后 2 分钟内核对）：`private/logs/container/` 出现新 detach 日志、容器内 `pgrep -af LeagueSim` 有进程、任务日志首行推进、**推理后端与预期一致**（日志里 `CUDA execution provider enabled` 出现=GPU，2026-12-27 basesample 漏 GPU env 全程 CPU 慢 4 倍的实证——自证三件全绿照样是错口径）；判挂死杀进程前先跑 `host_load` 核对——`admit` 等宿主余量（20 秒重测、30 分钟窗）是合法等待
- GPU 由 `container_common.sh` gpu_auto 自动判定；git 推送走本地代理 127.0.0.1:10809
- 宿主 docker 命令带容器路径必须 `MSYS_NO_PATHCONV=1`

## 账目与收口

- cost 报账：`python -I -B tools/league/cost_report.py --days 2`
- 每轮收口更新 tracker 2.1（状态表）/ 2.3（历史）+ commit push（main 直推）
- RESUME 文件：`private/train-run/loop/RESUME-<round>.md`

## 本仓库特有口径

- 评估类 `SOLOSTONE_GUMBEL=0` 显式设（引擎缺省是开，64 sims 下实测更弱——「口径显式设，不继承缺省」的实例）
- 源码变化后的第一波并发任务先串行暖构建（`lib.sh warm_build`，已插四个发车脚本）
- 环境事实变动（GPU/代理/容器）写进当轮 RESUME，接续会话不重查
