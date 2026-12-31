<!-- 2026-12-31 镜像；活本 private/train-run/loop/autoloop-binding.md（不入库），宿主绝对路径已脱敏 -->

# SoloStone 项目绑定（autoloop 驱动器每格短会话全文重读）

项目是什么、规范全文在哪：`AGENTS.md`（仓库根，必读；`CLAUDE.md` 引它）。进度唯一记录 `docs/WILD_LEAGUE_TRACKER.md`；交接权威 `private/train-run/loop/RESUME-round8.md`。卡组只认卡 ID，名字用于显示。

## 1. 「全绿」定义（与 autoloop.json preflight 一致）

- 全量 proofs 绿：`bash tools/league/resident.sh exec 'cd /src && dotnet run -c Release --project tests/league/LeagueProof.csproj'` → `PASS N league proofs`（N 只增不减；改 proof 期望值=违规，查原因）
- 工具测试绿：`bash tools/league/resident.sh exec 'cd /src && /cache/venv-train-linux/bin/python -X utf8 -I -B -m unittest discover -s tests/league-tools -p "test_*.py"'` → OK（skipped 允许）
- 改动引擎/工具代码先 `python -I -B tools/league/format_lint.py --files <改动文件>`；commit `<type>: <change>; <change>`，尾带 Claude Code/Happy 署名两行
- 数字从不手抄：`python -I -B tools/league/numbers.py --gauge`（容器内跑）

## 2. 管线命令（阶段 × 闸门）

| 阶段 | 发车命令 | 闸门核什么 |
|---|---|---|
| 自博弈采样 | `bash private/train-run/loop/sample.sh --round N`（宿主后台发） | finished 行齐；.ls4 数=2×任务数；verify_samples 零截断 |
| fit | `bash tools/league/resident.sh detach 'bash /src/private/train-run/basesample/fit-base-v1.sh [TAG=x SELECT=y]'`（env 前缀进命令串，勿放位置参数） | RESULT 行 + base-v1.fit-result.json 的 best epoch/holdout 数字 |
| 导出对齐 | `python -I -B tools/train_league.py export --model <pt> --card-vocab private/train-run/vocab-20261228-cards.txt --arch-vocab private/train-run/vocab-20261228-archs.txt --out <prefix>`（容器 venv 或 resident exec；先备份 fit json） | onnx 落位；json 元数据 intact |
| 首测/gate | `bash private/train-run/basesample/first-test.sh [--tag x]`（宿主发，MODEL_BV1 env 换被测权重） | result 文件齐；Δpp+三数+OTK 探针行 |
| 线 gate | `private/train-run/linepool/gate.sh`（宿主编排；quick=10 对手×20） | 过闸=同基 v1+5pp，真实均势/优对阵不许 0% |

容器：常驻 `bash tools/league/resident.sh start|exec|detach|stop`（fit/sampling 用；resident exec 无时长帽）；一次性 `bash tools/league/container.sh '<cmd>'`；编排脚本（gate.sh/first-test.sh）**宿主发，永不 resident detach**（容器内无 docker CLI）。

## 3. 路径与口径

- autoloop 状态：`private/train-run/loop/autoloop/`（queue.json/journal.jsonl/logs/RUN.lock/STOP/NEEDS-ATTENTION.md）——永不入库
- 训练产物：`private/train-run/`（永不入库）；词表 `private/train-run/vocab-20261228-*.txt`（引擎卡表构成一变，所有冻结 onnx 必须对它重导）
- 显式口径：GUMBEL=0（env 已带）；负载上限 85%（admit 管）；VM 4GB 档（.wslconfig）；fit 容器 venv `/cache/venv-train-linux/bin/python`；容器内只有 python3；费用闸 max_cost_usd=100 USD/run（触顶停机记 cost-cap，写 NEEDS-ATTENTION；agent 格会话才计费）
- 判定线：可用=镜像 A/B ≥55%、对老师 ≥40%；新线过闸=同基 v1+5pp 不塌方；停机=连续 3 轮无提升（写判断脚本挂 stop_if）——
  **停机计数清零**（2026-12-30 r8 首测过线：Δ=+11.0pp 超 agr 基准 +9.5pp，分歧 36/8、McNemar p=2.5e-05，证据
  private/train-run/expert-lines/firsttest-r8-result.txt；无提升照原口径 +1、到 3 停。Search 波内三缺陷已修=b1535ea4，
  proof league-search-invariants 断言重复展开=0）。**λ 判定过线，计数保持 0**（2026-12-31 adv-lambda-ab：λ05 59.3% ≥
  λ0 55.3%，配对 Δ=+4.0pp、分歧 83/107、McNemar p=0.0949 方向正不显著按协议字面线判过；λ=0.5 进配方，
  **新基=fit-base-v1-lambda05/base-v1-lambda05.pt，后续 fit 的 INIT 指它**，证据 expert-lines/lambda-result.txt）。
  **根噪声判定不过线，计数 0→1**（2026-12-31 adv-root-noise：同模型 lambda05.onnx 两臂各 600 局对老师线，
  on 59.0% < off 59.3%，Δ=−0.3pp、分歧 72/70、McNemar p=0.9332 噪声内持平；噪声实质生效（两臂逐局一致 458/600）
  但不对局增益——不采纳不进配方；对抗轮下一项=终选温度，证据 expert-lines/rootnoise-result.txt）

## 4. 排产路线（补格只从这里取）

