# 本地 LEAN：无 QuantConnect 账号运行

本分支按 Linux x86-64 验证。默认走主机进程；只有显式传 `--image` 才切换到容器（前提是设置了 `lean-root`）。算法、项目依赖、工作区配置都必须可信，原生进程与当前用户同权。

## 本机快速开始

本机已配置 `lean-root`，`Local/workspace` 是本次初始化的示例工作区，**不加入 Git**。在 Lean 仓库根目录执行：

```bash
cd Local/workspace
lean backtest Example                         # Python，仓库自带 SPY 分钟线
lean report --pdf --report-destination MyReport.html  # 最近一次回测，输出 HTML 和 PDF
lean backtest ExampleCS --release             # C#，本机 SDK 编译策略
lean backtest BrokerageSmoke                  # 离线检查六个券商插件和下载器
lean backtest BtcLocal                        # Binance 现货 BTCUSDT，96 根小时线，不下单
lean optimize Example --strategy 'Grid Search' --target 'Net Profit' \
  --target-direction max --parameter allocation 0.5 1 0.5 --max-concurrent-backtests 2
lean research Example --no-open                # 按终端提示用带 token 的本机 URL 打开
```

如果需要指定报告输入，用 `--backtest-results 项目/backtests/时间戳/数字ID.json`。`--overwrite` 允许覆盖同名文件。项目结果保存在 `backtests/`、`optimizations/`、`live/`；对象存储在工作区 `storage/`。示例 `Example` 读取 `allocation` 参数，初始值为 1；它只是运行测试，不是交易建议。

### 验证实盘引擎（只做模拟）

```bash
# 终端 A，工作区内。PaperSmoke 不订阅外部行情，也不提交订单。
lean live deploy PaperSmoke --brokerage 'Paper Trading' --data-provider-live 'Custom data only'
# 终端 B，同一工作区，等到日志出现 LOCAL_PAPER_READY 后执行
lean live stop PaperSmoke
```

`Custom data only` 不提供市场报价。实盘交易需要单独配置交易所和数据源，使用 `lean live deploy --help` 查阅选项。**选择券商实盘不等于 Paper Trading**，经纪商的真实账户与密钥仍由交易所管理。实盘前应在测试环境验证地址、权限和风控；不要把密钥写进仓库、镜像、命令行历史或日志。未用真实密钥连接私有接口，未验证真实成交、断线重连或资金同步。

## 从源码重新构建

需要 `dotnet` 10 SDK、`uv`、常规 Linux 构建工具，PDF 需要 Pango、Fontconfig 和字体。镜像构建另需 Docker。将 `Lean`、`lean-cli` 和以下六个仓库并列放置，分别检出 `dev`（Linux 下目录名区分大小写）：

| 目录 | CLI 中的券商名称 |
| --- | --- |
| `Lean.Brokerages.Binance` | `Binance` |
| `Lean.Brokerages.ByBit` | `Bybit` |
| `Lean.Brokerages.Coinbase` | `Coinbase Advanced Trade` |
| `Lean.Brokerages.dYdX` | `dYdX` |
| `Lean.Brokerages.Kraken` | `Kraken` |
| `Lean.Brokerages.OANDA` | `Oanda` |

从这些仓库的父目录执行：

```bash
dotnet --version
uv tool install --python 3.12 -e ./lean-cli
./Lean/Local/build.sh
lean config set lean-root "$(realpath Lean)"
# 可选：构建下述两个 Docker 镜像。等效于 ./Lean/Local/build.sh --images
lean build
```

- `Local/build.sh` 编译 Launcher（带 Research、Optimizer、Downloader）、Report、六个券商插件和对应的 ToolBox。构建时通过 `Local/Brokerages.targets` 让各个项目引用本地 Lean，而不是浮动版本的 NuGet 引擎包，不需要改动 fork 的项目文件。SDK 将插件、依赖和运行清单写入 `Launcher/bin/Release/`。`lean build` 使用同一份二进制。不要用上游根目录的 Dockerfile 构建本地精简版。
- `lean-root` 指向**源码根目录**，不是工作区。`lean init --language python` 在新的空目录复制本地 Data 和 Launcher 配置，无需从 GitHub 拉取。然后 `lean project-create Example` 创建项目。新建的 C# 项目引用 `Local/Algorithm.targets`，移动 checkout 后需更新 `lean-root` 和已有项目的 Import 路径。原生模式不会自动安装项目依赖；必要时显式用 `uv pip install --python /path/to/Lean/Local/.venv/bin/python -r requirements.txt`。这个环境与 CLI 自己的环境分离。
- 第一次安装、恢复 NuGet/Python 依赖、构建基础镜像和下载外部行情需要网络。运行使用本地数据的回测无需网络。旧配置中的 QC 凭据不会用于本地作业，默认 API 连接不再初始化远端客户端，`api.Connected` 返回 false。云端数据购买、项目同步、市场模块安装等不可用。保留兼容接口并不意味着任意用户策略或第三方服务都被禁止联网。
- CLI 还会列出其他供应商，但本地版只打包上述六个外部券商插件。`lean data download` 仍使用 Docker；配置 `lean-root` 后优先读取对应 fork 的下载规格（如 `Lean.Brokerages.ByBit/bybit.json`）。实际行情下载可能需要交易所凭据和网络。

