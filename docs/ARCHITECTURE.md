# RailwayAtlas 技术架构

[开发环境](DEVELOPMENT.md) · [数据库字典](DATABASE.md) · [运行图制作与核验](DATA_PIPELINE.md) · [研究示例](../examples/README.md)

**两个程序通过一份 SQLite 文件协作。** Windows 上的 RailwayEditor 负责创作和转换，浏览器里的 RailwayWeb 负责离线查询。拿到一份可用的 `.db` 后，读者无需启动 Editor、搭建数据库服务器或开通云账号。

```mermaid
flowchart TD
    GTFS["已校验的上游 GTFS ZIP"] --> Editor["RailwayEditor · .NET 10 / WPF"]
    Registry["内嵌站表 registry.json"] --> Editor
    Editor -->|指定始发日构建| Rolling["滚动运行图"]
    Archive["固定归档"] -->|解压核验| Release["GitHub Release"]
    Rolling -->|逐站核验| Release
    Release -->|两份 DB 和校验表| Pages["GitHub Pages"]
    Web["RailwayWeb 源码"] -->|Vite 构建| Pages
    Pages -->|程序和下载目录| UI["Vue 页面"]
    Pages -->|用户选择下载| Pack["候选运行图"]
    Editor -->|个人作品导出| File["本地分享包"]
    File -->|用户选择导入| Pack
    Pack -->|只读校验| Worker["Web Worker · sql.js 与查询索引"]
    Pack -->|校验后保存| IDB["IndexedDB"]
    IDB -->|重开时读取| Pack
    UI -->|查询请求| Worker
    Worker -->|结果| UI
```

图中 Release 与 Pages 的箭头表示文件流向。两个发布工作流各自手动触发。个人作品从文件选择器进入浏览器，查询过程无需上传。Editor 中的「发布运行图」只在本机生成或更新创作包。

## Editor 怎样保护原件

1. [主窗口](../RailwayEditor/MainWindow.xaml.cs) 区分内置、创作、导入、GTFS、草稿和备份。[Workshop.Create](../RailwayEditor/Workshop.cs) 把选中的库复制到可写的 `workspace/`，可选择只继承区划和车站。兼容旧库的元数据补列和境外区划迁移也在副本中执行。草稿通过文件锁防止并发编辑。
2. [区划与车站](../RailwayEditor/Geography.cs)、[车次与时刻](../RailwayEditor/Trips.cs) 和 [CSV 交换](../RailwayEditor/Exchange.cs) 编辑工作副本。草稿允许暂存未完成的编排。每份草稿保留最近 12 份自动备份，手动备份单独保存。详见[目录和 CSV 格式](editor.md)。
3. [Store](../Shared/Store.cs) 用 SQLite 备份接口取得含已提交更改的快照，先写目标目录下的临时文件。导出分享包或发布前要通过完整校验，再移动到新路径。更新已关联的创作包时，Workshop 还会加锁、比对原件指纹、留存原件备份，最后原子替换。发现外部修改时可另发新包。

WPF 工程通过 Microsoft.Data.Sqlite 操作文件，运行目录需要可写。`Shared/Store.cs` 由 Editor 和历史 [RailwayDesk](../RailwayDesk/RailwayDesk.csproj) 共同编译。Desk 已停止新版分发，同目录已有 Desk 时仍能兼容预览。通常可在 Editor 导出分享包后到 Web 导入。

## 浏览器怎样启用一张图

[Library.vue](../RailwayWeb/src/Library.vue) 接收用户的下载、导入或启用操作。[state.ts](../RailwayWeb/src/state.ts) 的 `usePack` 和 `install` 决定何时切换。

1. **取文件。** [storage.ts](../RailwayWeb/src/storage.ts) 按目录校验下载长度和 SHA-256。导入本地文件时自己计算摘要，供后续检测副本变化。本地计算的摘要本身不能证明文件来源。
2. **独立试读。** 检查 SQLite 文件头，启动一个新的 `Rail` 和 [Web Worker](../RailwayWeb/src/rail.worker.ts)。Worker 通过随站点分发的 WebAssembly 加载 sql.js。[readPack](../RailwayWeb/src/engine.ts) 打开只读查询模式，检查版本、完整性、引用、站序、累计分钟和换号，生成索引后关闭 SQLite 连接。旧 Worker 在此期间继续持有当前索引。
3. **保存副本。** 每份新文件都分配独立 ID，即使内容相同。新副本的原始字节和摘要等信息在一次 IndexedDB 写事务中保存。首份包同时写入默认选择。已有活动包时仅增加副本，用户显式启用才切换。
4. **切换或回退。** 只有成功启用才关闭旧 Worker、替换目录与偏好并返回车站页。校验失败或写入失败时丢弃候选 Worker。重新打开应用时先复核上次所选副本的摘要和内容，损坏时尝试临时打开其他可用副本，保留原默认选择。

