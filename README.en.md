# RailwayAtlas · 铁道图志

[中文](README.md) · [Open the PWA](https://thunder-liu-bit.github.io/RailwayAtlas/) · [Get the Windows editor](https://github.com/Thunder-Liu-bit/RailwayAtlas/releases/latest) · [Browse the data](https://github.com/Thunder-Liu-bit/RailwayAtlas/releases/tag/v0.2.0)

RailwayAtlas lets you explore a railway timetable offline or build your own in a Windows editor. One SQLite file carries a complete timetable between the two apps. The interface and most detailed guides are in Chinese.

![Station search, overnight journey with a train number change, and the dark timetable picker](docs/railway-web.png)

## Look up a train

1. Open [RailwayWeb](https://thunder-liu-bit.github.io/RailwayAtlas/) in a browser. For an installed experience, add it to your home screen and launch it there before downloading. Browsers may keep separate storage for installed apps.
2. Choose a departure date, then tap **下载并启用** (download and activate). You can also use **导入本地运行图** to open a RailwayAtlas `.db` from your device. Wait for **离线可用** before going offline.
3. Search for Beijing station by typing `BJP`, `beijing` or `北京`. Tap a result to open its timeline. The five tabs are 车站 (station), 车次 (train), 站站 (direct journeys), 探索 (explore) and 管理 (manage).

Queries run locally. Later downloads and imports stay separate until you activate them. The browser stores timetables, favorites and history on the device. Back up original files separately. Exporting the database does not export favorites or history.

## What the dates mean

Each timetable covers trains **originating on one date**. An overnight call may occur one or more days later. The snapshot date is the upstream feed version. These are scheduled calls. Use the operator's information for travel decisions, tickets, boarding rules and real-time changes.

| SQLite file | Snapshot | Departure date | Trains | Calls |
| --- | --- | --- | ---: | ---: |
| [Rolling timetable](https://github.com/Thunder-Liu-bit/RailwayAtlas/releases/download/v0.2.0/RailwayData-20270101.db) | 2027-01-01 | 2027-01-01 | 13,281 | 121,211 |
| [Frozen archive](https://github.com/Thunder-Liu-bit/RailwayAtlas/releases/download/v0.2.0/RailwayData-20261224.db) | 2026-12-23 | 2026-12-24 | 10,325 | 98,119 |

[SHA-256 checksums for v0.2.0](https://github.com/Thunder-Liu-bit/RailwayAtlas/releases/download/v0.2.0/SHA256SUMS.txt). The two files differ in departure date and upstream version. A difference in counts alone cannot establish additions or cancellations.

## Create a timetable

[RailwayEditor](https://github.com/Thunder-Liu-bit/RailwayAtlas/releases/latest/download/RailwayEditor-Portable-x64.zip) runs on Windows x64. Extract the entire portable ZIP to a writable directory and launch `RailwayEditor.exe`. Use **新建空白世界** to create a blank draft. Import the [CSV tutorial](RailwayEditor/CSV示例/) via **CSV 交换 → 导入并预览 → 完整运行图**. Check the draft and choose **运行图信息 → 导出分享包** to export a standalone DB.

Import that file into RailwayWeb. Search for `V8` or `N7`, then try a strict direct journey from `NQA` to `BQA`. Both stations are named 石桥. The trip takes 29 minutes across midnight. [CSV details and backups](docs/editor.md)

Since v0.2.0, RailwayWeb handles queries. RailwayDesk is retired. Its source and historical releases remain available for compatibility.

## Develop and research

From the root of a [source checkout](https://github.com/Thunder-Liu-bit/RailwayAtlas/archive/refs/heads/main.zip), use Node.js 24 and npm to prepare the verified release files, install missing Web dependencies and start the [local development server](http://127.0.0.1:5173/).

```sh
node scripts/prepare-dev.mjs --start
```

Omit `--start` to prepare files only. Add `--offline` to reuse existing files and dependencies. Run Web checks in `RailwayWeb/` with `npm test`, `npm run build` and `npm run test:browser` in order. The browser test uses Edge by default. Set `BROWSER_CHANNEL=chrome` for Chrome. To run the editor from source, install the .NET 10 SDK on Windows and run `dotnet run --project RailwayEditor/RailwayEditor.csproj`.

For research, download both DBs and the checksums into `artifacts/web-input/`, or reuse the files from the development command. Verify the hashes against the release. Python 3.10+ can run the following read-only analysis with the standard library.

```sh
python -X utf8 examples/python/report.py artifacts/web-input/RailwayData-20270101.db --compare artifacts/web-input/RailwayData-20261224.db --check
```

The [archive skill](.agents/skills/railwayatlas-archives/SKILL.md) also runs without an AI assistant. The following command inventories files without writing to them. Add `--output artifacts/organized` to copy distinct files into a new directory. Use `python scripts/package_skill.py` to create a standalone skill ZIP.

```sh
python -X utf8 .agents/skills/railwayatlas-archives/scripts/archive.py artifacts/web-input --sums artifacts/web-input/SHA256SUMS.txt
```

[Setup](docs/DEVELOPMENT.md) · [Architecture](docs/ARCHITECTURE.md) · [Database](docs/DATABASE.md) · [GTFS pipeline](docs/DATA_PIPELINE.md) · [SQL and Python examples](examples/README.md) · [Contributing](CONTRIBUTING.md) · [Roadmap](ROADMAP.md) · [Changes](CHANGELOG.md)

## Attribution and citation

Original software, documentation and the fictional tutorial use the [MIT license](LICENSE). Timetables use [China Railway Timetable GTFS](https://github.com/wensimehrp/chinese-railway-gtfs/releases) by Jeremy Gao (wensimehrp), under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). The upstream releases are [gtfs-20270101-094007](https://github.com/wensimehrp/chinese-railway-gtfs/releases/tag/gtfs-20270101-094007) and [gtfs-20261223-080106](https://github.com/wensimehrp/chinese-railway-gtfs/releases/tag/gtfs-20261223-080106).

RailwayAtlas filters by departure day, normalizes station codes, handles overnight times and train numbers, removes identical records, enriches station metadata and converts the result to SQLite. The project is independent of the operator and the feed publisher. See [third-party notices](THIRD_PARTY_NOTICES.md) and the [upstream disclaimer](https://github.com/wensimehrp/chinese-railway-gtfs/blob/main/LICENSE). Cite [the software](CITATION.cff) and credit the dataset separately, including snapshot tag, departure date, file hash and any further changes.
