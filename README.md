# 铁道图志 · RailwayAtlas

**[打开离线时刻表](https://thunder-liu-bit.github.io/RailwayAtlas/)　·　[下载 Windows 编辑器](https://github.com/Thunder-Liu-bit/RailwayAtlas/releases/latest/download/RailwayEditor-Setup-x64.exe)　·　[下载 2027-01-01 运行图](https://github.com/Thunder-Liu-bit/RailwayAtlas/releases/download/v0.2.0/RailwayData-20270101.db)**

在手机上查一座车站的全部停靠列车，沿时间轴看一趟夜车如何跨日、换号。也可以在电脑上编一张自己的运行图，把一个 `.db` 文件发给朋友，双方都能离线查询。

![铁道图志手机界面，车站查询、跨日换号时间轴和深色模式下的运行图选择](docs/railway-web.png)

## 第一次使用

1. 用浏览器[打开铁道图志](https://thunder-liu-bit.github.io/RailwayAtlas/)。想像应用一样使用，可以先添加到主屏幕，再从图标启动。iPhone 用 Safari 的分享菜单，Android 用浏览器的安装选项。
2. 选择一张**按列车始发日**标注的运行图，点「下载并启用」。手头已有存档可直接「导入本地运行图」。首次打开不会自动下载数据库。
3. 等底部显示「离线可用」，就能断网重开。试着输入 `北京`、`beijing` 或 `BJP`，选择车站后按始发、经过、终到筛选。点车次可看到本站在全程中的位置。

| 入口 | 可以做什么 |
| --- | --- |
| 车站 | 按站名、全拼、简拼或电报码查站，按本站时刻或全程历时排序 |
| 车次 | 按完整车次或分段号码查看逐站到发、停留、跨日和累计历时 |
| 站站 | 查直达列车，选择同城车站范围或严格指定两站，查看实际上下车站和区间历时 |
| 探索 | 按省市找站，查看列车排行和本张图的收藏 |
| 管理 | 刷新目录，下载、导入、启用或导出独立的运行图，查看来源和校验值 |

已有运行图时，新下载或导入的文件会另存一份，在「管理」中点「启用」才切换。运行图、收藏和历史留在本机，查询无需上传数据库。浏览器可能回收存储空间，网页和主屏幕应用也可能使用不同的存储。请另存个人作品，导出的原始 `.db` 不含收藏与历史。

## 当前运行图

**数据截止 2027-01-01**，按上游 `feed_version` 记录。该快照在北京时间 2027-01-01 17:40 发布。每个文件只包含一个始发日，跨日列车仍属于出发那一天。

| 下载 | 数据截止 | 列车始发日 | 列车 | 停站记录 | 目录站 |
| --- | --- | --- | ---: | ---: | ---: |
| [最新 .db](https://github.com/Thunder-Liu-bit/RailwayAtlas/releases/download/v0.2.0/RailwayData-20270101.db) | 2027-01-01 | 2027-01-01 | 13,281 | 121,211 | 3,910 |
| [固定归档 .db](https://github.com/Thunder-Liu-bit/RailwayAtlas/releases/download/v0.2.0/RailwayData-20261224.db) | 2026-12-23 | 2026-12-24 | 10,325 | 98,119 | 3,890 |

目录站包括当天没有列车停靠的站。最新包中有 3,323 座车站实际出现在停站表中，1,074 趟列车跨日。两包均可直接导入网页版或编辑器。[下载 SHA-256 校验表](https://github.com/Thunder-Liu-bit/RailwayAtlas/releases/download/v0.2.0/SHA256SUMS.txt)

> 这里只展示所选运行图的计划停站。始发日不能推算其他日期是否开行，也无法判断上下客许可、正晚点或余票。实际出行请以铁路运营方公布的信息为准。

## 在 Windows 上制作存档

从 v0.2.0 起，查询由 RailwayWeb 接续，Windows 查询端 RailwayDesk 停止维护和新版本分发。[历史版本](https://github.com/Thunder-Liu-bit/RailwayAtlas/releases/tag/v0.1.2)和源码保留。**RailwayEditor 运行图工坊继续独立发布**，支持空白创作、复制已有图、编排时刻、途中换号、生成返程、CSV 交换与 GTFS 转换。

| Windows x64 | 使用方法 |
| --- | --- |
| [Editor 安装包](https://github.com/Thunder-Liu-bit/RailwayAtlas/releases/latest/download/RailwayEditor-Setup-x64.exe) | 当前用户安装，新目录与旧版分开，保留原有安装和资料 |
| [便携 ZIP](https://github.com/Thunder-Liu-bit/RailwayAtlas/releases/latest/download/RailwayEditor-Portable-x64.zip) 或 [TAR.GZ](https://github.com/Thunder-Liu-bit/RailwayAtlas/releases/latest/download/RailwayEditor-Portable-x64.tar.gz) | 两种格式内容相同，完整解压到可写目录，运行 `RailwayEditor.exe` |

安装包和便携包都带 .NET 运行环境、两张运行图与 CSV 示例。GitHub 的 Source code 仅包含源码。要继续编辑旧作品，在旧版导出分享包，再到新版「导入本地包」并「完整复制」。旧目录中的草稿和备份不会自动搬迁。

### 用「海湾夜行线」试一次

1. 在 Editor 选择「新建空白世界」→「CSV 交换」→「导入并预览」→「完整运行图」，选择随附的 [CSV示例](RailwayEditor/CSV示例/) 文件夹。
2. 在「车次与时刻」打开 `V8/N7`。列车从海风出发，沿途经过两座都叫石桥的站。确认后点「检查」，再到「运行图信息」点「导出分享包」。
3. 把导出的 `.db` 传到手机，从「管理」导入并启用。查 `V8` 或 `N7` 都能找到它。在「站站」中指定 `NQA` 到 `BQA`，勾选「严格指定两站」，从 23:43 到次日 00:12 正好 **29 分钟**。

编辑写入 `workspace/` 下的草稿。每份草稿保留最近 12 份自动备份，`Ctrl+S` 可另建手动备份。「发布运行图」只写入本机创作目录。分享文件前请保留来源、许可和改动说明。[CSV 字段和备份目录](docs/editor.md)

### 制作其他日期的图

在 Editor 中选择「GitHub / 本地 GTFS」，从[上游发布页](https://github.com/wensimehrp/chinese-railway-gtfs/releases)选版本或打开已下载的 `output_gtfs.zip`，再按始发日转换。日历边缘可能只列出少数列车。每次转换独立保存，已有图和个人作品不会被合并。

## 数据与开发

列车、停站、时刻和车次号只取自 Jeremy Gao（wensimehrp）的 [Chinese Railway GTFS](https://github.com/wensimehrp/chinese-railway-gtfs)，按 [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) 使用。RailwayAtlas 按日筛选、映射站码、处理跨日和换号、去除完全重复的记录并转为 SQLite。没有逐站换号信息时显示完整斜杠车次。独立站表补充拼音和行政区划。项目与铁路运营方无隶属关系。

- [RailwayWeb 构建与离线测试](RailwayWeb/README.md) 使用 Node.js 24、Vue、TypeScript、Vite 和 sql.js。
- [Editor 构建、数据核验与发布](RailwayAtlas开发状态与迁移交接.md) 使用 .NET 10 WPF 和 SQLite。提交问题时请附软件版本、运行图版本和最小复现步骤，避免上传个人存档。
- [第三方声明与署名模板](THIRD_PARTY_NOTICES.md) · [MIT 许可](LICENSE) 适用于原创代码、文档和虚构示例。第三方数据、依赖和用户作品各自保留原许可。
