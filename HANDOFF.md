# Universal Gacha Simulator 恢复入口

更新：2026-09-05。本次仅整理工作流，未重新验收游戏或发布状态。当前事实来自本 checkout、当前事项计划/批准和新鲜运行证据。

## 找到未完成工作

在 Basic 工作室中，使用其 studio-ops 工具：

```powershell
python -X utf8 .agents/skills/studio-ops/scripts/studio_ops.py --project-root . list --unfinished --game-id universal-gacha-simulator --summary
python -X utf8 .agents/skills/studio-ops/scripts/studio_ops.py --project-root . resume <work-id> --read-only
```

以上命令在 Basic 根运行，不在本子模块根运行。若本 checkout 独立存在且未连接 Basic，先定位当前用户指定计划及本项目现有交接/证据；仍不能唯一确定待办时说明缺口，不猜工作室路径或自动恢复旧路线。

选定事项后核对剩余工作、阻塞、计划与批准，再看相关源码/测试。多个合理候选先简要列出；只读查询不修改状态、游戏或远端。存在可复用的有效批准时继续对应工作；用户暂停或未授权的范围保持原状态。

## 按任务加载

- 稳定产品、数据、语言与发布约束：[project-contract.md](Docs/Workflow/project-contract.md)。
- 实现与验证：[vibe-coding](.agents/skills/vibe-coding/SKILL.md)。
- Unity UI Toolkit：按[本机技能登记](Docs/Workflow/ui-toolkit-skill.md)读取本游戏的技能和移动端契约。
- [2026-08-08 交接摘要](Docs/Workflow/archive/handoff-2026-08-08.md)记录了当时的手机问题、测试包与修正路线。


当前保留：Cloudflare R2 迁移暂停；先用既有 Site 流程。无准确发布批准不上传，未执行的真机/质量验收不标通过。Git 与共享工作区规则见 [AGENTS.md](AGENTS.md)。
