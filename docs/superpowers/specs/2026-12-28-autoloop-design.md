# autoloop：通用自主循环执行插件 — 设计（已迁入插件仓库 AssassinQuin/autoloop 的 docs/design.md）

状态：负责人 2026-12-28 批准。来源：2026-12-28「优化重构自主模式插件」一轮，先做了三路调研（Claude Code 官方机制、社区连续循环的做法与翻车记录、Windows Git Bash 命令坑与语言选型），调研结论见本文「做法比较」。

## 1. 意图

负责人离开期间，让 Claude Code 把一串任务做完，并且满足四条：

1. **规则不随时间变松。** 循环跑多久，纪律都是全文。
2. **完成有凭据。** 一格任务做完没做完，不由模型说了算。
3. **长任务跑完有人接。** 几小时的采样、训练结束后，下一步自动开始。
4. **命令可靠。** 不靠模型每轮现拼 shell 命令。

并且**通用**：任何项目装上就能用，项目专属的东西全部外置；**不依赖 Python**；真正跑循环的是 Windows 训练机（Git Bash 宿主），这台 Mac 只做开发和自测。

## 2. 现有自主模式为什么不行

读代码与配置得出，负责人确认属实：

- **规则只靠模型记住。** 纪律写在 skill 正文里读一次；唯一的重新注入是用户发消息时贴面板，没人发消息就没有。官方文档写明压缩后只有 `CLAUDE.md` 保证重读，`PostCompact` hook 不能注入内容。
- **长会话本身会死。** tracker 2.3 记的两次会话死因都是上下文冲顶。
- **hook 坏了等于放行。** `Stop` hook 只有退出码 2 才拦停，其他退出码和启动失败都照常放行；hook 命令依赖当前目录和宿主 Python，`.claude/settings.json` 被 `.gitignore` 排除从未入库。
- **闸门读模型自己写的状态。** `check` 判 `panel.json`，面板由模型 `set`，标完成、凑格数即可过关。
- **面板脚本只认 Windows。** `tools/league/taskpanel.py` 写死 `D:\` 和 `powershell`，在 Mac 上读不到的指标静默当成正常。

## 3. 目标、非目标、反目标

**目标**

- 循环由一个外部程序驱动，每做一格起一个全新的短会话，做完就退。
- 一格是否完成，由驱动器运行该格声明的验证命令判定。
- 等后台任务期间零模型调用。
- 命令入口固定，带超时、日志、退出码。
- 同一份插件在 Windows（Git Bash）和 macOS 上运行。

**非目标（这一版不做）**

- 交互会话里的 hook 强制层、任务面板界面。
- 通知渠道（停机只落文件和退出码）。
- Claude Code 以外的执行体。调用模型的那一步是配置里的一条命令，换执行体是以后的事。
- 任务依赖图、多队列并发。
- 把 `tools/league/taskpanel.py` 等旧机制迁进来。

**反目标（做成这样即失败）**

- 模型有任何途径把一格标成完成。
- 用一个越来越长的会话承载循环。
- 探针、验证、闸门坏了或读不到时静默当成通过。

## 4. 约束

- 不依赖 Python；驱动器用 Go，目标机零安装（本机实测 Go 1.26.3 交叉编译 windows/amd64、darwin/arm64、linux/amd64 各约 2 MB）。
- Windows 上 hook 和 `claude` 的 shell 工具都依赖 Git Bash；PATH 里的 `bash`、`python` 可能被 System32 的 WSL 版和 WindowsApps 的假程序顶替。
- Git Bash 调原生程序时会把 `/foo` 改写成安装根下的路径（`MSYS_NO_PATHCONV=1` 可关）。
- macOS 自带 bash 3.2、没有 `timeout`。
- headless 实测（本机，Claude Code 2.1.345，经代理端点）：`claude -p … --max-turns 1 --output-format json` 可用，起一个全新短会话 13 秒，基础开销 2.9 万 token。
- 仓库硬规则不变：不入库凭据和真实对局日志，不起服务器，不涉及金钱。

## 5. 做法比较

| 做法 | 规则衰减 | 完成凭据 | 长任务跑完有人接 | 命令可靠 | 等待期花费 |
|---|---|---|---|---|---|
| A 修现有的：同会话循环，hook 改成坏了也拦停，面板换 Go | 根治不了 | 仍读模型写的面板 | 没有 | 模型现拼 | 高，每轮重计费 |
| **B 外层驱动器 + 每格一个短会话（选定）** | 每次全文重读 | 驱动器跑验证命令 | 等进程即可 | 固定入口 | 零 |
| C 现成的：原生 `/loop`、ralph-loop 插件、GSD、task-master | 多数仍在同一会话里 | ralph 的完成承诺作者自述不可靠 | `/loop` 间隔上限 1 小时 | 各异 | 中到高 |

选 B 的理由：A 治不了同会话的衰减和死亡；C 是交互式框架，不给外部验证，也不解决等待期唤醒。三个独立来源（GSD「文件系统验证才是真相源」、OpenAI 的验证失败先修再走、Anthropic 的从环境取事实评估进度）都指向把完成判定移出模型。

## 6. 形态

独立仓库，仓库根即插件根目录（名称与位置待定，见第 12 节）：

```
autoloop/
  .claude-plugin/plugin.json
  .claude-plugin/marketplace.json      本地 marketplace，供 /plugin marketplace add 与 install
  bin/autoloop                          构建产物（unix），不入 git
  bin/autoloop.exe                      构建产物（windows），不入 git；bin/ 自动进 Bash 的 PATH
  skills/autoloop/SKILL.md              薄 skill：负责人说「自主模式」时模型做什么
  rules.md                              驱动器每次喂给短会话的规则全文
  scripts/build.sh                      一次构建三个平台，产出 dist/（可安装的插件目录）
  src/                                  Go 模块与测试
