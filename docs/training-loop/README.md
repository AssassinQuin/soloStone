# 训练实验历史结果

[当前运行说明](RUN.md) · [重构任务与验收](REFACTOR.md)

下表仅记录旧实验当时的结论。旧配方、阈值、教师线和队列状态都不用于启动新训练。保留 evidence 下的六份原始结果。需要考古时查看 Git 提交 `f359051a`，勿将当时的调度脚本复制到新实验。

## 判定时间线（2026-12-28 → 12-31）

| 日期 | 格 | 结果 | 关键数字 | 证据 |
|---|---|---|---|---|
| 12-29 | fitagr 首测 A | 过线，base-v1-agr 立新基 | Δ=+9.5pp（对 r5 参考）、分歧 33/9、McNemar p=0.0003 | tracker 2.3 |
| 12-29 | searchfix-ab | 过线，停机计数解冻（保持 2） | 修后 63.5% vs 修前 59.6%（对老师线各 600 局配对）、Δ+3.9pp、p=0.052 | evidence/searchfix-result.txt |
| 12-29 | gate-dh / gate-bdk 两新线快筛 | 均过闸 | dh 64.5%、bdk 58.3%；bdk 对影牧/海盗战各 25% 塌方=线改进挂账 | private（tracker 2.3） |
| 12-30 | sample-r8 → r8 链（fit/export/首测/判读） | 过线，base-v1-r8 立新基、计数清零 | 首测 Δ=+11.0pp 超 agr 基准 +9.5pp、分歧 36/8、p=2.5e-05、OTK 探针 +30pp；**实测=同语料续训效应，见事故①** | evidence/firsttest-r8-result.txt |
| 12-31 | 对抗轮① adv-lambda-ab | 过线，λ=0.5 进配方、λ05 立新基 | λ05 59.3% vs λ0 55.3%（对老师线各 600 局）、Δ+4.0pp、分歧 83/107、p=0.0949；holdout Brier 0.1116<0.1188、agreement 0.9098 | evidence/lambda-result.txt |
| 12-31 | λ05 首测 | 提升确认 | 17.0% vs r5 10.0%、Δ+7.0pp、OTK 探针 +15pp | evidence/firsttest-l05-result.txt |
| 12-31 | 对抗轮② adv-root-noise | **不过线**，噪声不采纳、计数 0→1 | on 59.0% vs off 59.3%、Δ−0.3pp、分歧 72/70、p=0.9332；两臂逐局一致 458/600=机制生效但不增益 | evidence/rootnoise-result.txt |
| 12-31 | p41-clock-impl | 落码，缺省关未验收 | SOLOSTONE_OPP_CLOCK 引擎格；观测宽 16/18 固定、样本格式/词表不动；钉关=逐位不变 | git 1b1a3bee |
| 12-31 | corpses-gate-call | 口径定案 | 真残骸局重演 2/87；共享 Runner 缺省不开 EnableCorpses；观察项挂账 | git 4d6fcb41 |
| 12-31 | bdk-line-fix 复筛 | 过闸 | 影牧塌方=升档分类盲区已修（proof 钉两分支）；复筛 35%/35% 不再 <30%；修复对海盗战同种子逐位 no-op | evidence/gate-blood-dk-refix-result.txt |

不同模型、对手和搜索预算下的胜率不能直接对比。历史记录详见[跟踪表](../WILD_LEAGUE_TRACKER.md)第 2.3 节。
