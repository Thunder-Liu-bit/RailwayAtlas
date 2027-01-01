# 从上游 GTFS 到可核验的运行图

[开发环境](DEVELOPMENT.md) · [架构](ARCHITECTURE.md) · [数据库字典](DATABASE.md) · [研究示例](../examples/README.md)

**只查数据或开发 Web 时，直接取对应 [Release](https://github.com/Thunder-Liu-bit/RailwayAtlas/releases) 的两份 `RailwayData-*.db` 和 `SHA256SUMS.txt`。** 要复现项目分发的滚动包，再使用下文的 Editor 命令行。要做其他日期的个人运行图，可在 Editor 选择「GitHub / 本地 GTFS」。

## 先分清日期与版本

以 [v0.2.0](https://github.com/Thunder-Liu-bit/RailwayAtlas/releases/tag/v0.2.0) 为例，两份库的列车时刻只取自 Jeremy Gao（wensimehrp）发布的 [中国铁路 GTFS](https://github.com/wensimehrp/chinese-railway-gtfs/releases)。

| 运行图 | 上游 ZIP 所在版本 | 数据截止日 | 列车始发日 | 构建方式 |
| --- | --- | --- | --- | --- |
| 滚动包 | [gtfs-20270101-094007](https://github.com/wensimehrp/chinese-railway-gtfs/releases/tag/gtfs-20270101-094007) | 2027-01-01 | 2027-01-01 | Editor 从该 ZIP 生成 |
| 固定归档 | [gtfs-20261223-080106](https://github.com/wensimehrp/chinese-railway-gtfs/releases/tag/gtfs-20261223-080106) | 2026-12-23 | 2026-12-24 | 解压已冻结的数据库并核对原始摘要 |

数据截止日取 `feed_info.txt` 中的 `feed_version`，表示上游快照版本日。运行图文件名和 `meta.date` 使用列车始发日，途中跨日的停站仍归始发图。若要研究某个自然日某站有哪些车经过，还得考虑前几天始发的列车。两份图的上游版本和始发日都不同，仅凭车次数差值无法断定增开了多少车。

复现实验时记录源码提交、Editor 版本、上游标签、ZIP 摘要、截止日、始发日、成品 DB 摘要。涉及线上查询再记录 Web 构建提交及其使用的 Release 标签。

## Editor 的两种转换入口

[ExchangeGtfs.cs](../RailwayEditor/ExchangeGtfs.cs) 的 `Gtfs` 和 `BuildSnapshot` 都调用 `ConvertFeed`，在空车次工作副本上执行。

| 行为 | 图形界面「GitHub / 本地 GTFS」 | 命令行 `--build-snapshot` |
| --- | --- | --- |
| 输入 | 自选 ZIP 和其中可用的始发日。在线下载检查附件大小 | 传入 ZIP、始发日、完整标签和预期 SHA-256，检查 ZIP 摘要和版本日 |
| 站表 | 建立 ZIP 中的车站并按站码和站名补资料，未知站可显示「未提供区划」 | 额外补齐内嵌目录站。仍有「未提供区划」就中止 |
| 来源信息 | 在线选择保留 GitHub 标签。本地导入通常只记录文件名，分享前补齐来源与许可 | 明示数据截止、始发日、版本、署名、加工和许可 |
| 输出 | 确认后独立保存至 `data/downloaded/` | 在可执行文件旁生成 `data/RailwayData-始发日.db` |

例如 v0.2.0 的元旦成品有 3,910 个目录站码，其中 3,323 个出现在停站表里。手工导入同一 ZIP 时，目录规模和元信息可能不同。要重现分发文件的统计，请使用成品或下面的正式构建入口。

## 本地复现滚动包

在仓库根目录，按顺序使用同一个 PowerShell 会话。重建需要 Windows x64、.NET 10 SDK、Python 3 和可写的新目录，首次还原 NuGet 包通常需要联网。仅核对现成库可跳过第 2 步。以下命令不上传文件。

### 1. 取得已固定版本的 ZIP

[latest.psd1](../installer/latest.psd1) 的 `Tag`、`Date`、`Sha256` 分别对应上游标签、目标始发日、**原始 ZIP** 摘要。优先使用本地缓存，缺失时从该标签的发布页下载 `output_gtfs.zip` 到本次实验目录。

```powershell
$ErrorActionPreference = 'Stop'
$cfg = Import-PowerShellDataFile ./installer/latest.psd1
$run = Join-Path $PWD ('artifacts/reproduce-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $run | Out-Null
$zip = Join-Path $PWD "scratch/compare/$($cfg.Tag).zip"
if (!(Test-Path -LiteralPath $zip -PathType Leaf)) {
    $zip = Join-Path $run 'output_gtfs.zip'
    $url = "https://github.com/wensimehrp/chinese-railway-gtfs/releases/download/$($cfg.Tag)/output_gtfs.zip"
    Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile $zip
}
if ((Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash -ne $cfg.Sha256) {
    throw 'ZIP 摘要不符，请核对上游标签和附件'
}
$name = "RailwayData-$($cfg.Date).db"
```

### 2. 调用 Editor 生成 SQLite 快照

[App.xaml.cs](../RailwayEditor/App.xaml.cs) 识别以下四个位置参数。程序将结果写到自身目录，因此不要使用已有安装目录，也不要把同名数据库预先放进输出目录。

```powershell
$editor = Join-Path $run 'editor'
dotnet publish ./RailwayEditor/RailwayEditor.csproj -c Release -r win-x64 --self-contained true -o $editor
if ($LASTEXITCODE) { throw 'Editor 构建失败' }
$arguments = '--build-snapshot "{0}" {1} {2} {3}' -f $zip, $cfg.Date, $cfg.Tag, $cfg.Sha256
$p = Start-Process -FilePath "$editor/RailwayEditor.exe" -ArgumentList $arguments -WorkingDirectory $editor -WindowStyle Hidden -Wait -PassThru
$db = Join-Path $editor "data/$name"
if ($p.ExitCode -ne 0 -or !(Test-Path -LiteralPath $db -PathType Leaf)) {
    throw '转换失败，请核对版本日、始发日、停站引用与站表'
}
Get-FileHash -LiteralPath $db -Algorithm SHA256
```

### 3. 核对业务记录与发行文件

如跳过第 2 步，先从相应 Release 下载成品到 `artifacts/web-input/`，执行 `$db = Join-Path $PWD "artifacts/web-input/$name"`。然后运行[独立只读审计](../installer/verify_snapshot.py)，只依赖 Python 标准库。

```powershell
python ./installer/verify_snapshot.py $zip $db $cfg.Date
if ($LASTEXITCODE) { throw 'GTFS 与 SQLite 记录不一致' }
```

审计独立读取 ZIP，对照 SQLite 完整性、日期、站码和站名、运行实例、逐站号、站序、累计分钟及去重结果。v0.2.0 元旦图预期输出为 `20270101: 13281 trips, 121211 stops, 0 duplicates removed, 1074 overnight. OK`。通过审计表明计划时刻按规则转换一致，不能证明现实中每趟车均开行，也不能代替站址核查。

若要断言与已公开的 DB 字节一致，再将**同一正式 Release** 的 `SHA256SUMS.txt` 放入 `artifacts/web-input/`，运行以下命令。新日期首次构建尚无成品摘要时，只能记录新摘要与审计结果。

```powershell
$sums = Get-Content -LiteralPath ./artifacts/web-input/SHA256SUMS.txt
$sha = (Get-FileHash -LiteralPath $db -Algorithm SHA256).Hash
if ($sums -notcontains "$sha  $name") { throw '与发行附件摘要不符' }
```

### 4. 单独核对固定归档

固定包只从仓库里的 [archive-20261224.db.gz](../installer/archive-20261224.db.gz) 解压。以下独立命令在内存中核验**解压后的 DB**，不写入任何存档。

```powershell
$fixedHash = python -c "import gzip, hashlib; print(hashlib.sha256(gzip.open('installer/archive-20261224.db.gz').read()).hexdigest())"
if ($LASTEXITCODE -or $fixedHash -ne 'ac74478dcbf5aedc77fcf501dc5afbd2e74bdb6f1f2e9e4c9f6ffdae7f535b26') {
    throw '固定归档校验失败，请检查源码版本和归档文件'
}
```

## 维护者怎样选择和核验下一张图

1. **选日期。** 对照上游说明和 `feed_version`。从 `calendar_dates.txt` 按日收集 `exception_type=1` 的 `service_id`，关联 `trips.txt` 统计各日运行实例。直接数日历行会把服务组数误当成车次数。当前转换针对该上游提供的逐日清单，不展开通用 GTFS 的 `calendar.txt` 周规则。注意边缘日期，元旦快照的日历虽到 2027-03-23，当天仅列 5 趟。
2. **核对站表。** 对照 `stops.txt` 和[内嵌目录](../RailwayEditor/registry.json)。现有规则将 `HAI` 规范为 `ENH`、`UUH/` 规范为 `UUH`。规范后同码异名会报错，同名异码仍保留。`formerNames` 仅补充输入中实际出现的旧名与站码组合。FAS 在旧图为福安，在元旦图为福安南。对新站或复用坐标先查证站址，例如阜城南与交河坐标相同却分属衡水和沧州。禁止按名称猜归属或把零站城市删掉。
3. **检查时刻。** `stop_times.txt` 按运行编号和站序分组，缺站、重复站序或不足两站会导致失败。库内站序从 0 开始，首到末发留空。时间倒退时补足整天并存累计分钟。独立审计要求所比较的时间秒数为零。异常长历时要回查原始记录，切勿用其他来源补写。
4. **核对换号与去重。** 有对应 `train_numbers.txt` 记录时按 `start_sequence` 更新逐站号。没有证据时保留线路全号。只去除显示车次和全部规范化停站记录均相同的重复项。同号异时刻、同站多次经过都要保留。
5. **准备交付。** 更新三项快照配置、测试基线和[署名声明](../THIRD_PARTY_NOTICES.md)。保留发布者、版本、日期、链接、CC BY 4.0、加工说明和免责声明。用 [build.ps1](../installer/build.ps1) 构建含两份 DB 的发行附件时另需 NSIS 3 Unicode。核对 [Windows 草稿流程](../.github/workflows/release.yml) 的产物，获授权后另行公开。
6. **复用成品。** [Web 准备脚本](../RailwayWeb/scripts/data.mjs) 校验同版两份 DB 后按原字节复制，自动生成 `public/catalog.json`。网页没有第二条 GTFS 转换流程。获准部署时再运行 [Pages 工作流](../.github/workflows/pages.yml)，核对站点 DB 摘要与 Release 一致。日常本地构建见 [Web 说明](../RailwayWeb/README.md)。
