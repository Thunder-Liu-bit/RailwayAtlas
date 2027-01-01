# 第三方数据与软件声明 · Third-party notices

RailwayAtlas 是独立开发的项目，与下列上游项目及铁路运营方没有官方合作或背书关系。仓库中的 MIT 许可证不改变第三方材料的授权。

## 中国铁路时刻表 GTFS · China Railway Timetable GTFS

- 发布者与来源：[wensimehrp/chinese-railway-gtfs](https://github.com/wensimehrp/chinese-railway-gtfs) · [数据发布页](https://github.com/wensimehrp/chinese-railway-gtfs/releases)
- GTFS 数据许可：[Creative Commons Attribution 4.0 International（CC BY 4.0）](https://creativecommons.org/licenses/by/4.0/) · [上游许可证及免责声明](https://github.com/wensimehrp/chinese-railway-gtfs/blob/main/LICENSE)
- 使用方式：项目开发中使用过该数据进行时刻整理和导入验证。编辑器适配这一来源的 ZIP，可按始发日期筛选、映射站码、整理跨日时刻和分段车次、去除相同记录、转换为 SQLite，并支持导出 CSV。转换结果不是上游原始文件。
- 按[上游说明](https://github.com/wensimehrp/chinese-railway-gtfs#readme)，运行数据通过 [RailGo-Parser](https://github.com/RailGoApps/Railgo-Parser) 获取，车站坐标来自 [© OpenStreetMap contributors](https://www.openstreetmap.org/copyright)。本站点编辑格式不含经纬度列。若另外再分发 OSM 数据，请遵循其适用的 ODbL 及署名要求。

### v0.2.0 随附的两份运行图

车次、停站、时刻和车次号均来自 wensimehrp (Jeremy Gao) 发布的《China Railway Timetable GTFS》各版 `output_gtfs.zip`，按 CC BY 4.0 分发。数据截止日使用 `feed_info.txt` 中的版本日期。

| 文件 | 上游快照 | 数据截止 | 始发日期 |
| --- | --- | --- | --- |
| RailwayData-20270101.db | [gtfs-20270101-094007](https://github.com/wensimehrp/chinese-railway-gtfs/releases/tag/gtfs-20270101-094007) | 2027-01-01 | 2027-01-01 |
| RailwayData-20261224.db | [gtfs-20261223-080106](https://github.com/wensimehrp/chinese-railway-gtfs/releases/tag/gtfs-20261223-080106) | 2026-12-23 | 2026-12-24 |

RailwayAtlas 按始发日筛选，规范站码，整理跨日与分段车次，去除重复记录，补充车站目录、拼音和行政区划，转为 SQLite。缺少逐站换号证据时保留线路全号。以上文件经过加工，未经上游背书，不保证时刻准确、完整或适于实际出行。

**车站与区划**：RailwayAtlas 单独维护站名、电报码、拼音及地级归属，参考铁路站名目录、上述 GTFS 站点、[DataV GeoAtlas](https://datav.aliyun.com/portal/school/atlas/area_selector)、[行政区划代码](https://github.com/modood/Administrative-divisions-of-China)和 [listenzcc 车站地址资料](https://github.com/listenzcc/China-rail-way-stations-data) 进行位置匹配与人工订正。不包含地图、边界或站点坐标。12306 样本仅用于抽查，不合入车次数据。“海湾夜行线”为本项目虚构示例。

新版站表还参考了[衡港铁路开通报道](https://www.chinanews.com/sh/2026/12-28/10756115.shtml)、[山东省政府](http://www.shandong.gov.cn/art/2026/11/26/art_97564_801780.html)、[阿拉善左旗政府](https://www.alszq.gov.cn/art/2025/2/21/art_2069_520771.html)和[梧州市交通运输局](http://jtj.wuzhou.gov.cn/ztzl/zwdt/gzdt/t27501129.shtml)的线路与站址资料，仅用于区划核对。

### 分享转换结果时

请在数据包说明或随附文档中填写实际来源版本和日期，保留原有署名、版权声明、许可及免责信息和先前的修改标记，并注明自己的改动。若还合并了其他来源，须分别核对并满足其条件。以下文字可按实际情况填写：

> 本运行图部分使用了 wensimehrp 发布的《中国铁路时刻表 GTFS》（https://github.com/wensimehrp/chinese-railway-gtfs/releases ，版本：____，始发日期：____），该部分依据 CC BY 4.0（https://creativecommons.org/licenses/by/4.0/）提供。使用 RailwayAtlas 转换为 SQLite；另作修改：____。非上游原版，未经上游背书。许可与免责声明：https://github.com/wensimehrp/chinese-railway-gtfs/blob/main/LICENSE 。

## 构建依赖

源码引用 [.NET / WPF](https://github.com/dotnet/wpf)、[Microsoft.Data.Sqlite](https://www.nuget.org/packages/Microsoft.Data.Sqlite/10.0.8)、[SQLitePCLRaw.bundle_e_sqlite3](https://www.nuget.org/packages/SQLitePCLRaw.bundle_e_sqlite3/3.0.3) 和 [SQLite](https://www.sqlite.org/copyright.html)。各组件依其自身许可使用；分发自包含二进制时请保留运行时和依赖所需的许可证及声明。

### RailwayWeb

移动查询端使用 [Vue](https://vuejs.org/)（MIT）、[sql.js](https://github.com/sql-js/sql.js)（MIT，包含 SQLite WebAssembly）及 [Lucide](https://lucide.dev/) 图标（ISC，部分图标适用 MIT）。网页版随附 `notices/licenses.txt` 和 `notices/data.txt`，可在运行图管理的“数据来源与开源许可”中查看。下载的正式运行图沿用对应 RailwayAtlas Release 的文件及署名，用户导入包保留各自的权利声明。
