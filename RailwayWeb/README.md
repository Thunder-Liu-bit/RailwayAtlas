# 铁道图志 · RailwayWeb

面向手机的离线时刻表。启动后默认查车站。可用全拼、简拼、站名、电报码搜索，也可以按省市找站。车次页显示完整停站时间轴，站站页支持同城扩展、严格两站及上下车角色筛选。探索页包含全车次排行和当前运行图的收藏。

## 在手机上使用

1. 打开[铁道图志](https://thunder-liu-bit.github.io/RailwayAtlas/)。iPhone 在 Safari 分享菜单中选择“添加到主屏幕”，Android 从浏览器菜单安装。部分浏览器会隔离网页和主屏幕应用的存储空间，建议先从主屏幕启动。
2. 选择一个始发日期，点击“下载并启用”。也可直接导入 RailwayAtlas 的本地 `.db`。首次进入仅缓存程序和小型目录，两个日期的数据库均按需下载。
3. 页面底部显示“离线可用”后可以断网重开。选图主日期表示列车始发日，数据截止日期为上游快照版本日，时刻仅供参考，不表示实时开行或余票。
4. 在“管理”中刷新下载目录、下载其他运行图、导入文件、查看版本及来源或导出数据库原件。已有活动包时，下载和导入只会保存独立副本，点击“启用”才切换。

所有查询均在本机执行。车站页的“搜索归属”会在用户点击后打开百度搜索。运行图和收藏保存在该浏览器的 IndexedDB 中，清除站点数据、卸载或系统回收空间可能导致本地副本丢失。请单独保存个人作品。收藏和历史按副本分开，导出的原始数据库不含这两项。

## 本地构建与预览

快速启动可在仓库根目录执行 `node scripts/prepare-dev.mjs --start`。[开发入门](../docs/DEVELOPMENT.md)说明了自动下载、离线复用和依赖安装。下方保留手动准备与生产验收步骤。

使用 Node.js 24。先从[本项目的正式 Release](https://github.com/Thunder-Liu-bit/RailwayAtlas/releases) 获取与当前 `installer/latest.psd1` 对应的两份 `RailwayData-*.db` 和 `SHA256SUMS.txt`，放在同一目录。以下命令在仓库根目录执行，示例使用 `publish/release`。

```powershell
Set-Location RailwayWeb
npm ci --ignore-scripts --no-audit --no-fund
npm run prepare-data -- ../publish/release
npm test
npm run build
npm run test:browser
npm run preview -- --host 127.0.0.1 --port 4173 --strictPort
```

在浏览器打开 [本机预览](http://127.0.0.1:4173/)。Windows 已构建且安装依赖后，也可以双击 [preview.cmd](preview.cmd) 启动并打开浏览器，关闭终端可停止预览。直接打开 HTML 文件无法启用 Service Worker。日常开发可用 `npm run dev`，离线验收使用生产构建。浏览器测试默认用已安装的 Edge，也可设置环境变量 `BROWSER_CHANNEL=chrome` 使用本机 Chrome。测试在回环地址运行，结束后关闭临时服务。

## 数据与部署

- 运行图、GTFS 归一化和车站区划继续由原有流程维护。网页端只读取正式 Release 中的成品 SQLite。固定 20261224 归档校验原始摘要，滚动包核对配置中的始发日、上游标签和库内数据截止日期。配置里的 Sha256 属于上游 GTFS ZIP，成品 DB 校验使用 Release 校验表。
- `scripts/data.mjs` 校验两个 DB 并自动生成 `public/catalog.json`，无需手填第二份运行图配置。源文件按字节复制。应用仅通过同一 GitHub Pages 站点请求这两份正式包，避免在手机端依赖跨域读取 GitHub Release。
- `src/engine.ts` 在 Worker 里用 sql.js 只读校验及建立索引。运行实例按 `trip.id` 区分，车站按电报码区分，换号按原有停站信息显示。切换时先校验候选包，保存成功再替换原查询进程。程序缓存按版本和站点路径隔离，数据库不进入 Service Worker 预缓存。
- `npm run build` 生成 `dist/`。部署整个目录，保留 `notices/` 及许可。站点可位于 `/RailwayAtlas/` 等项目子路径。更新应用后，关闭所有旧窗口并重新打开，已保存的运行图保持独立。
- 发布需要仓库维护者授权。在 GitHub 仓库 Settings → Pages 中选择 GitHub Actions，手工运行 [Publish RailwayWeb to GitHub Pages](../.github/workflows/pages.yml)，输入已公开的正式版标签，例如 `v0.2.0`。工作流检查发布状态、下载本仓库附件、验证数据库、运行单元与浏览器测试，通过后部署站点。该操作会更新公开的 Pages 内容。普通提交、桌面版发版、定时器均不会触发此工作流。

[第三方数据与软件声明](../THIRD_PARTY_NOTICES.md) · [MIT 许可](../LICENSE)
