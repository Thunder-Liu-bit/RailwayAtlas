# RailwayEditor · 运行图工坊

[返回使用指南](../README.md) · [下载 Editor](https://github.com/Thunder-Liu-bit/RailwayAtlas/releases/latest)

## 数据包与备份

- **创作**：已确认的编辑写入 `workspace/` 下的工作草稿。未编完的车次可以暂存，不会直接出现在查询端。
- **恢复**：每份草稿保留最近 12 份编辑前快照；`Ctrl+S` 额外创建手动备份。在“备份与恢复”中打开历史版本会生成新草稿。
- **发布**：检查站序、引用和时间等约束。相同显示车次号、同名异码车站、非标准字头和跨日运行本身不阻止发布。
- **分享**：在“运行图信息”选择“导出分享包”得到独立 `.db`。接收方通过网页版“管理”或 Editor 的“导入本地包”导入，不用复制草稿或备份。若使用了第三方数据，请同时附上来源、许可及修改说明。
- **存放**：`data/custom/` 为玩家创作，`data/imported/` 为导入包，`data/downloaded/` 为独立转换包。请勿把个人存档、上游压缩包或本机设置提交到仓库。

## CSV 交换格式

使用 UTF-8 BOM，建议在表格软件中将编号和时刻按文本导入。完整导入替换当前工作草稿；分批追加时依次导入区划、车站、车次与停站，已有编号冲突不会静默覆盖。

| 表 | 字段 |
|---|---|
| [metadata.csv](../RailwayEditor/CSV示例/metadata.csv) | 名称、作者、版本、简介、日期 |
| [regions.csv](../RailwayEditor/CSV示例/regions.csv) | 省份、城市；城市留空表示仅创建省级单位 |
| [stations.csv](../RailwayEditor/CSV示例/stations.csv) | 电报码、站名、全拼、简拼、省份、城市 |
| [trains.csv](../RailwayEditor/CSV示例/trains.csv) | 运行编号、车次、类型 |
| [stops.csv](../RailwayEditor/CSV示例/stops.csv) | 运行编号、站序、当前车次、电报码、到达日、到达时间、发车日、发车时间 |

运行编号是关联车次与停站的唯一标识，不等于显示车次。CSV 站序、运行日从 1 开始；次日 00:15 填写为 `2,00:15`。始发到达和终到发车的日期、时间均留空。
