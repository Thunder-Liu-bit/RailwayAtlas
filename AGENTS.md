# RailwayAtlas 协作规则

适用于仓库根目录及其子目录。先看 [迁移交接](RailwayAtlas开发状态与迁移交接.md)、[README](README.md) 和 [第三方声明](THIRD_PARTY_NOTICES.md)。涉及移动端时再看 [Web 说明](RailwayWeb/README.md)。交接文档记录当时状态，实际分支、版本与用户新指示优先。

## 开工与沟通

- 默认中文，先说结果、依据和限制。先执行 `pwd`、`git status -sb`、`git log -1 --oneline`。不要硬编码旧机路径，不要覆盖未提交改动。不要把“开发完成”“测试通过”“已上传草稿”和“正式发布”混为一谈。
- 用户重视离线体验、数据真实性和低维护成本。变更数据来源、削减功能、引入新服务或增加长期维护负担前先说明并确认。小任务直接做，避免大量子智能体、重复网络请求和遗留后台任务。
- 仅在当前请求明确授权时推送、打标签、上传、发布、删除或创建定时任务。不得清理历史文件、草稿、标签、用户存档或旧库来“修复”构建。凭据不入库、不写日志。

## 产品定位与工程导航

新人先看[开发入门](docs/DEVELOPMENT.md)、[技术架构](docs/ARCHITECTURE.md)和[贡献说明](CONTRIBUTING.md)。需要在本机启动 Web，可从根目录执行 `node scripts/prepare-dev.mjs --start`。已备齐依赖和成品时可加 `--offline`。

