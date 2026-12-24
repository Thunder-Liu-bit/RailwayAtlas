# RailwayAtlas · 铁道图志

**离线查一座车站的全部列车，或从零编一张自己的运行图。**

RailwayAtlas 是一套 Windows 桌面工具。用 **RailwayDesk** 查站、查车次、查区间，用 **RailwayEditor** 建车站、排时刻、发布独立的 SQLite 数据包。两款程序放在同一目录，就能在编辑器里预览作品，在查询端切换版本。

`Windows x64` · `.NET 10 / WPF` · `SQLite` · [MIT 源码许可](LICENSE) · [第三方数据与署名](THIRD_PARTY_NOTICES.md)

> 查询结果仅表示所选数据包对应日期的计划停站，不代表实时开行、上下客许可或可购票情况。本项目与铁路运营方无隶属关系。

## 下载 Windows x64 版

> [!IMPORTANT]
> **首次使用无需下载数据。** v0.1.2 内置两张中国铁路计划运行图：2026-12-24 始发（10,325 趟）与 2026-12-28 始发（10,794 趟）。在 Desk 的「数据包管理」中切换，升级不会自动替换个人存档。日期指始发日，不代表此后每天都开行。
>
> **只更新数据？** 从下方 Release 下载最新日期的 `RailwayData-日期.db`，在 Desk 的「数据包管理」中导入并启用即可。12 月 24 日的包固定归档，之后只更新最新包。需要其他日期，可在 Editor 选择「GitHub / 本地 GTFS」，在线选择版本或导入[上游 ZIP](https://github.com/wensimehrp/chinese-railway-gtfs/releases)。

**[前往最新 Release 下载 →](https://github.com/Thunder-Liu-bit/RailwayAtlas/releases/latest)**

| 选择 | 适合谁 |
|---|---|
| **Desk 安装包（推荐）** | 默认同时安装 Editor；只想查询时可取消勾选 |
| Editor 独立安装包 | 只需编辑器，不安装 Desk；联动预览需要另装 Desk |
| 免安装版 `.zip` / `.tar.gz` | 两种格式都包含 Desk 和 Editor，选一个解压到可写目录即可 |

发行版自带 .NET 运行环境。“海湾夜行线”仅作为 Editor 的 CSV 教程提供，不混入内置运行图。GitHub 自动生成的 Source code 不是免安装版。

## 从源码构建

在 Windows 上安装 [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)，在 PowerShell 中运行：

```powershell
git clone https://github.com/Thunder-Liu-bit/RailwayAtlas.git
cd RailwayAtlas
$out = Join-Path $PWD 'publish/win-x64'
dotnet publish RailwayDesk/RailwayDesk.csproj -c Release -r win-x64 --self-contained true -o $out
dotnet publish RailwayEditor/RailwayEditor.csproj -c Release -r win-x64 --self-contained true -o $out
& "$out/RailwayEditor.exe"
```

首次构建需要联网还原 NuGet 依赖。自包含发布后，将整个输出目录放在可写位置即可运行，不需要安装数据库服务。不要只复制两个 `.exe`。

### 第一张图：海湾夜行线

1. 打开编辑器，选择 **新建空白世界 → CSV 交换 → 导入并预览 → 完整运行图**。
2. 选择输出目录中的 `CSV示例` 文件夹，确认导入。也可以直接使用仓库中的[示例文件](RailwayEditor/CSV示例/)。
3. 在 **车次与时刻** 中打开 `V8/N7`，查看换号和跨日时刻。点击 **检查 → 预览**，满意后选择 **发布运行图**。
4. 打开同一目录中的 `RailwayDesk.exe`，在 **数据包管理** 中刷新并启用新包。以后启动时会记住你的选择。

| 当前车次 | 站名 | 电报码 | 到达 | 发车 |
|---|---|---|---|---|
| V8 | 海风 | HFA | — | 23:10 |
| V8 | 石桥 | NQA | 23:40 | 23:43 |
| N7 | 石桥 | BQA | 次日 00:12 | 次日 00:18 |
| N7 | 松林 | SLA | 次日 01:05 | — |

试试用 `V8` 或 `N7` 查询同一趟车。两座“石桥”同名但不同站，输入 `NQA` 到 `BQA`，区间历时应为 **29 分钟**。再按省市浏览，群岛市即使没有车站也会出现在列表中。

## 两款程序能做什么？

| RailwayDesk · 离线查询 | RailwayEditor · 运行图工坊 |
|---|---|
| 按站名、拼音、简拼或电报码查站，筛选始发、经过和终到 | 从空白创建、继承区划与车站，或完整复制已有运行图 |
| 用分段车次查完整停站表、跨日时刻与历时 | 编辑停站顺序、途中换号、批量改号、整趟或分段平移、生成返程 |
| 查两站直达方案，区分列车起讫站与实际上下车站 | 调整行政隶属，保留零站区划；删站前查看受影响车次并替换或移除引用 |
| 按省市找站，浏览可排序的全车次排行榜 | 导入导出 CSV、保存草稿、自动备份、检查、预览和发布 |

查询端无需联网，不提供正晚点、余票、票价或购票。更新不会自动替换玩家作品，也不会在后台切换当前运行图。

## 数据包与备份

- **创作**：已确认的编辑写入 `workspace/` 下的工作草稿。未编完的车次可以暂存，不会直接出现在查询端。
- **恢复**：每份草稿保留最近 12 份编辑前快照；`Ctrl+S` 额外创建手动备份。在“备份与恢复”中打开历史版本会生成新草稿。
- **发布**：检查站序、引用和时间等约束。相同显示车次号、同名异码车站、非标准字头和跨日运行本身不阻止发布。
- **分享**：在“运行图信息”导出独立 `.db`。接收方通过数据包管理器导入，不用复制草稿或备份。若使用了第三方数据，请同时附上来源、许可及修改说明。
- **存放**：`data/custom/` 为玩家创作，`data/imported/` 为导入包，`data/downloaded/` 为独立转换包。请勿把个人存档、上游压缩包或本机设置提交到仓库。

## CSV 交换格式

使用 UTF-8 BOM，建议在表格软件中将编号和时刻按文本导入。完整导入替换当前工作草稿；分批追加时依次导入区划、车站、车次与停站，已有编号冲突不会静默覆盖。

| 表 | 字段 |
|---|---|
| [metadata.csv](RailwayEditor/CSV示例/metadata.csv) | 名称、作者、版本、简介、日期 |
| [regions.csv](RailwayEditor/CSV示例/regions.csv) | 省份、城市；城市留空表示仅创建省级单位 |
| [stations.csv](RailwayEditor/CSV示例/stations.csv) | 电报码、站名、全拼、简拼、省份、城市 |
| [trains.csv](RailwayEditor/CSV示例/trains.csv) | 运行编号、车次、类型 |
| [stops.csv](RailwayEditor/CSV示例/stops.csv) | 运行编号、站序、当前车次、电报码、到达日、到达时间、发车日、发车时间 |

运行编号是关联车次与停站的唯一标识，不等于显示车次。CSV 站序、运行日从 1 开始；次日 00:15 填写为 `2,00:15`。始发到达和终到发车的日期、时间均留空。

## GTFS 支持与数据来源

编辑器适配 [wensimehrp/chinese-railway-gtfs · 中国铁路时刻表 GTFS](https://github.com/wensimehrp/chinese-railway-gtfs) 的发布格式，需要 `calendar_dates.txt`。感谢上游维护者提供数据。上游 GTFS 采用 [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)，**不是 MIT**。项目开发时对数据做过按日期筛选、站码映射、跨日和分段车次整理、去重及 SQLite 转换。详见[第三方声明与可复制的署名模板](THIRD_PARTY_NOTICES.md)。

发行版的车次、停站、时刻与车次号仅来自上述 GTFS。无逐站换号证据时保留斜杠全号，不推断换号站。Editor 从 `stops.txt` 建站，用独立站表按站码和站名补充省市、拼音及简拼，无需旧数据库。新站未匹配时显示“未提供区划”。两份内置包均含 3,890 座目录站和 372 个地级或同级区划，其中 25 个没有车站；目录站不一定在当天有车。

维护者仅需更新 [最新快照配置](installer/latest.psd1) 中的上游版本、始发日和 ZIP 摘要。历史快照固定校验，不从其他时刻来源补车。抽样核对只用于识别差异，不能替代实际出行查询。

每次按始发日期生成独立新包，不合并玩家数据。停站引用了上游站表未列出的站码时会终止并报告。只有在程序中主动选择 GitHub 才请求网络。

## 开发与测试

- [RailwayDesk](RailwayDesk/)：查询界面、数据包管理、回退与查询测试。
- [RailwayEditor](RailwayEditor/)：草稿、区划与车站、车次、CSV 和 GTFS 转换。
- [Shared](Shared/)：共享 SQLite 校验、快照及独立安装逻辑。

在前面的构建命令完成后，继续运行：

```powershell
foreach ($app in 'RailwayDesk', 'RailwayEditor') {
    $log = Join-Path $out "$app-test.log"
    $p = Start-Process -FilePath "$out/$app.exe" -ArgumentList '--test', ('"' + $log + '"') -PassThru -Wait
    Get-Content $log -Encoding UTF8
    if ($p.ExitCode -ne 0) { throw "$app 测试失败" }
}
```

源码版使用临时数据库、原创示例及模拟 GTFS 测试。依赖特定全国快照或本地 ZIP 的扩展测试仅在具备对应资料时运行。提交问题时请附程序版本、复现步骤和最小示例，避免上传未获授权的数据或个人存档。

## 许可

原创源代码、文档和“海湾夜行线”示例采用 [MIT License](LICENSE)。第三方数据、库和用户作品不因本项目采用 MIT 而改用 MIT。分发时请遵守各自的许可并保留需要的声明。
