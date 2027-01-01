# RailwayAtlas 开发与迁移交接

## 从 v0.2.0 继续开发

首次接手可按[开发入门](docs/DEVELOPMENT.md)准备依赖与成品，随后查阅[技术架构](docs/ARCHITECTURE.md)、[数据库字典](docs/DATABASE.md)、[数据复现步骤](docs/DATA_PIPELINE.md)和[研究示例](examples/README.md)。[存档 Skill](.agents/skills/railwayatlas-archives/SKILL.md)可在迁移前盘点独立文件。它不会恢复未提交的编辑、浏览器收藏或历史。

[RailwayWeb](https://thunder-liu-bit.github.io/RailwayAtlas/) 承担手机和电脑上的离线查询。[RailwayEditor](RailwayEditor/) 在 Windows 上创建、检查、转换和导出运行图。RailwayDesk 停止新版维护和分发，源码供兼容验证。既有安装无需移除。

先核对工作区、分支、最新提交和[协作规则](AGENTS.md)。换机时保留完整源码、Git 历史和个人资料。依赖与构建产物可在新机重新生成。请单独备份用户的 `workspace/`、`backups/` 和 `data/`。浏览器中的个人运行图请先从「管理」导出，收藏和历史留在原浏览器中。

## 运行图基线

| 项目 | 最新包 | 固定归档 |
| --- | --- | --- |
| GTFS 发布标签 | [gtfs-20270101-094007](https://github.com/wensimehrp/chinese-railway-gtfs/releases/tag/gtfs-20270101-094007) | [gtfs-20261223-080106](https://github.com/wensimehrp/chinese-railway-gtfs/releases/tag/gtfs-20261223-080106) |
| 数据截止日 | 2027-01-01 | 2026-12-23 |
| 始发日 | 2027-01-01 | 2026-12-24 |
| 列车 / 停站 / 跨日列车 | 13,281 / 121,211 / 1,074 | 10,325 / 98,119 / 933 |
| 目录站 / 当天有车站 | 3,910 / 3,323 | 3,890 / 3,296 |
| 省级 / 地级或同级 / 零站市 | 34 / 372 / 25 | 34 / 372 / 25 |

- 成品 DB 以[同版校验表](https://github.com/Thunder-Liu-bit/RailwayAtlas/releases/download/v0.2.0/SHA256SUMS.txt)为准。固定归档 DB 的 SHA-256 是 `ac74478dcbf5aedc77fcf501dc5afbd2e74bdb6f1f2e9e4c9f6ffdae7f535b26`，禁止重生成或用新站表回填。[latest.psd1](installer/latest.psd1) 中的摘要只用于上游 ZIP。
- 最新 `feed_version` 为 20270101，对应北京时间 2027-01-01 17:40 发布的快照。选同日始发图。日历虽到 2027-03-23，当天只有 5 趟记录。版本日、始发日和日历范围须分别判断。
- [站表](RailwayEditor/registry.json) 新增 20 个站码。济南西 JGK/EII、南昌西 NXG/GGI 分开保留。FAS 在旧图为福安，在新图为福安南。`formerNames` 只匹配旧名和相应站码。站址核验见[第三方声明](THIRD_PARTY_NOTICES.md)，如阜城南与交河在上游共用坐标，两站分别归衡水和沧州。
- 车次时刻只取自上述 GTFS。按既有规则规范 HAI → ENH、UUH/ → UUH。两份快照都没有逐站换号表，保留斜杠全号。与源 ZIP 对照只说明转换一致性，实际出行仍请核实运营方信息。

## 恢复环境与回归

Windows x64 使用 .NET 10 SDK，Web 使用 Node.js 24。两端可以分别构建。[Windows 自检命令](AGENTS.md#最小验证)在仓库根目录执行。要用真实数据，把同版两份 DB 和校验表放进 `artifacts/web-input/`，在 `dotnet publish` 后、自检前向新建的 `$out` 加入数据。

```powershell
$inputDir = Join-Path $PWD 'artifacts/web-input'
$config = Import-PowerShellDataFile ./installer/latest.psd1
$files = Get-Content (Join-Path $inputDir 'SHA256SUMS.txt')
New-Item -ItemType Directory -Path "$out/data" -ErrorAction Stop
foreach ($date in '20261224',$config.Date) {
    $name = "RailwayData-$date.db"
    $source = Join-Path $inputDir $name
    $hash = (Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash
    if ($files -notcontains "$hash  $name") { throw "文件摘要不符 $name" }
    if ($date -eq '20261224' -and $hash -ne 'ac74478dcbf5aedc77fcf501dc5afbd2e74bdb6f1f2e9e4c9f6ffdae7f535b26') { throw '归档摘要不符' }
    Copy-Item -LiteralPath $source -Destination "$out/data"
}
```

Editor 在临时工作区验证两份标准命名的库并创建副本。自检中的 `20261224.db` 和 `20261228.db` 是无前缀的历史兼容样本，缺失时会单列跳过，不参与发版。若从仓库根目录执行自检且有 `scratch/compare/gtfs-20261223.zip`，还会按固定 ZIP 摘要测试旧名、站码和全量 CSV 往返。测试只在临时目录生成新副本。

Web 的本地预览、生产构建、测试和部署见 [RailwayWeb 说明](RailwayWeb/README.md)。用同一目录的成品执行 `npm run prepare-data -- ../artifacts/web-input`，再对照 Editor 与 PWA 查询结果。用[虚构示例](RailwayEditor/CSV示例/)复现换号、同名异码和跨日 29 分钟。

## 下一次更新

1. 核实 GitHub 上游 Release、`output_gtfs.zip` 的 SHA-256、`feed_info.txt` 和 `calendar_dates.txt`。按始发日统计车次数，检查日历边缘。更新 [latest.psd1](installer/latest.psd1) 的三项配置。检查缺站、旧名、新码和坐标复用，按站码与站名核实区划。未提供区划时正式构建会中止。
2. 更新 [Editor 版本号](RailwayEditor/RailwayEditor.csproj)、回归数据、README、第三方声明和交接记录。打包另需 Python 3 和 NSIS 3 Unicode。在仓库根目录运行 `./installer/build.ps1 -Compiler <makensis.exe路径> -OutputDir <新目录>`。脚本优先读取 `scratch/compare/<完整Tag>.zip`，也可用 `-GtfsZip` 指定文件。
3. [构建脚本](installer/build.ps1) 调用 Editor 生成滚动包。[独立审计](installer/verify_snapshot.py) 只读对照原始 ZIP 的运行实例、站码、站序、到发、换号和去重。归档仅解压校验。核对安装器、ZIP、TAR.GZ、两份 DB 和校验表，测试新装、升级及保留个人文件，便携包须逐文件一致。
4. 获得对应授权后推送源码、打标签、创建指向完整提交的空草稿。[Windows 工作流](.github/workflows/release.yml) 需要 `tag`、`commit` 和 `draft_id`，只上传至匹配的空草稿。核对远端附件与摘要后再正式公开。勿修改历史标签、草稿和旧库。
5. [Pages 工作流](.github/workflows/pages.yml) 输入本仓库已公开的 Release 标签。Git 引用决定 Web 源码，Release 决定 DB。仅在明确获准更新公开站点后手动运行。核对部署的提交、正式网址、两个包的摘要、许可、子路径与断网重开。浏览器触屏模拟不能代替 Android 和 iPhone 的安装、低存储和升级实测。
