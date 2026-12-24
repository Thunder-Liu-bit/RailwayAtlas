# 第三方数据与软件声明 · Third-party notices

RailwayAtlas 是独立开发的项目，与下列上游项目及铁路运营方没有官方合作或背书关系。仓库中的 MIT 许可证不改变第三方材料的授权。

## 中国铁路时刻表 GTFS · China Railway Timetable GTFS

- 发布者与来源：[wensimehrp/chinese-railway-gtfs](https://github.com/wensimehrp/chinese-railway-gtfs) · [数据发布页](https://github.com/wensimehrp/chinese-railway-gtfs/releases)
- GTFS 数据许可：[Creative Commons Attribution 4.0 International（CC BY 4.0）](https://creativecommons.org/licenses/by/4.0/) · [上游许可证及免责声明](https://github.com/wensimehrp/chinese-railway-gtfs/blob/main/LICENSE)
- 使用方式：项目开发中使用过该数据进行时刻整理和导入验证。编辑器适配这一来源的 ZIP，可按始发日期筛选、映射站码、整理跨日时刻和分段车次、去除相同记录、转换为 SQLite，并支持导出 CSV。转换结果不是上游原始文件。
- 按[上游说明](https://github.com/wensimehrp/chinese-railway-gtfs#readme)，运行数据通过 [RailGo-Parser](https://github.com/RailGoApps/Railgo-Parser) 获取，车站坐标来自 [© OpenStreetMap contributors](https://www.openstreetmap.org/copyright)。本站点编辑格式不含经纬度列。若另外再分发 OSM 数据，请遵循其适用的 ODbL 及署名要求。

**v0.1.1 发行版内置快照**：取自 wensimehrp (Jeremy Gao) 发布的 [gtfs-20261223-080106](https://github.com/wensimehrp/chinese-railway-gtfs/releases/tag/gtfs-20261223-080106) 中的 `output_gtfs.zip`，按 2026-12-24 始发日期筛选，提取站名和可用拼音，按上述方式整理并转换为 SQLite。该数据依 CC BY 4.0 分发，不含坐标、本地多源数据库或推测的省市归属。非上游原版，不保证时刻准确、完整或适于实际出行。“海湾夜行线”为本项目虚构示例。

### 分享转换结果时

请在数据包说明或随附文档中填写实际来源版本和日期，保留原有署名、版权声明、许可及免责信息和先前的修改标记，并注明自己的改动。若还合并了其他来源，须分别核对并满足其条件。以下文字可按实际情况填写：

> 本运行图部分使用了 wensimehrp 发布的《中国铁路时刻表 GTFS》（https://github.com/wensimehrp/chinese-railway-gtfs/releases ，版本：____，始发日期：____），该部分依据 CC BY 4.0（https://creativecommons.org/licenses/by/4.0/）提供。使用 RailwayAtlas 转换为 SQLite；另作修改：____。非上游原版，未经上游背书。许可与免责声明：https://github.com/wensimehrp/chinese-railway-gtfs/blob/main/LICENSE 。

## 构建依赖

源码引用 [.NET / WPF](https://github.com/dotnet/wpf)、[Microsoft.Data.Sqlite](https://www.nuget.org/packages/Microsoft.Data.Sqlite/10.0.8)、[SQLitePCLRaw.bundle_e_sqlite3](https://www.nuget.org/packages/SQLitePCLRaw.bundle_e_sqlite3/3.0.3) 和 [SQLite](https://www.sqlite.org/copyright.html)。各组件依其自身许可使用；分发自包含二进制时请保留运行时和依赖所需的许可证及声明。