```

这一版没有 hook。可执行文件是构建产物，不进 git；`scripts/build.sh` 产出 `dist/autoloop/`，整个目录拷到目标机就是可安装的插件，目标机不需要 Go。设计文档先落在本仓库 `docs/superpowers/specs/`，建仓时随迁。

## 7. 驱动器

命令六个：`validate`、`preflight`、`queue`（`list`/`add`/`rm`）、`run`、`status`、`stop`。配置用 `-c <路径>` 指定，缺省当前目录的 `autoloop.json`。

**`run` 的主循环**

1. 校验配置；把上次异常退出留在 `running` 的格复位为 `pending`；写锁文件（含 pid），重复启动直接退出并报错。
2. 每轮开头依次检查，任一命中即停并写 `NEEDS-ATTENTION.md`：有停止请求文件；尝试次数达到上限；机器守护等待超时。
3. 机器守护：运行配置里的 `admit` 命令，退出码 0 才放行。不通过则按间隔重试并每次打一行读数（已等多久、上限多久）；命令启动失败或超时按不通过处理。
4. 补格：活格（未完成）少于 `min_window` 时，在队尾加一格内置的「补格」任务，同时最多存在一格。
5. 取第一格 `pending`；没有则停（队列排空）。
6. 执行该格：
   - `run` 类：运行 `cmd`，带超时。
   - `agent` 类：起一个全新短会话（第 8 节），读取其 JSON 结果里的退出码、错误标志、轮数、耗时、费用。
7. 分两类记账：
   - **格子红**：短会话正常结束（或 `run` 类命令跑完），验证不通过；短会话把轮数用满也算。重试数加一、标 `red`；达到 `max_retries` 标 `blocked` 并整条循环停止。不跳格。
   - **基础设施故障**：`claude` 启动失败、没拿到结果 JSON、结果带错误标志、驱动器侧超时、`admit` 命令启动失败。不消耗这一格的重试数，格子退回 `pending`；连续两次即整条循环停止。任何一次正常结束的尝试都会把连续计数清零。
8. 放弃通道：短会话判断这一格做不了时，写 `workdir/GIVEUP-<格id>.md` 说明原因后退出。驱动器见到就把这一格标 `blocked` 并整条循环停止。这个通道只能让循环更早停，不能让任何一格通过。
9. 验证通过则标 `done`，然后运行 `stop_if`（如有），退出码 0 即整条循环停止。
10. 每次尝试写一行 `journal.jsonl`（含类别：通过、格子红、基础设施故障、放弃），并在标准输出打一行状态。

「补格」任务的验证由驱动器内置（活格数达到 `min_window`）；补不出来不算红，记「无可补」后继续排空队列。

**`run` 在前台运行。** 后台化是启动方的事：skill 用项目绑定文件里写的后台启动方式拉起驱动器。启动它的会话结束后驱动器是否存活，列在 Windows 验收里。

**状态文件**（配置里的 `workdir` 下）

- `queue.json`：有序任务列表。每格：`id`、`kind`（`run`/`agent`）、`title`、`cmd`（run 类）、`brief`（agent 类）、`verify`、`timeout_sec`、`stop_if`、`status`、`retries`、`note`（最近一次验证输出的末尾若干行）、`history`。
- `journal.jsonl`、`logs/<UTC戳>-<格id>-<第n次>.log`（首行命令、尾行退出码与时长）、`RUN.lock`、`STOP`、`NEEDS-ATTENTION.md`。

状态字段只有驱动器写；`queue` 子命令没有改状态的入口。

**停止规则全部是配置里的数**：`max_attempts`（驱动器执行尝试的总次数，格子红的重试和补格都算，记在状态文件里，重启后续计）、`max_retries`、每格的 `stop_if`、`admit` 的最长等待、连续基础设施故障两次。项目要表达「连续三轮无提升就停」，写在一个判断脚本里挂到 `stop_if`。

## 8. 短会话

每次调用由三段拼成，前两段逐字不变（所有格共用，便于缓存命中）：

1. `rules.md` 全文：从现有 skill 提炼的通用纪律——闸门决定数字、自决三问、不问人（做不了就停下说明）、阶段闸四件套、发车自证、大读取派子代理、批量走 MCP、工具化与复盘。
2. 项目绑定文件全文：配置里 `binding` 指向的项目文件，写「全绿」定义、管线命令、路径、口径。
3. 本格任务：编号、标题、说明、验证命令、第几次尝试、上次失败时的验证输出尾部与日志尾部、`autoloop` 可执行文件的绝对路径、放弃通道的文件路径。

规则明写：只做这一格；不能向人提问；不能改 `queue.json` 的状态；补格只能从项目路线文件里取；做不了就走放弃通道。

调用参数来自配置的 `agent` 段：命令模板、`max_turns`、`permission_mode`、`allowed_tools`、`disallowed_tools`。`permission_mode` 不设缺省，配置里没写就拒绝启动。轮数上限是硬界；`--max-budget-usd` 在代理端点下的读数未核实，不用它做闸门。

**权限模式选 `auto`**（负责人授权设计者选定并在报告里说明，2026-12-28）。官方对各模式的定位：`auto` 由分类器逐条放行或拦截，用于长任务；`bypassPermissions` 限定在隔离的容器和虚拟机里用；`dontAsk` 只放行预先列出的工具，其余拒绝。长跑发生在真机上而不是隔离环境里，所以不用 bypass；构建、测试、修红是开放动作，白名单列不全，所以不用 dontAsk。负责人现有的交互会话用的也是 `auto`。模板另外把 `AskUserQuestion` 放进 `disallowed_tools`，项目可在 `allowed_tools` 里列出常用命令以减少分类开销。`auto` 在目标机的账号和端点上是否可用，由 Windows 冒烟确认。

## 9. 项目配置

`autoloop.json`（纯数据，不用 Python，标准库可读）。校验出错时逐条报出，不带病启动。

- `workdir`：状态与日志目录。
- `binding`：项目绑定文件路径。
- `shell`：执行 `cmd`/`verify`/`admit` 所用的 shell。
- `env`：附加环境变量。
- `agent`：第 8 节的调用参数。
- `admit`：机器守护命令、重试间隔、最长等待；不写即关闭，`status` 显示「机器守护：关」。
- `preflight`：发车前必须全过的命令清单。
- `min_window`、`max_units`、`max_retries`。

## 10. skill

`skills/autoloop/SKILL.md` 只在负责人说「自主模式」「自主循环」「继续跑」时触发，步骤固定：

1. 没有配置和绑定文件就先补出来。
2. `autoloop preflight`，缺一不发。
3. 从项目路线写首批任务进队列，不少于 `min_window` 格，每格带验证命令。
4. 后台启动 `autoloop run`，然后自证三件：进程在、日志落盘、日志在推进。
5. 报告面板与下一步，会话结束。循环不在这个会话里。

## 11. Windows 上必须做到的

- shell 与 `claude` 的路径由驱动器解析成绝对路径；解析时跳过 System32 与 WindowsApps 下的同名程序，或按配置给的绝对路径。
- 直接启动目标程序，不经 PowerShell 包装；命令字符串作为单个参数交给 shell。
- `claude` 按三种形态依次解析：原生 `claude.exe` 直接启动；npm 的 `claude.cmd` 垫片经 `cmd.exe /c` 启动；都没有再用 PATH 上的 `claude`。配置的 `agent.cmd` 可覆盖。`validate` 打印解析到的是哪一种。
- 文件读写一律 UTF-8、LF。
- `validate` 在目标机上一次查完：配置、`claude --version`、解析到的 shell、跑一次 `bash -c "echo ok"`、工作目录可写。这是 Windows 上的验收入口。

## 12. 已知限制与待负责人定的事

**限制**

- 模型手改 `queue.json` 防不了，靠规则约束和 `status` 可查；不做签名。放弃通道是模型写的文件，但它只能让循环停下。
- 后台启动的驱动器在启动它的会话结束后是否存活，取决于目标机，设计上不解决，靠 Windows 验收确认。
- 每格短会话要重新读项目上下文，单格启动成本约 2.9 万 token 起。
- Windows 上从驱动器启动 `claude -p` 的行为只能在那台机器上验证。
- 代理端点下长时间 headless 的登录态是否稳定，未验证。

**已定（负责人，2026-12-28）**

1. 「活格少于 5 就拦停」改成「派一格补格任务、不拦停」。
2. 权限模式由设计者按项目规则与目标选定并在报告里说明：`auto`（第 8 节）。
3. 插件仓库 `autoloop`，位置 `~/code/personal/autoloop`，独立于本仓库；本文件建仓时随迁。
4. 设计批准执行。旧机制（`.claude/skills/autonomous-mode`、`tools/league/taskpanel.py` 及其测试、机器上的 `.claude/settings.json` hook）在 Windows 验收通过前一律不动，通过后退役，删除前另列清单等确认。

**设计者自定的事项**（实现者检查提出，按现有规则定下，负责人可改）

- 基础设施故障与格子红分开记账（第 7 节），故障不消耗重试数、连续两次停机。依据是现有纪律「同命令二连崩先停发车诊断」。
- 放弃通道（第 7 节）。依据是现有纪律「做不了就停下报告，不硬耗」；省掉不可能的格被原样重试三次。
- `max_attempts` 按尝试计、重启续计。
- 驱动器前台运行，后台化交给启动方；Windows 上是否存活列入验收。
- 可执行文件不进 git，以 `dist/` 目录分发。
- `claude` 在 Windows 上按三种形态解析。

## 13. 验收

1. **macOS**：`go test ./...` 全过（队列选取、通过与否的判定、重试与拦停、基础设施故障的记账与二连停机、放弃通道、停止规则、补格、提示词前缀逐字稳定、配置校验、锁恢复）；用假的模型命令和验证命令跑通四种情形——三格正常完成、一格红到拦停并落 `NEEDS-ATTENTION.md`、模型命令连续两次起不来导致停机、运行中杀掉驱动器后重启续跑。
2. **Windows（负责人执行）**：`autoloop validate` 全部通过；两格冒烟循环跑完；后台启动它的会话结束后驱动器仍在运行；一次不少于 2 小时的真实等待期间模型调用数为零，结束后下一格自动开始。
3. **本仓库**：用插件绑定跑完一轮真实流程。
4. 插件目录内搜不到 Python。

## 14. 留给实现者

- Go 包的划分、数据结构与测试组织。
- 提示词经标准输入还是参数传入。
- `logs/` 的轮转与清理策略（配置项留给项目）。
- `scripts/build.sh` 与 marketplace 清单的具体内容。
- `status` 的排版。

## 来源

- code.claude.com/docs/en/hooks、/headless、/cli-reference、/plugins/manifest-reference（hook 退出码与拦停上限、`onFailure`、压缩后重读、插件结构）。
- anthropic.com/engineering/effective-context-engineering-for-ai-agents；developers.openai.com/blog/run-long-horizon-tasks-with-codex；github.com/gsd-build/get-shit-done（完成判定外移的三家说法）。
- msys2.org/docs/filesystem-paths（路径改写）；go.dev/wiki/WindowsCrossCompiling（交叉编译）。
- 三路调研的其余引用未逐条复核。
