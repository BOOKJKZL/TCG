# Universal Gacha Simulator

此目录是独立 Git 子模块。当前恢复入口是 [HANDOFF.md](HANDOFF.md)，稳定产品/数据约束见 [project-contract.md](Docs/Workflow/project-contract.md)。不要从历史快照猜分支、源码、发行状态或重新启动整套旧路线。

代码变更读取 [.agents/skills/vibe-coding/SKILL.md](.agents/skills/vibe-coding/SKILL.md)。UI Toolkit 变更再按[本机技能登记](Docs/Workflow/ui-toolkit-skill.md)读取对应版本。纯解释/计划/状态查询保持对应范围。

保留用户已有修改、Unity 资产与真实存档；只用获分配路径，不同时启动多个 Unity 实例。Git 写操作使用当前全局/宿主规定的 git-gateway，由主 Agent 核对其计划后复用同一 Agent 执行；不能让专业成员直接提交。提交是否在任务范围内依当前授权，不从旧 Handoff 自动推导；push、发布、破坏性操作另核对准确授权。

单游戏工作不读取其他游戏资料。已有有效授权内持续执行，“继续”保持当前任务边界；暂停的云迁移、外部发布或旧路线不会自动恢复。查询只读，实质进展记录到当前事项/交接。

## 工作室测试

本游戏正式发布前，跨版本只要求签名身份连续。分开保护测试和正式签名，不以保留旧安装包代替保存密钥。旧存档、旧数据库结构、迁移、旧包升级和回滚不作为验收门槛。旧计划中的兼容项按此执行，不因系统重置补做。抽卡、余额及消费只验证当版重开后数据正确且不会重复扣款。 可丢弃的隔离测试使用 `resources run --routine-test`，优先在 `STUDIO_TEST_SAVE` 生成当版合成库。停写后核销普通进度，未结故障仅留复现必需资料。不得重置真实数据或清空共享手机。首次正式发布时再定义对外兼容基线。

在 Basic 根按 `.agents/skills/studio-ops/references/resource-control.md` 使用 `studio_ops.py resources run`，共享事项指定 `--game universal-gacha-simulator`。先评估 C、D 盘复用价值和峰值，原位使用合适的 SDK。受控新增 C 盘资料须登记理由、范围和复查条件。优先复用 Basic 已登记的 `005_Tests` 中的测试工程，普通临时目录及失败现场保留待复核。

- 日常逻辑检查优先用 Unity Edit Mode，玩法用 Play Mode，界面适配和基本触控用 Device Simulator。只有需要验证 Android 包、安装、平台行为等时才领手机。编辑器验证单独记录，不能代替 Android 验收。
- `Tools/Android/run_emulator_preflight.ps1` 和 `install_smoke_content.ps1` 访问设备时用 `--resource build:gacha-android --phone 1` 领取工作室共用手机、端口和前台。通过 `python -B -X utf8 .dashboard/server/studio_toolchain.py -- <驱动命令>` 启停。前者传 `-Serial "{serial}"`，由启动器替换为本轮序列号。优先复用适配的 APK。构建时指定隔离的 `-ProjectPath` 和 `--resource unity --unity CodexGachaGalleryQA StudioGachaQA`。禁止使用原用户目录或每轮新建公司名。
- StudioGachaQA 用于隔离的业务、存储和调度测试。正式全集的 `AndroidBuildReadinessTests` 要求原产品名。`audit_clean_unity_pipeline.ps1` 即使加 `-SkipReleaseBuild` 也需要原产品独立隔离、`unity` 和 `build:gacha-clean`，条件缺失时在复制资料前停止。不得跳过原断言或以 QA 结果代替全集。含私人输入的现场须另行核销，保留时清理验收仍待完成。
- `audit_reproducibility.ps1` 运行网站检查另领 `build:gacha-site`。字体工具输出到本轮目录，正式资源须领取目标文件。
- APK、项目和公开内容审计使用本轮输出，设备查询核对实际模拟器，远端检查按原授权。纯解析函数不领取资源。签名、构建发行包、发布分别核对 `interface:gacha-signing`、`build:gacha-release` 和 `interface:gacha-release`。资源登记不授予签名、发布、对外传输或修改凭据的权限。正式产品须单独确认隔离方案，禁止用测试名替代。独立检出仍沿用本地流程。
