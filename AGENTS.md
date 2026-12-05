# Universal Gacha Simulator

此目录是独立 Git 子模块。当前恢复入口是 [HANDOFF.md](HANDOFF.md)，稳定产品/数据约束见 [project-contract.md](Docs/Workflow/project-contract.md)。不要从历史快照猜分支、源码、发行状态或重新启动整套旧路线。

代码变更读取 [.agents/skills/vibe-coding/SKILL.md](.agents/skills/vibe-coding/SKILL.md)；UI Toolkit 变更再读取 [.agents/skills/ui-uitk/SKILL.md](.agents/skills/ui-uitk/SKILL.md)。纯解释/计划/状态查询保持对应范围。

保留用户已有修改、Unity 资产与存档；只用获分配路径，不同时启动多个 Unity 实例。Git 写操作使用当前全局/宿主规定的 git-gateway，由主 Agent 核对其计划后复用同一 Agent 执行；不能让专业成员直接提交。提交是否在任务范围内依当前授权，不从旧 Handoff 自动推导；push、发布、破坏性操作另核对准确授权。

单游戏工作不读取其他游戏资料。已有有效授权内持续执行，“继续”保持当前任务边界；暂停的云迁移、外部发布或旧路线不会自动恢复。查询只读，实质进展记录到当前事项/交接。
