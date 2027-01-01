# 制图与核验

## 先选路径

- **需要现成的项目运行图**。从 [RailwayAtlas Releases](https://github.com/Thunder-Liu-bit/RailwayAtlas/releases) 同一正式版本获取 `RailwayData-YYYYMMDD.db` 和 `SHA256SUMS.txt`。用盘点脚本传入 `--sums`。固定归档 20261224 的成品摘要是 `ac74478dcbf5aedc77fcf501dc5afbd2e74bdb6f1f2e9e4c9f6ffdae7f535b26`，不要重建覆盖。
- **指定其他始发日**。只从 [wensimehrp/chinese-railway-gtfs](https://github.com/wensimehrp/chinese-railway-gtfs/releases) 获取对应版本的 `output_gtfs.zip`，对照发布附件 SHA-256。读取 `feed_info.txt` 的版本日，结合 `calendar_dates.txt` 和 `trips.txt` 统计各始发日开行实例。日历边缘可能仅数趟，选日要说明依据。不要加入第三方时刻、旧混合库或用户存档补车。
- **原创 CSV**。用 [Editor 示例](https://github.com/Thunder-Liu-bit/RailwayAtlas/tree/main/RailwayEditor/CSV示例) 核对 UTF-8 表头与引用。新建空白世界 → CSV 交换 → 导入并预览 → 完整运行图。只在新草稿上做完整替换。运行编号关联车次与停站，CSV 站序和运行日从 1 起，始发到达与终到发车留空。
- **问题库**。只读列出缺失的表或引用、错误站序等问题，优先从 Editor 的「备份与恢复」打开为新草稿。涉及实际站名、区划或时刻差异先核实，勿自行补值。保留修改说明和来源。

## 转换与独立复核

手工转换用 RailwayEditor 的「GitHub / 本地 GTFS」选择 ZIP 和始发日，得到单独的包。普通导入只补充源中已有站的资料。完整发行图使用仓库的 [数据流程](https://github.com/Thunder-Liu-bit/RailwayAtlas/blob/main/docs/DATA_PIPELINE.md)，还会补齐目录站。两者的目录站数量可能不同。

在匹配版本的 RailwayAtlas **仓库根目录**，要复现当前配置的滚动包，先把经核验的源 ZIP 放到 `scratch/compare/<Tag>.zip`。需 Windows x64、.NET 10 SDK 和 Python。使用新输出目录，避免覆盖已存在的包。

```powershell
$ErrorActionPreference = 'Stop'
$cfg = Import-PowerShellDataFile ./installer/latest.psd1
$zip = (Get-Item -LiteralPath "./scratch/compare/$($cfg.Tag).zip").FullName
if ((Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash -ne $cfg.Sha256) { throw '上游 ZIP 摘要不符' }
$out = Join-Path $PWD ('artifacts/rebuild-' + [guid]::NewGuid().ToString('N'))
dotnet publish ./RailwayEditor/RailwayEditor.csproj -c Release -r win-x64 --self-contained true -o $out
if ($LASTEXITCODE) { throw 'Editor 构建失败' }
$argsText = '--build-snapshot "{0}" {1} {2} {3}' -f $zip,$cfg.Date,$cfg.Tag,$cfg.Sha256
$p = Start-Process "$out/RailwayEditor.exe" -ArgumentList $argsText -WorkingDirectory $out -WindowStyle Hidden -Wait -PassThru
if ($p.ExitCode) { throw '快照转换失败' }
$db = "$out/data/RailwayData-$($cfg.Date).db"
python -X utf8 installer/verify_snapshot.py $zip $db $cfg.Date
if ($LASTEXITCODE) { throw '逐站核验失败' }
Get-FileHash -LiteralPath $db -Algorithm SHA256
```

`latest.psd1` 的摘要属于 ZIP。逐站一致只能说明转换结果，若要证明与正式附件逐字节一致，仍需用对应 Release 成品校验表复查。不要为了整理个人存档改发行配置。无仓库或无 Windows 环境时，可做已有库盘点和成品核验，避免声称已转换。

## 交接前

- 保留 `trip.id`、逐站 `stop.number`、斜杠全号、重复经停、同名异码站和零站区划。库内站序从 0 起，时间按累计分钟解释。
- Editor 的「发布运行图」仅在本机写入。分享用「运行图信息 → 导出分享包」。Web 导入时首包启用，已有包时另存副本，使用隔离环境测试。导出数据库不含 Web 收藏和历史。
- 对照「海湾夜行线」示例，V8/N7 两号均能查到，石桥 NQA 23:43 至石桥 BQA 次日 00:12 为 29 分钟。真实库则对照同一库的站码、始发日、列车和停站数。
- 分享前保留数据来源、发布者、上游标签、版本日、始发日、加工说明、链接、许可和免责。上游 GTFS 遵循 CC BY 4.0，参考[署名模板](https://github.com/Thunder-Liu-bit/RailwayAtlas/blob/main/THIRD_PARTY_NOTICES.md)。个人作品按作者授权处理。
