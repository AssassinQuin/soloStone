# 测试线已知问题与修复方案

只登记实测核实过的问题；教训形态的坑（一次性、已吃一堑）在 [PITFALLS.md](PITFALLS.md)，这里只放仍然存在的缺陷与缺口，每项带方案。修掉一项就把状态改成已修并挪历史进 git，不与 tracker 双写进度。

## 测试基建

| # | 问题（实测） | 状态 | 方案 |
|---|---|---|---|
| B1 | 宿主跑不了全量：`private/venv-train` 缺 torch/hslog，量具 tool tests 在宿主报 MISSING；proofs 只能容器跑。test_train 的 LeagueCase 缺守卫曾造成宿主 22 条伪红 | 大头已修（skipIf 守卫），残留 1 条 | 宿主只当冒烟，验收一律容器口径（现行规矩）；`test_numbers` 的 1 个宿主 error 若要清掉，把它的容器依赖改成环境探测跳过，不给期望值注水 |
| B2 | 宿主量具跑 tool tests 报 4 errors（onnxruntime `NoSuchFile`：临时目录里 `round/model.onnx` 不存在；容器同套 529 全 OK） | 挂账 | 复现后看是宿主 onnxruntime 版本差还是 Windows 临时路径长度/权限；优先按「容器为准」记账，不阻塞发车 |
| B3 | 容器并发受限：`container.sh` 同一时间一个（主锁），`--lane` 是唯一旁路；本机 Docker 3.82 GiB，两个构建并跑会拖垮 Docker | 挂账（已向负责人提议只读验证模式，未答复） | C# 车道串行＋`--lane`；Python 车道可并行走 `--lane`；给 `container.sh` 加「只读验证模式（限 2–3 个，不取主锁）」等负责人点头 |
| B4 | 车道交付的补丁用 `git diff` 生成会丢未跟踪的新文件 | 已修流程（PITFALLS：主树对照车道文件集核 status） | 无代码要改；维持「apply 后按车道声明的文件集核对主树」 |
| B5 | `container.sh` 命令串里写 `$?` 之类状态变量会吞掉整段输出 | 已记 PITFALLS，无代码修 | 命令串里用标记词；退出码看调用本身的 exit status。可选优化：container.sh 对命令串做一次 shellcheck 式提示，收益低，缓办 |

## 测试质量

| # | 问题（实测） | 状态 | 方案 |
|---|---|---|---|
| Q1 | proof 项目编译警告约 42 条（CS8632/CS8600/8602/8604/8618 nullable 噪音集中在 ProvenanceProof，CS0618 过时 `Clone(bool,bool,bool)` 在 LeaguePoolProof，CS0162 不可达码在 SearchProof），每次构建刷屏，真警告被淹没 | 挂账 | 增量清理：改到哪个文件顺手把 nullable 注解补齐（`#nullable` 上下文或显式类型）；`Clone` 过时调用改 `CloneExact`；SearchProof 的不可达分支删掉。不做专门清扫波次（增量执行的规矩） |
| Q2 | sim 层 proof 摆局漏 `game.StartGame()` 时 `Runner.Legal` 炸空引用，报错形状像护栏 bug（turn 0 action 1） | 已记 PITFALLS（§ Proofs） | 可选优化：`Runner.Legal` 对未开局局面先抛带指引的异常（「call StartGame first」），一行改动一个断言；收益中等，排 MCTS 第二批顺手做 |
| Q3 | proof 期望值被改凑绿的风险靠纪律防（红→绿账、主会话复跑），无机械闸 | 挂账（结构性） | 维持现行双闸：车道交红绿账＋主会话容器复跑；不动 |

## 覆盖缺口（引擎/工具，proof 没钉住的）

| # | 问题 | 状态 | 方案 |
|---|---|---|---|
| C1 | 临时法力「回合末清」的前提被重演证据否证：真实客户端的 TEMP_RESOURCES 不在回合结束清、在己方下回合资源阶段清，与引擎现行一致（87 记录 1 例滞留、0 例回合末清）；「回合末清」变体重演 +1 diff，已回退。配套真 bug 已修：SpendAllManaTask 双记账（临时份记进 USED 不清 TEMP，负法力实测） | 已结（`temp-mana-expiry` 钉真实边界行为） | 无引擎要改。残留：对手回合滞留值进观察向量（Observation n[8] 读对方现值）——动编码涉训练分布，按「替换基准要人工授权」待负责人裁决 |
| C2 | 沉默后再授予亡语错误触发卡面亡语，普通与地标同批死亡均已修。附魔以宿主随从为来源，瑞文戴尔男爵翻倍生效 | 已修（`death-granted`） | 地标授予亡语的召唤落位已验：`CheckLocationGrantSummonPlacement`（地标死亡后狼落地标原格）与混批变体过闸 |
| C3 | 匿名记录缺失牌库与选择，替身可能改变发现、抽牌和亡语历史 | 部分修复 | 新修两处：真牌绑定换体保留减费附魔（`PrepareBoundEntity` 按实付费≠卡面费判）、手牌替身打出照记录贴攻血（`SwappedStandIns`）；余项以 tracker §2.1 全量复核为准，沿出牌顺序和场上组合定位首处偏差 |
| C4 | Gumbel halving 根上跳过候选的落空路径当叶子完成回传，cap=1 角点语义模糊 | 挂账（MCTS 第二批） | 与推理批处理一起做，单独改会碰随机流 |
| C5 | TIME_713 wanted 盲区待修 | 挂账 | 工具坑清单在 PITFALLS；修复＋proof 一起 |
| C6 | `cost_report` 读 zcode 本地库（db.sqlite），本机会话读 0，占比报账缺数据源 | 环境侧，仓内修不了 | 负责人给库的访问路径；不修逻辑 |
| C7 | 恩佐斯操纵遇到混排地标，物理格与随从序号不一致导致无限换位 | 已修 | `nzoth` 覆盖有无地标的落位，`league-selfplay` 复核三组各 30 局 |
| C8 | 托雷斯（EDR_258）「圣盾三次才破」在圣盾仍在时掉血／场上少一只：game-2026_12_30_18_59_51-03 第 196 步 p2.board[2].health 引擎 2 vs 记录 4（BE_017 四技用完后的攻击撞 3/4 圣盾嘲讽，三处状态同时吻合才认定） | 挂账（引擎侧） | 读 `Sets/EMERALD_DREAM/ToreththeUnbreaking.cs` 与 `Actions/DeathContextRules.cs` 的 ShieldHits 计数；修复＋proof 一起 |
| C9 | 终局裸比（`final (turn N): …`）走不了豁免机制：`ReplayExemptions.ParseLeadingStep` 只认 `step N` 开头的行（2027-01-01 实测，r25 残差 21 条里 16 条是它），替身牌表/隐形增益的级联在终局集中显形 | 挂账（比较器口径） | 长期走比较器归一（final 差按已归类步差的级联过滤）；短期保留裸比，逐局按归因报告 private/audit/replay-r24-attribution.md 定性 |

## 已修留痕（本轮，git 有账）

- 严格池作废真凶（英雄牌换职业查空候选）→ 候选按 `BaseClass` 取；复刻验收作废尝试 4,224→0。
- 假面狂欢者停摆（合法互死循环，非引擎 bug）→ GameWalk 无进展护栏＋`league-stall-guard`。
- 世界采样池族无解 → 尽力版本降级合同。
- `round --partition`、`--also` 双检查点。