- 权威队列：tracker 2.1 状态表 + `private/train-run/loop/RESUME-round8.md` 的「恢复步骤」
- 驱动器 0.7.0（autoloop 独立仓库的 `dist/autoloop/bin`，不入库；validate 全过；`max_cost_usd` 已废弃移除，费用墙=max_wall_minutes/max_attempts）；autoloop.json 两宿主各持未跟踪副本（已出库转 gitignore，改完 `autoloop.exe validate` 核一遍）。外审第二轮（重演还原度+训练数据质量）P0 已收口：重演提交语义改「步骤确认后收样」+Observation PlayerId 判等、fit 留出切分 hash 化（验证集先手单边除掉）、fit 端准入闸（--unfinished-weight；unimpl 0.5 原本就在）。
- 当前主线（队列顺序=数组序，retro/refill 是驱动器格不计入）：refill-3 → 外审 P1/P2 六格（p1-pool-unify → p1-mcts-lifetime → p1-double-loop → p1-sampler-hidden-info → p1-snapshot-numbering → p2-cards-6-7，逐格重建指控再修；rollout 分母不另开格——searchfix b1535ea4 已修同面；engine-ids 489 属守恒型观察项非修复任务）→ 对抗轮第一格 adv-lambda-ab（r8-judge 2026-12-30 判定过线后入队尾；λ 混合价值目标同模型两侧 A/B 各 ≥600 局对老师线 line-boarlock；fit INIT=base-v1-r8、两臂同语料（r8 采样 staging 硬链进 EXTRA_DIRS，样本效应不单独归因）、UNFINISHED_WEIGHT=0.5 现真生效——脚本覆写 bug 已修）——**已过线收口（2026-12-31：λ05 59.3% ≥ λ0 55.3%，λ=0.5 进配方、λ05 立新基）；对抗轮② adv-root-noise 同模型 A/B 不过线收口（2026-12-31：噪声臂 59.0% < 现行臂 59.3%，不采纳、停机计数 0→1）——对抗轮下一项=终选温度，未入队等排**
- 已收口（细节归 tracker 2.3）：adv-root-noise（同模型 A/B 噪声臂 59.0% < 现行臂 59.3% 不过线，噪声不采纳、停机计数 0→1、下一项=终选温度）、adv-lambda-ab（λ05 59.3% ≥ λ0 55.3% 过线，λ=0.5 进配方、fit-base-v1-lambda05 立新基、停机计数保持 0）、fitagr 链（首测 A 过线，base-v1-agr 立新基）、searchfix-ab（修后 63.5% ≥ 修前 59.6%，停机计数解冻保持 2）、r8 链（sample-r8 369 任务收口 → r8-fit → r8-export 对 20261228 重导 → r8-firsttest Δ=+11.0pp 过线，base-v1-r8 立新基、停机计数清零；口径警示：交付权重不含 r8 新样本——staging fit 06:22 死于 epoch 5、格重发回落缺省 EXTRA_DIRS，样本效应未测挂对抗轮补；fit-base-v1.sh --weights 覆写 W 数组吞 --unfinished-weight 的 bug 已修）、两新线 gate 快筛（dh 64.5%、bdk 58.3% 均过；bdk 对 Pirate Warrior/Shadow Priest 各 25% 两处塌方=线改进挂账；真残骸局 EnableCorpses 口径待定，现=共享 Runner 默认不开）、p41② 时钟特征设计定稿（spec `docs/superpowers/specs/2026-12-29-opponent-clock-features-design.md`，f5b44c04；`SOLOSTONE_OPP_CLOCK` 缺省关，实现待排：三格一次一项，验收=同数据两臂 A/B，不占停机计数）
- queue add 只追加队尾：采样后的收口链必须预先排在采样格之后（r8 链已排）；refill 在采样完成前触发时不得把收口链或采样后依赖格加到 sample-r8 之前（fit 空样本必红、耗尽重试即 NEEDS-ATTENTION 停整条 run）
- 停机/方案分歧以 autoloop 队列与 RESUME 记录为准；不凭空编任务

## 5. 后台启动方式

- 驱动器：Git Bash `cd <仓库根> && nohup <autoloop>/dist/autoloop/bin/autoloop.exe run > private/train-run/loop/autoloop/driver.out 2>&1 &`；核对活着=`autoloop.exe status`（或 RUN.lock 的 pid）；版本核对=`autoloop.exe version`（0.6.3：每格提示词自带版本+commit、二进制热换播报）
- 热重载安全键（格边界生效免停改配）：max_cost_usd / verify_timeout_sec / retro_every / max_retros / min_window / notify / report_minutes / agents 注册表 / mcp_allow；workdir/binding/权限模式等启动键热载不碰
- 长跑：宿主 `run_in_background`（本会话）或 resident detach（fit 类）；发车自证=日志落盘+进程在+日志首行推进，三件齐
- notify 旧内联命令必炸（双引号串里的 $n 被 Git Bash 吃掉，CommandNotFound）：修法=独立 .ps1 文件走 -File（private/train-run/loop/notify.ps1，notify_fix.py 幂等落盘）；notify 键已 2026-12-29 热修指向该 ps1（journal 当日 13:00 起 notify-fail 归零，8+ 格边界与定期报告零失败）；确认格 notify-fix 已删（retro-3：已证毕的行为不补确认格，尝试 40 帽下余量留给重试）；修通知只动 notify 键（热重载安全）或该 ps1，不碰启动键

## 6. 权限与工具

- 权限模式 `auto`（autoloop.json agent 段）；AskUserQuestion 已禁——做不了走 `GIVEUP-<格id>.md` 放弃通道，不问人
- 大读取/不相交文件集派子代理（≤500 字报告）；批读走 context-compress batch_execute；定位走 codebase-search
- cost 报账：`python -I -B tools/league/cost_report.py --days 7`（本地只读）
- 硬规则（AGENTS.md 同）：不提交暴雪文件/真实对局日志/凭据/private·references·evidence；无金钱无服务器；子代理不读对局日志
