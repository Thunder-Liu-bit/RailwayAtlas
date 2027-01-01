# 铁道图志变更记录

## main · 未发版

- 补充中英文入口、开发指南、架构、SQLite 字典、数据复现和引用说明。
- 增加本地开发准备命令、只读 SQL、Python 双图报告和可选 NetworkX 示例。
- 随源码提供运行图存档整理 Skill、独立打包命令与回归测试。
- 加入贡献指南、Issue 和 PR 模板，以及独立于发行和部署的自动检查。

## [v0.2.0](https://github.com/Thunder-Liu-bit/RailwayAtlas/releases/tag/v0.2.0) · 2027-01-01

- RailwayWeb 接续查询端，支持安装到主屏幕、离线使用、独立下载与导入、自制图查询、收藏和历史。
- RailwayEditor 独立安装与便携分发。保留旧 Desk 的兼容预览，停止新版 Desk 分发。
- 固定归档 2026-12-24 始发图，滚动包更新至 2027-01-01 始发图，含 13,281 趟列车、121,211 条停站。新增 20 个目录站码并兼容旧名。
- 构建时从源 ZIP 独立核对记录，Web 直接复用正式 DB。

## [v0.1.2](https://github.com/Thunder-Liu-bit/RailwayAtlas/releases/tag/v0.1.2) · 2026-12-24

采用单一 GTFS 时间表来源和独立站表，分发 2026-12-24 及 2026-12-28 两张图。前者成为固定归档。Windows 发行版包含 Desk 与 Editor。

## [v0.1.0](https://github.com/Thunder-Liu-bit/RailwayAtlas/releases/tag/v0.1.0) · 2026-12-24

首次正式发布 Windows 离线查询端和运行图工坊，提供虚构的跨日运行图示例。

本记录按正式 Release 列出历史版本。数据日期代表列车始发日，软件发布日期单独记录。