### 离线检查插件

在已有示例工作区直接运行下面两条回测。若是新初始化的工作区，先执行 `lean project-create BrokerageSmoke --language python`，再将 `Lean/Local/BrokerageSmoke.py` 复制到新项目的 `main.py`。

```bash
lean backtest BrokerageSmoke
lean backtest BrokerageSmoke --image lean-local:dev
```

测试使用自带 SPY 数据，通过 Lean 的 `Composer` 实例化六个券商工厂，解析程序集依赖，并检查行情处理器和 CLI 所需下载器的类型。日志应包含六条 `BROKERAGE_OK=` 和一条 `BROKERAGE_SMOKE_OK`。测试不连接交易所、不提交订单，也不验证真实鉴权和行情返回。

## 精简镜像

| 镜像 | 本机 `docker image inspect` 大小 | 功能 |
| --- | ---: | --- |
| `lean-local:dev` | 约 854 MB | .NET 10 Runtime、CPython 3.12、NumPy、pandas、Matplotlib、WeasyPrint、中文字体、回测、报告、实盘、优化、六个券商插件和 ToolBox |
| `lean-local-research:dev` | 约 1.06 GB | 共享前者所有层，增量约 203 MB，加入 JupyterLab、Python kernel、QuantBook |

```bash
# 在工作区执行
lean backtest Example --image lean-local:dev
lean report --image lean-local:dev --pdf --report-destination DockerReport.html
lean research Example --image lean-local-research:dev --no-open
```

镜像不含行情、用户配置、.NET SDK、GPU/深度学习库、其他券商插件、IDE 调试服务或 .NET Interactive 内核。C# 策略由主机 SDK 编译，容器运行 DLL；投研内核为 Python。原生模式前台运行，不支持 `--detach` 和 Docker 专属参数。Jupyter 只映射到本机回环地址并保留 token；容器可从 `docker logs` 取 token，将 URL 地址改为 `127.0.0.1:<实际映射端口>`。镜像标签不会从公共仓库自动拉取；需要更新时重新运行 `lean build`。本地模板自带样式、图表，PDF 转换只允许 data URI。

## Binance 数据复现

本次 `binance-lean` 来自下载器 `origin/dev` 的 `a80a618`，未切换原工作树。要从另一个已检出 dev 的下载器目录安装，执行 `uv tool install --python 3.12 /path/to/lean-binance-downloader`。在**新工作区**内运行以下命令，避免覆盖自己的同名归档：

```bash
lean project-create BtcLocal
cp /path/to/Lean/Local/BtcLocal.py BtcLocal/main.py
binance-lean download BTCUSDT --resolution hour --market spot \
  --start-date 2024-01-01 --end-date 2024-01-05 --data-dir ./data
lean backtest BtcLocal
```

下载器包含结束时刻，返回 97 根开盘时间从 1 月 1 日 00:00 到 1 月 5 日 00:00 UTC 的数据。示例禁用填充，按 UTC 回测 1 月 1 至 4 日，校验 96 根实际 TradeBar，并实例化 Binance 工厂。只提供小时成交数据，日志中未找到报价和日线是预期的，未用合成报价冒充真实买卖盘。样本路径为 `data/crypto/binance/hour/btcusdt_trade.zip`。


### 独立 C# 项目与大规模永续合约回测

项目可以放在工作区外。目录入口默认选择 `Main.cs`，若同一程序集有多个算法，直接传入目标 `.cs` 文件。命令行 `--parameter` **替换**项目参数，起止日期也要一并传入。以下示例复用本机已准备好的行情；在 Lean 源码根目录执行：

```bash
cd Local/workspace
project=$(realpath ../../../PerpLongGrid)
out="$project/backtests/BNBUSDT-$(date +%Y%m%d-%H%M%S)"
lean backtest "$project/PerpLongGridAlgorithm.cs" --release --output "$out" \
  --parameter symbol BNBUSDT --parameter capital 300 \
  --parameter start-date 2021-06-01 --parameter end-date 2026-12-05
lean report --backtest-results "$out/$(jq -r .id "$out/config").json" \
  --strategy-name 'PerpLongGrid | BNBUSDT' --pdf --report-destination "$out/report.html"
```

- 两条命令均可追加 `--image lean-local:dev`。报告输入取完整的数字 ID 文件，不要传 `-summary.json` 或 `-order-events.json`。报告按流读取结果，逐图过滤空点，仍需为反序列化后的订单和图表保留内存。中文 PDF 本机需中文字体，镜像包含文泉驿微米黑。
- `data/cryptofuture/binance` 下需要 `minute/bnbusdt/YYYYMMDD_trade.zip`、`margin_interest/bnbusdt.csv` 和默认基准 `hour/btcusdt_trade.zip`。上海时区 00:00 对应前一天 16:00 UTC，要覆盖前一日行情和基准预读。不要用现货代替永续，或以成交价合成盘口。行情文件的 UTC 结束日要完整；测算以策略时区为准。
- 报告的 Orders per Day 是日均订单数（含撤销），不是实际成交次数。历史回测的统计以结果 JSON 为准，不要把 Report 在重放持仓时打印的辅助 `STATISTICS` 当作策略业绩。
