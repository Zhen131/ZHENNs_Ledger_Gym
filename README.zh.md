# ZHENN Ledger Gym（中文说明）

## 这是什么

这是一个 Unity ML-Agents 环境：强化学习智能体（用 PPO 训练，PPO 是一种常用的强化学习训练方法）按小时一根一根地走过 BTC/USDT 的历史 K 线，每笔成交都要付手续费。第三轮起，智能体每天只拧一次「旋钮」：币占总资产的目标比例 30 %、50 % 或 70 %，实际仓位偏离目标超过 5 个点时由规则自动买卖调回去。它的对手叫「永远 50%」，一直把仓位放在中间。

这是一个大学课程项目（德布勒森大学「强化学习导论」，2026 年秋）。它**不是**交易策略，**不是**投资建议，也不承诺任何收益。它要回答的问题是：手续费怎样改变智能体学到的做法，而不是它能不能赚钱。

*English: [README.md](README.md).*

## 长什么样

下图是观战的主画面：智能体（蓝色）和对手（橙色）在 2022 年熊市里一天一天走，右边一栏讲智能体这一天看到了什么、选了什么。

![观战主画面：2022 年熊市第 167 天](docs/images/arena-watch.png)

下面三张是同一场观战的另外三页：回合开场、回合结算、三回合总分。

| 回合开场 | 回合结算 | 三回合总分 |
| --- | --- | --- |
| ![回合开场](docs/images/arena-intro.png) | ![回合结算](docs/images/arena-round-result.png) | ![三回合总分](docs/images/arena-final-score.png) |

画面上的文字中文和英文同时显示。英文没有经过母语者审校。图是用仓库自带的截图工具（`docs/development.md` 里有命令）和第五轮的模型 `dd-0.5-s4-20261203` 截的。

## 怎么玩

画面只在 Unity 编辑器里跑，不进打包。三步：

1. 用 Unity **6000.0.84f1** 打开仓库里的 `unity/` 文件夹。只看画面不需要装 Python 环境。
2. 观战：点菜单 **Gym > Arena > Watch a Model...**，选一个第三到五轮训出来的 `.onnx` 模型文件（仓库里放在 `models/round3` 到 `models/round5`，例如 `models/round5/vs50-dd-0.5-s1-20261203/TradingAgent.onnx`；第一、二轮的模型是下单模式，观战画面不收）。想自己训一个，步骤见 [docs/pc-training.zh.md](docs/pc-training.zh.md)。
3. 试玩：点菜单 **Gym > Arena > Play**。记住了模型就是你、智能体、对手三方比；没有模型就只有你和对手。

三个回合依次是 2022 年熊市、2023-01～2024-08 回暖、2024-09～2025-08 牛市。菜单 **Gym > Arena** 下的 **Round 1 · Bear**、**Round 2 · Recovery**、**Round 3 · Bull** 可以选从哪个回合开始，选的结果在关掉 Unity 之前一直有效。按键如下：

| 键 | 观战 | 试玩 |
| --- | --- | --- |
| `空格` | 开场页开始；结算页去下一回合 | 结算页再玩一次 |
| `P` | 暂停、继续 | 暂停、继续 |
| `[` 和 `]` | 调慢、调快 | 调慢、调快 |
| `R` | 回到这一回合第一天 | 重新来一局 |
| `N` | 暂停时走一天 | 暂停时走一天 |
| `1`、`2`、`3` | 不用 | 选 30 %、50 %、70 % |

## 五轮训练

五轮的训练都是 PPO。下面「门槛」指对手「永远 50%」的成绩：第一道，2022 年那一段最大回撤（从最高点往下跌的最大幅度）不超过 41.32 %；第二道，2024-09～2025-08 那一段收益不低于 39.01 %。数字都取自评估流水，取法和每个数的来历见 [docs/rounds.zh.md](docs/rounds.zh.md)。

- **第一轮**（下单，基础观测）：智能体每小时选买、卖或不动，学成了买入持有；涨段上三个种子收益 84.03 %、83.88 %、86.02 %，买入持有是 83.50 %。
- **第二轮**（三个验证段，看得更长，加风险系数）：大多数模型还是抱着不动；23 个模型里 1 个两道门槛都过。
- **第三轮**（旋钮）：13 个模型没有一个过第一道门槛。
- **第四轮**（罚回撤，加链上数）：罚回撤让跌段的最大回撤变小，也让涨段的收益变小；21 个模型里 2 个两道门槛都过，得分 1.7360 和 1.6619，都比对手的 2.6351 低。
- **第五轮**（奖励减去对手同一小时的收益）：12 个模型。不罚回撤的一组 5 个，没有一个过第一道门槛；罚回撤的一组 5 个两道都过。过了两道门槛的模型里得分最高的是关着新奖励训的对照模型，2.8073，对手是 2.6351；开着新奖励训的最高 2.3333。
- **总的结论**：过了两道门槛的模型很少，其中总分高过对手的只有第五轮的那一个对照模型；同一份配置（`dd-0.5`）补训到 5 个种子，只有 2 个两道都过，种子之间差别大。所以不能说智能体学会了择时，更不能说它战胜了市场。第四、五轮的测试段没有考。

