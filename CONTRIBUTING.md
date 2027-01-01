# 一起开发铁道图志

欢迎贡献查询体验、运行图工坊、数据核验、研究示例和文档。先读[开发入门](docs/DEVELOPMENT.md)，再按[架构指南](docs/ARCHITECTURE.md)定位相关代码。Windows 旧查询端 Desk 保留兼容参考，新增查询功能放在 RailwayWeb。

## 报告问题

从 [Issues](https://github.com/Thunder-Liu-bit/RailwayAtlas/issues/new/choose) 选择程序错误、运行图或区划问题、功能建议。尽量提供最小复现。界面问题请注明设备、浏览器及是否断网，创作问题可用[海湾夜行线](RailwayEditor/CSV示例/)演示。请勿提交私人存档、凭据、带个人信息的截图或完整上游 ZIP。

报告数据差异时，写明 DB 文件名、上游版本、始发日、站码、运行编号以及涉及的站序和跨日情况。列车号与运行实例、始发日与自然日可能不同，先看[字段说明](docs/DATABASE.md)。若原始 GTFS 已有相同差异，附对照结果供上游核实。不要混入其他时刻来源修补数据。

## 提交改动

1. Fork 仓库，克隆自己的 fork，从最新 `main` 创建分支。如 `git switch -c fix/station-search`。
2. 一个 PR 解决一个主要问题。涉及新增数据源、长期依赖、存档格式、全局导航或大规模样式调整，建议先在 Issue 沟通兼容性及维护成本。
3. 为行为变化补最小测试，按下表验证。标明未跑的测试、缺失的数据文件和实际平台。
4. 用 `git status -sb` 检查文件，按路径暂存，执行 `git diff --cached --check` 和 `git diff --cached`。只提交预期源码、示例与文档。二进制运行图与个人资料请留在本地。
5. 提交后推送到自己的 fork，向上游 `main` 开 PR，说明复现步骤、修改理由、兼容性及测试结果。涉及数据再附来源和许可。普通贡献不需要发行或部署权限。

## 按改动验证

| 改动 | 建议验证 |
| --- | --- |
| 查询或界面 | [Web 测试步骤](RailwayWeb/README.md)，查看小屏、长站名、返回位置、深色模式、断网与管理页切换 |
| Editor | [构建与自检](docs/DEVELOPMENT.md)，用新建副本验证导出和重新导入 |
| 共享 SQLite 格式或校验 | 核对同一份新旧库在 Editor 和 Web 中的结果，修改 Shared 时另测旧 Desk。见 [AGENTS.md](AGENTS.md) |
| 运行图或区划 | [逐站复核](docs/DATA_PIPELINE.md)，对新站给出可查的站址依据，站码和站名必须同时匹配 |
| 研究示例 | 执行[双图报告](examples/README.md)的 `--check`，说明单位、统计条件和限制 |
| 存档 Skill | `python -X utf8 tests/test_archives.py` 测试独立包、查重和原件保护 |
| 文档 | 暂存文件后运行 `python -X utf8 tests/check_links.py`，手动核对外链、锚点及命令 |

[自动检查](.github/workflows/checks.yml) 在面向 main 的 PR 和 main 推送上构建 Editor、用配置固定的 GTFS 校验快照、运行存档、研究和 Web 测试。只读访问仓库，产物保留在临时运行器内。正式 Release 与 Pages 由维护者另行手动触发。代码及原创文档遵循 [MIT](LICENSE)，第三方数据和作品见[署名声明](THIRD_PARTY_NOTICES.md)。
