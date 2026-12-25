# ZHENN Ledger Gym（中文说明）

*English: [README.md](README.md).*

让 AI 在比特币的历史行情里练交易，看手续费会怎样改变它学到的做法。训练了五轮，还能亲自下场和它比。

![观战主画面：2022 年熊市第 167 天](docs/images/arena-watch.png)

上图是观战的主画面：智能体（蓝色）和对手（橙色）在 2022 年熊市里一天一天走，右边一栏讲智能体这一天看到了什么、选了什么。

## 这是什么

这是一个 Unity ML-Agents 环境：强化学习智能体（用 PPO 训练，PPO 是一种常用的强化学习训练方法）按小时一根一根地走过 BTC/USDT 的历史 K 线，每笔成交都要付手续费。第三轮起，智能体每天只拧一次「旋钮」：币占总资产的目标比例 30 %、50 % 或 70 %，实际仓位偏离目标超过 5 个点时由规则自动买卖调回去。它的对手叫「永远 50%」，一直把仓位放在中间。

这是一个大学课程项目（德布勒森大学「强化学习导论」，2026 年秋）。它**不是**交易策略，**不是**投资建议，也不承诺任何收益。它要回答的问题是：手续费怎样改变智能体学到的做法，而不是它能不能赚钱。

## 怎么玩

画面只在 Unity 编辑器里跑，不进打包。三步：

1. 用 Unity **6000.0.84f1** 打开仓库里的 `unity/` 文件夹。只看画面不需要装 Python 环境。
2. 观战：点菜单 **Gym > Arena > Watch a Model...**，选一个第三到五轮训出来的 `.onnx` 模型文件（仓库里放在 `models/round3` 到 `models/round5`，例如 `models/round5/vs50-dd-0.5-s1-20261203/TradingAgent.onnx`；第一、二轮的模型是下单模式，观战画面不收）。想自己训一个，步骤见 [docs/pc-training.zh.md](docs/pc-training.zh.md)。
3. 试玩：点菜单 **Gym > Arena > Play**。记住了模型就是你、智能体、对手三方比；没有模型就只有你和对手。

另外三张图、三个回合和按键表见 [docs/watch-and-play.zh.md](docs/watch-and-play.zh.md)。

## 五轮训练

五轮的训练都是 PPO。下面「门槛」指对手「永远 50%」的成绩：第一道，2022 年那一段最大回撤（从最高点往下跌的最大幅度）不超过 41.32 %；第二道，2024-09～2025-08 那一段收益不低于 39.01 %。数字都取自评估流水，取法和每个数的来历见 [docs/rounds.zh.md](docs/rounds.zh.md)。

- **总的结论**：过了两道门槛的模型很少，其中总分高过对手的只有[第五轮的那一个对照模型](docs/rounds.zh.md#五轮简述)；同一份配置（`dd-0.5`）补训到 5 个种子，只有 2 个两道都过，种子之间差别大。所以不能说智能体学会了择时，更不能说它战胜了市场。第四、五轮的测试段没有考。

五轮各做了什么，简短的说法在 [docs/rounds.zh.md](docs/rounds.zh.md) 开头。

## 仓库里有什么

| 位置 | 里面是什么 |
| --- | --- |
| `unity/` | Unity 工程，用 Unity 打开的就是这个文件夹 |
| `config/` | 训练配置，按轮分文件夹 |
| `scripts/` | 下载数据、成批训练、评估和算分的脚本 |
| `evaluations/` | 评估流水 `log.csv`（只追加）和每次评估的明细 |
| `models/` | 五轮每次正式训练的最终模型（102 个），一轮一个文件夹 |
| `docs/` | 文档；`docs/images/` 是这份 README 和 [docs/watch-and-play.zh.md](docs/watch-and-play.zh.md) 里的截图 |
| `curves/` | 五轮 104 次正式训练的 TensorBoard 曲线（`tensorboard --logdir curves`） |
| `results/`、`data/raw/` | 本机训练结果和原始数据，不进 Git |

每个文件夹里更细的东西见 [docs/architecture.md](docs/architecture.md) 的「Repository layout」一节。

## 文档

除了五轮总结、PC 训练指南和观战与试玩那一页有中文版，其余都是英文。

- [docs/rounds.zh.md](docs/rounds.zh.md)：五轮训练各改了什么、为什么改、模型学成了什么样，和每个数怎么重取
- [docs/watch-and-play.zh.md](docs/watch-and-play.zh.md)（[英文版](docs/watch-and-play.md)）：观战画面的另外几张图、三个回合和按键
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
