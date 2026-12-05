# Universal Gacha Simulator

这是一个使用 Unity 6 开发的通用抽卡模拟器。当前仓库包含卡牌目录、卡包概率、保底、收藏库存、本地/云端存档以及远程 Addressables 内容下载的基础模块。

项目目前处于“通用抽卡核心”阶段，宝可梦卡牌只作为未来可插拔的数据源，不应写死在核心规则中。

- [架构与阶段规划](Docs/ARCHITECTURE.zh-CN.md)
- [项目主计划](Docs/MASTER_PLAN.zh-CN.md)
- [远程资源与托管方案](Docs/REMOTE_CONTENT.zh-CN.md)
- [私人内容导入器](Docs/PRIVATE_IMPORTER.zh-CN.md)

## Git、本机与发行渠道

- 源码、测试与合成夹具、构建和审计脚本、包清单和锁文件、设置模板、可分发的正式资源及配套 `.meta`，连同脱敏的验收结论，**提交到本仓库**。工作室父仓引用已推送的子仓提交。
- `LocalContent/` 的私人导入和凭据、`Builds/` 的私人候选包、`TestResults/` 的原始测试输出、模拟器磁盘和缓存都**留在本机**。签名库和备份存放在仓外受限位置。验收记录可引用原件的相对位置、版本和 SHA-256。
- 获准分发的 APK 和内容包通过项目指定渠道**按版本发布**。推送源码与批准发布分别记录。[Android 发行流程](Docs/ANDROID_RELEASE.zh-CN.md) · [远程内容规则](Docs/REMOTE_CONTENT.zh-CN.md)