| 存储位置 | 保存内容 | 生命周期 |
| --- | --- | --- |
| Cache Storage | 程序、安装清单、图标、WASM、许可、`catalog.json` | [Service Worker](../RailwayWeb/scripts/sw.js) 按作用域和构建版本隔离缓存，激活时仅清理同作用域的旧程序缓存 |
| IndexedDB | `db:<id>` 原件、`info:<id>` 包资料、`active` 默认选择、`prefs:<id>` 收藏和历史 | 按站点来源和路径隔离。程序更新保留它们，清除站点数据或系统回收空间可能丢失 |
| Worker 内存 | 当前图的运行实例、逐站时刻和按站码组织的停站索引 | 终止 Worker 后释放，重启应用或切换时从文件重建 |

离线查询依靠缓存的程序和已保存的数据库。首次启动不自动下载 DB。「刷新目录」绕过程序缓存请求最新目录，不会替换已安装的文件。个人资料只留在浏览器，导出的 DB 不含收藏和历史。浏览器与主屏幕应用可能分开存储，请另存个人原件。

## 跟踪一次站站查询

用[海湾夜行线](../RailwayEditor/CSV示例/)的两座「石桥」测试。先指定上车站 `NQA`、下车站 `BQA`，勾选「严格指定两站」。

1. [StationInput.vue](../RailwayWeb/src/StationInput.vue) 展示候选，用户选择后按电报码识别车站。[Calls.vue](../RailwayWeb/src/Calls.vue) 负责同城扩展、严格模式和角色过滤，向 `query('direct', { from: ['NQA'], to: ['BQA'] })` 传递实际要查的站码集合。
2. [domain.ts](../RailwayWeb/src/domain.ts) 的 `Requests` 定义消息和返回类型。`Rail.ask` 按请求编号配对异步响应。Worker 在上车站索引中找到运行实例和站序 `i`，只查同一实例中 `j > i` 的下车站。重复经过同一站时，每个符合条件的站序组合都保留。
3. 结果携带运行实例摘要和实际上下车站序。点击后，[Detail.vue](../RailwayWeb/src/Detail.vue) 按 `trip.id` 取全程。上车发车 23:43 为 1,423 分钟，下车到达次日 00:12 为 1,452 分钟，相减得到 29 分钟。单站入口传 `i = j`，仅高亮本站。直接查车次不传区间。

把解析和查找放在 Worker 中能减少主线程阻塞。代价是打开文件时需要建立内存索引，切换期间新旧两份索引可能同时存在。增加大字段或扩大数据规模时，要在移动设备上检查首次打开耗时、峰值内存和失败后的原图可用性。

## 按改动找入口

| 改动 | 先读 | 验证重点 |
| --- | --- | --- |
| 调整查询条件或结果展示 | [搜索](../RailwayWeb/src/Search.vue)、[结果](../RailwayWeb/src/Calls.vue)、[探索](../RailwayWeb/src/Explore.vue)、[导航](../RailwayWeb/src/App.vue) | 保留同名异码、同号多趟、返回后的筛选与滚动位置 |
| 新增查询类型 | [请求定义](../RailwayWeb/src/domain.ts)、[索引与查询](../RailwayWeb/src/engine.ts)、[查询测试](../RailwayWeb/tests/rail.test.mjs) | 对同一 DB 用独立 SQL 核对实例 ID、站序和时刻 |
| 调整离线资源或部署路径 | [Vite](../RailwayWeb/vite.config.ts)、[安装清单](../RailwayWeb/public/app.webmanifest)、[静态产物脚本](../RailwayWeb/scripts/offline.mjs)、[浏览器测试](../RailwayWeb/tests/browser.mjs) | 用生产构建测试项目子路径、断网重载、离线导入和旧副本保留 |
| 修改格式或校验规则 | [数据库字典](DATABASE.md)、[Store](../Shared/Store.cs)、[Web 读取器](../RailwayWeb/src/engine.ts) | C# 和 TypeScript 分别实现校验，需对照同一份新旧库。改共享层时还要验证旧 Desk |
| 更新项目分发数据 | [数据管线](DATA_PIPELINE.md)、[GTFS 转换](../RailwayEditor/ExchangeGtfs.cs)、[Web 准备脚本](../RailwayWeb/scripts/data.mjs) | 查清差异来自上游、站表、转换还是分发，保留固定归档和个人作品 |
