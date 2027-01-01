# RailwayAtlas 运行图数据库

一份 `.db` 是一张独立的 SQLite 运行图。先用[研究示例](../examples/README.md)跑一次只读查询，再用本页核对字段和统计口径。研究正式运行图时，请使用 [Release](https://github.com/Thunder-Liu-bit/RailwayAtlas/releases) 中与校验表同版的成品文件。

## 先确认是哪一张图

以下查询可在 SQLite 客户端中对只读打开的库执行。

```sql
PRAGMA user_version;
SELECT * FROM meta;
SELECT name, sql FROM sqlite_master WHERE type = 'table' ORDER BY name;
```

v0.2.0 发布的两份数据库均为 `user_version=1`。软件版本、SQLite 格式版本、上游快照版本和始发日分别记录。正式包的 `meta.date` 是列车**始发日期**，数据截止日取自上游 `feed_info.txt` 中的 `feed_version`。例如固定归档的数据截止于 2026-12-23，收录 2026-12-24 始发的列车。自制作品可以自由填写日期。

同一个 GTFS 压缩包从 Editor 界面导入时，只对包中已有的车站补充区划和拼音。正式快照构建还补齐独立站表。要复现发布版目录站数量，请直接读正式 DB，或按[构建说明](../RailwayAtlas开发状态与迁移交接.md)使用同版源码和输入。固定归档直接解压并核验，保留当年的站表。

## 六张表的关系

```mermaid
erDiagram
    admin_province ||--o{ admin_city : "province"
    admin_city ||--o{ station : "province, city"
    station ||--o{ stop : "code"
    trip ||--|{ stop : "id"
```

`meta` 独立描述整张图。上图包含程序检查的逻辑关系。SQLite 在 `stop` 上声明了两条外键，区划归属、站序连续和时间先后等条件由程序另行校验。

### 来源与区划

| 表 | 字段 | 类型 | 含义与约束 |
| --- | --- | --- | --- |
| `meta` | `title` | TEXT | 全表恰好一行，标题非空 |
| `meta` | `author` | TEXT | 发布者或创作者 |
| `meta` | `version` | TEXT | 数据版本，正式包形如 `GitHub gtfs-20270101-094007` |
| `meta` | `description` | TEXT | 简介、来源、许可和加工说明。历史包的写法可能不同 |
| `meta` | `date` | TEXT | 正式包采用 `yyyyMMdd`，自制包可填其他文本 |
| `admin_province` | `province` | TEXT | 主键，省级或同级单位，允许没有下属城市 |
| `admin_city` | `province`, `city` | TEXT | 两列组成主键，允许城市没有车站 |
| `station` | `code` | TEXT | 主键，站码非空，校验时还会排除大小写冲突 |
| `station` | `name` | TEXT | 站名非空，同名站可有不同站码 |
| `station` | `py`, `short` | TEXT | 全拼、简拼，允许空字符串。检索时注意大小写 |
| `station` | `province`, `city` | TEXT | 两列一起关联行政区。库中没有坐标或边界数据 |

站码按文本保留。元旦图中济南西的 `JGK` 和 `EII` 各有记录。归档图中的 `FAS` 名为福安，元旦图中名为福安南。按名称合并会丢掉同名异码信息，跨图只按代码比较也可能忽略名称变化。跨版本分析前请核对代码、名称、城市和数据来源。

### 列车和停站

| 表 | 字段 | 类型 | 含义与约束 |
| --- | --- | --- | --- |
| `trip` | `id` | TEXT | 主键，本库内的运行实例编号，保留前导零 |
| `trip` | `numbers` | TEXT | 全程显示号，如 `V8/N7`。允许不同运行实例同号 |
| `trip` | `kind` | TEXT | 类型标签，正式转换取显示号首字符，个人作品可以自行定义 |
| `stop` | `id` | TEXT | 外键，指向 `trip.id` |
| `stop` | `seq` | INTEGER | 与 `id` 组成主键。同一实例从 0 起连续递增 |
| `stop` | `code` | TEXT | 外键，指向 `station.code`。同一实例可多次经过同站 |
| `stop` | `arr`, `dep` | INTEGER | 到达、发车的累计分钟。首站到达、末站发车为 SQL `NULL` |
| `stop` | `number` | TEXT | 该站使用的车次号。缺少逐站换号证据时保留斜杠全号 |

每趟至少两站。按站序读 `stop.number`，按斜杠拆分、按首次出现保留各号码，再用斜杠连接，应与 `trip.numbers` 一致。v0.2.0 两份上游快照均无逐站换号表，不能从斜杠推断具体换号站。

在同一库里，`COUNT(*) FROM trip` 数运行实例，`COUNT(*) FROM stop` 数停站记录。统计一个站的停靠列车趟数用 `COUNT(DISTINCT id)`。跨图没有长期稳定的运行实例主键，合并结果表时建议带上文件 SHA-256 与始发日。

## 从时间和站序还原区间

时间以始发日 00:00 为零点，沿站序非递减。以整数分钟 `m` 为例，SQLite 中 `m / 1440` 是偏移天数，`(m % 1440) / 60` 是小时，`m % 60` 是分钟。00:00 的数值可以为 0，与空值含义不同。计算历时应直接相减，显示钟点时再取余。

以下查询用于 Editor 导出的[海湾夜行线](../RailwayEditor/CSV示例/)。

```sql
SELECT t.numbers, a.seq, a.number, a.dep, b.seq, b.number, b.arr,
       b.arr - a.dep AS ride_minutes
FROM trip AS t
JOIN stop AS a ON a.id = t.id
JOIN stop AS b ON b.id = t.id AND b.seq > a.seq
WHERE a.code = 'NQA' AND b.code = 'BQA'
ORDER BY t.id, a.seq, b.seq;
```

两座石桥的库内站序为 1 和 2。`V8` 从 NQA 于 23:43 发车，累计 1,423 分钟。`N7` 在次日 00:12 抵达 BQA，累计 1,452 分钟。两者相差 **29 分钟**。交换站码后没有结果。遇到重复经过同站的列车，查询会保留全部符合方向的站序组合。

[CSV 交换格式](editor.md)的站序与运行日均从 1 起，库内站序与日偏移从 0 起。例如次日 00:12 在 CSV 中填 `2,00:12`，在库中保存为 `1452`。

## 兼容性与使用边界

- 部分旧版 `user_version=1` 库缺少 `admin_province` 或 `meta` 的附加字段。Editor 在工作副本中补列并迁移旧版「境外／老挝」归属。Web 对旧包只读兼容。请保留旧包原件。
- [建表与副本迁移](../RailwayEditor/Workshop.cs)、[桌面校验](../Shared/Store.cs)、[Web 只读校验](../RailwayWeb/src/engine.ts)和 [GTFS 转换](../RailwayEditor/ExchangeGtfs.cs)是核对实现的入口。用 Editor 编辑、检查并导出副本，避免直接修改内置包或把工作草稿当作成品。
- 每张图只刻画特定始发日的计划停站。查询自然日到发量需要多张始发图并按偏移日筛选。库中没有实际客流、座位、停运、售票或上下客许可字段。分享正式图的分析结果请保留[数据署名与许可](../THIRD_PARTY_NOTICES.md)。