## 仓库里有什么

| 位置 | 里面是什么 |
| --- | --- |
| `unity/` | Unity 工程，用 Unity 打开的就是这个文件夹 |
| `config/` | 训练配置，按轮分文件夹 |
| `scripts/` | 下载数据、成批训练、评估和算分的脚本 |
| `evaluations/` | 评估流水 `log.csv`（只追加）和每次评估的明细 |
| `models/` | 五轮每次正式训练的最终模型（102 个），一轮一个文件夹 |
| `docs/` | 文档；`docs/images/` 是这份 README 里的截图 |
| `curves/` | 五轮 104 次正式训练的 TensorBoard 曲线（`tensorboard --logdir curves`） |
| `results/`、`data/raw/` | 本机训练结果和原始数据，不进 Git |

每个文件夹里更细的东西见 [docs/architecture.md](docs/architecture.md) 的「Repository layout」一节。

## 文档

除了五轮总结和 PC 训练指南有中文版，其余都是英文。

- [docs/rounds.zh.md](docs/rounds.zh.md)：五轮训练各改了什么、为什么改、模型学成了什么样，和每个数怎么重取
- [docs/development.md](docs/development.md)：Mac 快速开始（跑测试、打包、冒烟训练、评估）、观战和试玩的菜单与按键、重建场景和截图、要模型才能跑的测试
- [docs/architecture.md](docs/architecture.md)：环境的整体介绍、三层结构、观战和试玩画面的代码从哪里读起、一步怎么走、观测集、动作模式、奖励、种子、文件夹对照表
- [docs/setup.md](docs/setup.md)：固定的版本、Python 环境、用 VS Code 看代码
- [docs/data.md](docs/data.md)：数据、许可、怎么重新生成、训练段和验证段的日期
- [docs/evaluation.md](docs/evaluation.md)：评估流水、指标、对照组、第三到五轮的得分和门槛
- [docs/training.md](docs/training.md)：在 Mac 上跑成批训练、环境参数、混着几只币训练、TensorBoard 曲线的意思
- [docs/pc-training.zh.md](docs/pc-training.zh.md)（[英文版](docs/pc-training.md)）：在 Windows 电脑上训练
- [config/README.md](config/README.md)：每份训练配置改了什么
- [AGENTS.md](AGENTS.md)：改代码之前要读的规矩（人和 AI 都一样）

## 数据和许可声明

环境回放 [Binance Vision](https://data.binance.vision) 的现货 1 小时 K 线：BTC/USDT（主币），以及 ETH、ADA、DOGE、XRP 对 USDT（用 `-gymSymbol` 选）。训练用当前币（`-gymSymbol` 选中的那只，不写时是 BTC）；混训（BTC、ETH、ADA、XRP 每局一只）见训练清单（命令行 `-gymTrainSymbols` 或 `gym-config.json` 的 `trainSymbols`，见 [docs/training.md](docs/training.md)，英文）；DOGE 只考不训。数据按 [CC BY-NC-SA 4.0](https://creativecommons.org/licenses/by-nc-sa/4.0/) 许可；署名和改动清单见 [`DATA-LICENSE.md`](unity/Assets/StreamingAssets/Gym/data/DATA-LICENSE.md)。本项目与 Binance 没有任何关联，也没有得到它的赞助或认可。代码暂时没有许可证文件。第四轮的 `long-chain` 还要读 Coin Metrics 社区版接口的 BTC 链上日数据：每台电脑用 `scripts/data/fetch_coinmetrics.py` 自己下载，文件不进 Git，它的许可条款还没核。数据来源、条款、怎么重新生成、缺口怎么补，见 [docs/data.md](docs/data.md)（英文）。

画面用的两种字体放在 `unity/Assets/Gym/Art/Fonts/`：Chakra Petch 和 JetBrains Mono，都按 SIL Open Font License 1.1 许可，许可文件是各自文件夹里的 `OFL.txt`。
