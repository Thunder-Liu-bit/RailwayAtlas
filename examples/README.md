# 从一张运行图开始研究

这里的 SQL 和 Python 只读取本地运行图。准备好数据后可以断网操作。主示例只用 Python 3.10+ 标准库中的 SQLite，无需安装 Editor、Node.js 或 Python 第三方包。

## 先跑一次报告

1. 从 [v0.2.0 Release](https://github.com/Thunder-Liu-bit/RailwayAtlas/releases/tag/v0.2.0) 下载 `RailwayData-20270101.db`、`RailwayData-20261224.db` 和 `SHA256SUMS.txt`，放在仓库根目录的 `artifacts/web-input/`。目录可自行创建。
2. 按[交接说明](../RailwayAtlas开发状态与迁移交接.md)核对两份成品的 SHA-256，也可以在 PowerShell 中用 `Get-FileHash artifacts/web-input/*.db` 与校验表逐个比对。上游 ZIP 的摘要只适用于压缩包。
3. 在仓库根目录运行下列命令。第二条会为两图分别生成报告，再给出指标差值和停站表中的站码交集、差集。

```sh
python -X utf8 examples/python/report.py artifacts/web-input/RailwayData-20270101.db
python -X utf8 examples/python/report.py artifacts/web-input/RailwayData-20270101.db --compare artifacts/web-input/RailwayData-20261224.db --check
```

输出差值按「第一份图减去 `--compare` 指定的图」计算。[report.py](python/report.py) 用 `mode=ro` 打开数据库，读取下面的 SQL，显示重点结果和两份输入各自的 SHA-256。`--check` 将汇总值与原表计数对照，对匹配 v0.2.0 成品摘要的文件另校验已知统计结果。发生差异时命令返回非零状态。其他六表运行图只检查内部汇总一致性，仍需自行核对来源。

## 六个可单独运行的查询

每个文件只含一条查询。可在 SQLite 图形客户端以只读模式打开数据库，粘贴所需的 SQL。若已安装 SQLite 命令行，也可以这样运行。

```sh
sqlite3 -readonly -header -column artifacts/web-input/RailwayData-20270101.db ".read examples/sql/station_days.sql"
```

| 问题 | SQL | 怎么读结果 |
| --- | --- | --- |
| 哪个站停靠的列车最多？ | [stations.sql](sql/stations.sql) | 按站码计算趟数 `trips`，同一实例重复经过会产生多条 `calls`。包括零停站的目录站 |
| 省内有多少市和站有计划停靠？ | [coverage.sql](sql/coverage.sql) | `served_cities / cities` 和 `served_stations / stations` 分别以库内地级或同级区划、目录站为分母。无分母时覆盖率无定义 |
| 全程历时最长的列车是哪趟？ | [longest.sql](sql/longest.sql) | 按终到累计分钟减始发累计分钟排序，含中途停留，保留前十 |
| 夜间始发的列车有多少会跨日？ | [night.sql](sql/night.sql) | 本例将 22:00 至次日 06:00 定义为夜间，含起点不含终点。`both` 是夜间始发且跨日的实例数 |
| 北京站的停靠记录属于哪天？ | [station_days.sql](sql/station_days.sql) | 按到达日分组，始发站改用发车日。修改 `BJP` 就能换站 |
| 哪些城市间有直达列车？ | [city_edges.sql](sql/city_edges.sql) | 按省市二元组识别城市，统计有向城市对的运行实例数。只要同一趟先停 A 市、后停 B 市即计入，排除同城 |

### v0.2.0 可复现结果

| 指标 | 2026-12-24 始发 | 2027-01-01 始发 |
| --- | ---: | ---: |
| 列车 / 停站记录 | 10,325 / 98,119 | 13,281 / 121,211 |
| 目录站 / 有停站的站码 | 3,890 / 3,296 | 3,910 / 3,323 |
| 广州南 IZQ 停靠趟数 | 784 | 983 |
| 目录市 / 有停站的市 | 372 / 345 | 372 / 346 |
| 最长全程 V546/V547 | 5,005 分钟 | 4,974 分钟 |
| 夜间始发 / 跨日 / 两者兼有 | 241 / 933 / 82 | 508 / 1,074 / 105 |
| 北京 BJP 当日 / 次日 / 第三日记录 | 117 / 30 / 4 | 152 / 39 / 3 |
| 有向城市直达关系 | 34,699 | 36,281 |

**如何解释北京站的 194 条记录？** 元旦图里有 152 条落在 1 月 1 日、39 条在 1 月 2 日、3 条在 1 月 3 日。若要研究 1 月 1 日这个自然日，还需补齐此前始发、当日在北京停靠的列车，再按实际偏移日筛选。分析到达和发车事件时应分别使用 `arr` 和 `dep`。

**两张图能说明什么变化？** 元旦图比归档图多 2,956 趟。按停站表统计，两图共有 3,276 个站码，47 个仅见于元旦图，20 个仅见于归档图。两图的始发日、上游快照版本和站表均不同。这些差额不能直接解释为真实增开、停运、新增车站或撤站。跨日与换号的逐站计算见[数据库字典](../docs/DATABASE.md)。

## 可选的 NetworkX 研究

仅 [city_network.py](python/city_network.py) 依赖 NetworkX 3。已有依赖时可离线运行。首次安装可在独立 Python 虚拟环境中执行 `python -m pip install "networkx>=3,<4"`。

```sh
python -B -X utf8 examples/python/city_network.py artifacts/web-input/RailwayData-20270101.db
```

脚本构建有向图 `DiGraph`。元旦图共有 372 个节点、36,281 条有向边、26 个孤立节点。北京有 273 个不同的直达目的地。节点按 `(province, city)` 标识，保留零站市。边属性 `trips` 记录该方向的列车趟数。同一趟即使有多个上车站或下车站，也只给每个方向贡献一次。这个连通关系只依据计划停站顺序，无法据此判断物理线路相邻、实际座位供给或乘客能否购票。

## 使用或引用

请记录所用的 Release、文件名、SHA-256、上游版本、始发日与统计定义。上述时刻出自 Jeremy Gao（wensimehrp）发布的 Chinese Railway GTFS [gtfs-20261223-080106](https://github.com/wensimehrp/chinese-railway-gtfs/releases/tag/gtfs-20261223-080106) 和 [gtfs-20270101-094007](https://github.com/wensimehrp/chinese-railway-gtfs/releases/tag/gtfs-20270101-094007)，适用 [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)。RailwayAtlas 按始发日筛选、规范站码、处理跨日和换号、去重、补充独立站表并转为 SQLite。分析时另行聚合，结论仅适用于所选计划运行图。详见[署名和免责声明](../THIRD_PARTY_NOTICES.md)。