自 v0.2.0 起，[RailwayWeb](https://thunder-liu-bit.github.io/RailwayAtlas/) 是主查询端，RailwayEditor 是 Windows 创作和转换工具。两端沿用同一套 SQLite 运行图格式与维护流程。运行图日期表示列车始发日，查询只反映所选运行图的计划停站。保留个人作品和项目分发数据之间的边界。

### Windows 编辑器与历史查询端

- [RailwayEditor](RailwayEditor/RailwayEditor.csproj) 使用 Windows x64、.NET 10 WPF，独立发布到可写目录。[Workshop](RailwayEditor/Workshop.cs) 管理副本、互斥、备份和发布。[Geography](RailwayEditor/Geography.cs)、[Trips](RailwayEditor/Trips.cs)、[Exchange](RailwayEditor/Exchange.cs)、[ExchangeGtfs](RailwayEditor/ExchangeGtfs.cs) 分别处理区划、车次、CSV 和 GTFS。
- [RailwayDesk](RailwayDesk/RailwayDesk.csproj) 已停止维护和新版分发。保留历史源码、旧版本和已有安装，勿在新安装器、便携包或更新流程中恢复 Desk。它与 Editor 均链接 [Shared/Store.cs](Shared/Store.cs)，共享层变更仍需做兼容验证。
- Editor 默认通过「导出分享包」与 Web 的「导入本地运行图」衔接。只有同目录已有旧 Desk 才走兼容预览。编辑器的「发布运行图」仅写本机，不能隐式上传。当前用户独立安装，与旧版目录、快捷方式及卸载入口分开。

### RailwayWeb 移动查询端

- [RailwayWeb](RailwayWeb/package.json) 使用 Vue 3、TypeScript、Vite 和 sql.js。独立构建、运行，承接移动端和桌面浏览器离线查询，不包含网页编辑器。保留 Editor 制作的本地 `.db` 导入能力。
- [领域类型与格式](RailwayWeb/src/domain.ts) → [只读校验与查询索引](RailwayWeb/src/engine.ts) → [Web Worker](RailwayWeb/src/rail.worker.ts)。Web 独立实现校验逻辑，不链接 C# 的 Store。包管理与切换见 [Library.vue](RailwayWeb/src/Library.vue)、[storage.ts](RailwayWeb/src/storage.ts)、[state.ts](RailwayWeb/src/state.ts)。

## 数据红线

按[数据管线](docs/DATA_PIPELINE.md)复现滚动包，按[数据库字典](docs/DATABASE.md)解释字段。[研究示例](examples/README.md)的统计只反映所选计划运行图。变更数据语义时同时更新示例及其核对基准。涉及论文引用或发行变更时同步检查 [CITATION.cff](CITATION.cff) 和 [CHANGELOG](CHANGELOG.md)。

1. **只有一个列车时刻上游**：[wensimehrp/chinese-railway-gtfs](https://github.com/wensimehrp/chinese-railway-gtfs/releases)。禁止自动合入 RailLive、旧混合库、玩家存档或 12306 搜索结果。RailGo-Parser 是上游工具，不是本项目依赖。12306 仅在必要时少量抽查，优先用已有缓存；不批量请求，不绕过限流。异常只记录、对比、上报，不暗中改表。
2. 官方分发只提供两份运行图，`RailwayData-20261224.db` 固定归档，另一份按 [latest.psd1](installer/latest.psd1) 滚动。改新包要同步核验 `Tag`、`Date`、`Sha256`。这里的摘要对应 **上游 GTFS ZIP**，成品 DB 按对应正式 Release 的 `SHA256SUMS.txt` 校验，固定归档另核原始摘要。不要改历史归档或用未校验的数据替换它。分别记录 Editor 版本、Web 构建提交、上游标签、数据截止日和列车始发日。数据截止取自上游 `feed_info.txt` 的 `feed_version`，与标签日期交叉核对并标在新库说明、选包页、README 和发布说明。不要用日历最后一天推断数据时效或完整性。
3. 独立维护 [registry.json](RailwayEditor/registry.json)，通过 Editor 嵌入。按站码和站名同时匹配，不按站名猜行政区。保留零站城市、省级单位、同名异码站和境外兼容。`formerNames` 只为旧图中实际存在的站码及旧名组合补区划和拼音，不覆盖原站名。发现新站或坐标占位时先核实；正式构建不能带未匹配区划。不要重新引入对 `data/20261228.db` 的运行时依赖。
4. 程序原创代码、文档和虚构示例 MIT；上游 GTFS 为 CC BY 4.0。发布或导出保留来源、发布者、日期、版本、链接、许可、加工及免责声明。不把第三方资料一概标作 MIT。用户作品与内置更新严格隔离。
5. `trip.id` 标识运行实例，`trip.numbers` 是显示号，`stop.number` 表示该站车次。上游未给出换号站时保留完整斜杠串。不得按车次号或同名站直接去重。库内站序从 0 起，跨日用累计分钟；CSV 从 1 起。始发到达与终到发车留空。维护旧版 `user_version=1` 兼容性。
6. 内置库只读；用副本编辑，事务校验后原子发布。保留每草稿 12 份自动备份、手动备份和发布前回退。用户导入/下载独立成包，不合并、不强制切换；预览不写默认选择。禁止对个人数据库跑破坏性测试。

## Web 离线与数据包

- Web 复用本项目已公开的正式 Release 成品。[准备脚本](RailwayWeb/scripts/data.mjs) 校验后按原字节复制并生成 `public/catalog.json`，由 GitHub Pages 同源提供下载。不要手改目录、另建 GTFS 转换流程或把个人包放入静态站点。
- 首次打开让用户选包或导入文件。首包经用户选择、校验并保存后启用。已有活动包时，下载或导入只新增独立副本，显式启用才切换。候选校验或写入失败时保持原包可查，临时回退不改默认选择。
- [Service Worker](RailwayWeb/scripts/sw.js) 只预缓存程序、图标、许可与小型目录，排除 DB。IndexedDB 保存原始库、当前选择及按副本隔离的收藏和历史。应用升级只清理本站旧程序缓存，保留用户资料。浏览器可能回收存储，导出的 DB 不含收藏与历史。
- 离线核心路径不依赖外部 CDN、在线字体或查询服务。保持 [Vite](RailwayWeb/vite.config.ts)、[安装清单](RailwayWeb/public/app.webmanifest)、Worker、WASM 和缓存作用域兼容 Pages 项目子路径。

## 移动界面与交互

- 面向铁路爱好者。有活动包时默认查车站，保留车站、车次、站站、探索、管理五个入口。延续 [铁路蓝样式与深色模式](RailwayWeb/src/style.css) 和 [原创列车插画](RailwayWeb/src/express.svg)。整体改动导航或视觉风格前先与用户确认。
- [结果列表](RailwayWeb/src/Calls.vue) 优先显示车次、本站到发或实际上下车站，列车全程信息另列。用明确的触控操作承接桌面双击和表头排序。返回时保留查询、筛选与滚动位置。
- [详情时间轴](RailwayWeb/src/Detail.vue) 保留站序、逐站号、换号、跨日、停留和累计历时。单站进入只高亮该站，区间进入仅在下车站序大于上车站序时计算历时，直接查车次显示全程。

## 最小验证

按改动范围选择验证。仅改 Web 时跑 Web 验证。修改 `Shared/Store.cs` 需测两个桌面程序。涉及数据库格式、共用数据语义或查询规则时，评估三端兼容性，按受影响的读写路径做跨端回归。纯文档改动核对链接、命令和工作区差异即可。

### Windows 编辑器与历史兼容测试

从仓库根目录用 PowerShell，在全新的可写目录中发布。`dotnet publish` **不会自动附带运行图**。要验证真实查询，在自检前将两份已校验的 `RailwayData-*.db` 放进 `$out/data/`，命令与摘要见 [迁移交接](RailwayAtlas开发状态与迁移交接.md)。

```powershell
$ErrorActionPreference = 'Stop'
$out = Join-Path $PWD ('artifacts\test-' + [guid]::NewGuid().ToString('N'))
$apps = @('RailwayEditor') # 改共享层或验证历史兼容时追加 RailwayDesk，仅限隔离测试目录。
foreach ($app in $apps) {
    dotnet publish "./$app/$app.csproj" -c Release -r win-x64 --self-contained true -o $out
    if ($LASTEXITCODE) { throw "构建失败：$app" }
}
# 在这里按需放入校验过的 DB，再执行下面的循环。
foreach ($app in $apps) {
    $log = Join-Path $out "$app.log"
    $p = Start-Process "$out/$app.exe" -ArgumentList "--test `"$log`"" -WorkingDirectory $out -WindowStyle Hidden -Wait -PassThru
    if ($p.ExitCode -ne 0 -or !(Test-Path $log)) { throw "自检失败：$log" }
    Get-Content $log -Encoding UTF8
}
git diff --check
git status -sb
```

- 检查每份日志的 `OK` 与跳过项；不是 `dotnet test`。无真实包时不得声称验证过全国运行图。变更 GTFS 时用[只读审计脚本](installer/verify_snapshot.py)对原始 ZIP 全量比对，覆盖站序、跨日、去重、换号与缺站异常。编辑器内置示例验证 `V8/N7`、同名“石桥”`NQA → BQA` 跨日 29 分钟；地理回归至少看西昌归凉山、石城归丹东、甘孜零站及老挝旧包迁移。
- 安装相关改动另测仅安装 Editor、独立于旧版、升级不覆盖同名数据、卸载保留个人资料。不要在用户正在使用的安装目录直接试装。

### Web 与跨端回归

从仓库根目录用 Node.js 24，在干净环境按下列顺序执行。先把两份正式 DB 与同版校验表放在独立目录（示例用 `artifacts/web-input/`）。只使用与当前配置一致的快照。依赖已与锁文件匹配时可跳过 `npm ci`。

```powershell
Push-Location ./RailwayWeb -ErrorAction Stop
try {
    npm ci --ignore-scripts --no-audit --no-fund
    if ($LASTEXITCODE) { throw '安装依赖失败' }
    npm run prepare-data -- ../artifacts/web-input
    if ($LASTEXITCODE) { throw '运行图准备失败' }
    npm test
    if ($LASTEXITCODE) { throw '查询测试失败' }
    npm run build
    if ($LASTEXITCODE) { throw '生产构建失败' }
    npm run test:browser
    if ($LASTEXITCODE) { throw '浏览器测试失败' }
} finally { Pop-Location }
```

- [查询测试](RailwayWeb/tests/rail.test.mjs) 读取生成的目录与两份 DB。跨端对照使用同一份库，核对站码、运行实例、站序、累计分钟与记录数，覆盖同名异码、同号多趟、重复经过、零站区划和旧包兼容。
- [浏览器测试](RailwayWeb/tests/browser.mjs) 使用生产 `dist/` 和临时回环服务。核对项目子路径、首启 DB 请求为 0、选一包后为 1、损坏文件拒绝、断网重载后查询及离线本机导入。回归单站高亮和两座“石桥”跨日 29 分钟。
- 改界面后实际查看 `RailwayWeb/test-results/` 截图，覆盖 320、360、390、860 像素宽度及深色模式。检查长站名、候选列表、首末条结果和底栏遮挡。区分浏览器模拟、真机安装、公开站点验收，注明未测项。

## 构建与发布

- [普通 CI](.github/workflows/checks.yml) 在 main 推送和目标为 main 的 PR 上运行。它在临时运行器中构建并测试，不写 Release 或 Pages。涉及存档整理时运行 `python -X utf8 tests/test_archives.py`，文档相对链接在暂存后用 `python -X utf8 tests/check_links.py` 核对。
- **Windows Release** 使用 [build.ps1](installer/build.ps1)、[setup.nsi](installer/setup.nsi) 和 [release.yml](.github/workflows/release.yml)，需要 Python 3 和 NSIS 3 Unicode。该工作流只上传匹配草稿，不会自动公开。核对一个 Editor 安装 EXE、两个内容一致的 Editor 便携包、两份 DB、校验表及下载链接，共 6 个附件。版本来自 Editor 项目文件。目标草稿必须为空且标签、提交和 ID 匹配。不要误用旧机 `artifacts/` 下绑定过期 ID 的临时脚本。
- **GitHub Pages** 使用 [pages.yml](.github/workflows/pages.yml)。输入已公开的 Editor 与运行图正式版标签取得数据，Web 源码来自工作流选定的 Git 引用。构建与测试通过后会**公开部署**，仅在当前请求明确授权更新公开站点时触发。日常验证在本机完成。核对 [静态产物](RailwayWeb/scripts/offline.mjs) 仅包含预期运行图并保留 `notices/`。

## 可选协作工具

仓库内置 [`railwayatlas-archives`](.agents/skills/railwayatlas-archives/SKILL.md)，用于盘点、查重、归档独立副本和指导通过 Editor 转换存档。未经指定不扫描个人目录，默认只读，保留异常文件与伴随日志。运行 `python scripts/package_skill.py` 可单独打包，禁止夹带用户数据库、清单或私有设置。

按需参考 `desktop-to-pwa` 做移动适配与离线验收，`evolve-existing-app` 做已有功能改进，`offline-product-workshop` 做离线数据产品规划，`github-ship` 做已授权的 GitHub 交付。遵循用户指示和本仓库约定。Skill 不增加操作授权，也不作为构建或运行依赖。换机后可直接按仓库文档继续开发。
