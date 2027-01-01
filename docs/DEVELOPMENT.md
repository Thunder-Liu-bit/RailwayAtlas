# RailwayAtlas 开发入门

[项目首页](../README.md) · [架构](ARCHITECTURE.md) · [数据库字典](DATABASE.md) · [数据管线](DATA_PIPELINE.md) · [如何贡献](../CONTRIBUTING.md)

以下命令从仓库根目录运行。可以下载 [GitHub 源码 ZIP](https://github.com/Thunder-Liu-bit/RailwayAtlas/archive/refs/heads/main.zip) 后解压。准备提交修改时建议用 Git 克隆自己的 fork。只读体验可直接运行以下命令。

```sh
git clone https://github.com/Thunder-Liu-bit/RailwayAtlas.git
cd RailwayAtlas
```

| 目标 | 准备 |
| --- | --- |
| 开发 Web | [Node.js 24](https://nodejs.org/) 和随附的 npm。离线测试需要已安装的 Edge 或 Chrome |
| 研究数据 | [Python 3.10+](https://www.python.org/downloads/) 标准库即可，或直接用 SQLite 客户端。见[可运行示例](../examples/README.md) |
| 开发 Editor | Windows x64、[.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)、PowerShell 和可写目录 |
| 复现运行图或构建安装包 | 另需 Python，构建安装器才需 NSIS 3 Unicode。见[数据管线](DATA_PIPELINE.md) |

## Web 一条命令启动

```sh
node scripts/prepare-dev.mjs --start
```

在浏览器打开 [127.0.0.1:5173](http://127.0.0.1:5173/)，按 Ctrl+C 停止。选择最新版运行图，搜 `BJP` 后选北京，可以看到 194 条停站记录（v0.2.0 元旦图）。修改 [Search.vue](../RailwayWeb/src/Search.vue) 后可直接查看页面变化。

[准备脚本](../scripts/prepare-dev.mjs) 依据 Editor 项目版本和快照配置，从本项目对应 GitHub Release 取得同版校验表和两份成品 DB，存入 `artifacts/web-input/`。已有同名文件会复用并核对摘要，冲突时中止。缺少 `node_modules` 时用锁文件安装依赖，再调用现有 `scripts/data.mjs` 校验、复制和生成目录。无需 GitHub 登录、个人配置、编辑器或本地数据库服务。

- 去掉 `--start` 只准备文件。已有依赖和全部文件时可加 `--offline`，不下载输入或安装依赖。日常改动可直接使用 `npm --prefix RailwayWeb run dev`。
- 要手工准备，在 [Release](https://github.com/Thunder-Liu-bit/RailwayAtlas/releases) 取得对应版本的两份 `RailwayData-*.db` 和 `SHA256SUMS.txt`，放入同一目录。用下面的步骤准备并验证，按需替换 `../artifacts/web-input`。若正在开发尚未发布的新图，改用本地 [build.ps1](../installer/build.ps1) 的完整产物目录。
- `npm ci` 会重装依赖。全新工作区或锁文件变更时使用。开发服务器用于调试，离线测试要运行生产构建。

```sh
cd RailwayWeb
npm ci --ignore-scripts --no-audit --no-fund
npm run prepare-data -- ../artifacts/web-input
npm test
npm run build
npm run test:browser
npm run preview -- --host 127.0.0.1 --port 4173 --strictPort
```

最后一条命令启动[生产预览](http://127.0.0.1:4173/)。在 DevTools 的 Application 中检查 Service Worker、Cache Storage 和 IndexedDB。首次访问时 DB 请求为 0，选一张图后为 1。出现「离线可用」后断网重载，查询车次。恢复联网，切换运行图，检查收藏和历史是否按副本隔离。浏览器自动化会在 `RailwayWeb/test-results/` 留下移动布局截图。更多说明见 [Web README](../RailwayWeb/README.md)。

## Editor 编译与调试

在仓库根目录，用 Visual Studio 打开 [RailwayEditor.csproj](../RailwayEditor/RailwayEditor.csproj) 并按 F5，或在 PowerShell 运行 `dotnet run --project ./RailwayEditor/RailwayEditor.csproj`。首次构建需还原 NuGet 包。源码构建不自动附带运行图，可直接用随附的「海湾夜行线」CSV 或在「导入本地包」中选择同版 DB。调试草稿、导出和备份请使用隔离目录。

要验证发行环境，在下方命令前将两份 DB 和校验表置于 `artifacts/web-input/`。可用上面的准备脚本，也可手动下载。下面的构建、自检和打开程序均无需安装到系统。

```powershell
$ErrorActionPreference = 'Stop'
$out = Join-Path $PWD ('artifacts/editor-' + [guid]::NewGuid().ToString('N'))
dotnet publish ./RailwayEditor/RailwayEditor.csproj -c Release -r win-x64 --self-contained true -o $out
if ($LASTEXITCODE) { throw '构建失败' }
$inputDir = Join-Path $PWD 'artifacts/web-input'
$cfg = Import-PowerShellDataFile ./installer/latest.psd1
$sums = Get-Content (Join-Path $inputDir 'SHA256SUMS.txt')
New-Item -ItemType Directory -Path "$out/data" | Out-Null
foreach ($date in '20261224',$cfg.Date) {
    $name = "RailwayData-$date.db"
    $file = Join-Path $inputDir $name
    $sha = (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash
    if ($sums -notcontains "$sha  $name") { throw "校验失败 $name" }
    if ($date -eq '20261224' -and $sha -ne 'ac74478dcbf5aedc77fcf501dc5afbd2e74bdb6f1f2e9e4c9f6ffdae7f535b26') { throw '固定归档校验失败' }
    Copy-Item -LiteralPath $file -Destination "$out/data"
}
$log = Join-Path $out 'editor.log'
$argsText = '--test "{0}"' -f $log
$p = Start-Process "$out/RailwayEditor.exe" -ArgumentList $argsText -WorkingDirectory $out -WindowStyle Hidden -Wait -PassThru
Get-Content $log -Encoding UTF8
if ($p.ExitCode -or (Get-Content $log -Tail 1) -ne 'OK') { throw '自检失败' }
```

自检应列出两份内置图的车次计数和末行 `OK`。日志里的无前缀旧样本可能跳过，详见[迁移交接](../RailwayAtlas开发状态与迁移交接.md)。手动运行可在同一会话执行 `& "$out/RailwayEditor.exe"`。从「运行图信息」导出作品后，再在 Web 导入并查验。CSV 字段和备份位置见[编辑器说明](editor.md)。

## 常见问题

| 情况 | 处理方法 |
| --- | --- |
| 找不到 `catalog.json` 或两份库 | 确认解压的是完整源码。运行准备脚本或按上文手动指定成品目录 |
| 下载失败或摘要不符 | 检查 Release 标签、始发日和校验表是否同版。用新的空目录重新下载并手工指定路径，保留旧文件。ZIP 摘要不能校验 DB |
| 依赖不完整或更新后报错 | 核对 `node -v`，在 RailwayWeb 中按锁文件重跑 `npm ci --ignore-scripts --no-audit --no-fund` |
| 找不到 Edge | 安装 Chrome 后在 PowerShell 使用 `$env:BROWSER_CHANNEL='chrome'`，再执行浏览器测试。Linux/macOS 可用 `BROWSER_CHANNEL=chrome npm run test:browser` |
| 页面在线可用，断网不能开 | 使用生产预览或 HTTPS，等待程序缓存就绪。不要双击 HTML 文件。用独立浏览器配置调试，保留个人数据 |
| Editor 窗口能打开却没有运行图 | 单独导入 DB，或按上面的自检步骤把校验过的两份图复制到新输出目录的 `data/` |

## 整理运行图和分发 Skill

仓库内置 [railwayatlas-archives](../.agents/skills/railwayatlas-archives/SKILL.md)。在支持仓库 Skill 的 Codex 中打开本项目，使用 `$railwayatlas-archives` 并指明输入目录和是否需要另存。它也能独立在命令行运行，依赖 Python 3.10+ 标准库。以下命令只读取两份发行图，第二条另外写入新目录。

```sh
python -X utf8 .agents/skills/railwayatlas-archives/scripts/archive.py artifacts/web-input --sums artifacts/web-input/SHA256SUMS.txt
python -X utf8 .agents/skills/railwayatlas-archives/scripts/archive.py artifacts/web-input --sums artifacts/web-input/SHA256SUMS.txt --output artifacts/organized
```

使用自己的存档目录时，没有可信的成品校验表就省略 `--sums`。默认只读取顶层，`--recursive` 可扫描子目录。输出包含独立副本和本地 `inventory.json`，该清单可能含私人信息。初筛无法代替 Editor 的完整校验。

需要单独交付 Skill 时运行 `python scripts/package_skill.py`，生成 `artifacts/railwayatlas-archives.zip`。可另传一个新 ZIP 路径，已有文件不会覆盖。解压后将整个 `railwayatlas-archives/` 放进另一个项目的 `.agents/skills/` 或个人 `~/.codex/skills/`，重新打开会话。包中只包含指令、界面元数据、脚本、核验参考和 MIT 许可。GTFS 转换仍需 Editor，正式复现还需匹配的源码。
