# UI Toolkit 技能的本机位置

本游戏使用的 `ui-uitk` 改编自 Unity Technologies 发布的技能。[上游固定版本](https://github.com/Unity-Technologies/skills/tree/af3648673f865e0a36e8a13dae1cf2e60d6afd3a/skills/ui-uitk)

处理本游戏 UI 时，先读取本仓自有的 [.agents/skills/vibe-coding](../../.agents/skills/vibe-coding/SKILL.md)。需要使用改编版时，只从已核实的仓外安装位置读取 `SKILL.md` 和随包的移动端契约。工作室其他游戏不使用这份游戏专用配置。

本机保全位置为工作室 Basic 下的 `008_ExternalSkills/Archive/games/universal-gacha-simulator/<版本>/ui-uitk/`。仅供隔离归档与恢复，禁止以此目录或其别名作为发现、安装或执行入口。版本对应引入改编件的游戏快照，随包保留 `LICENSE.md` 和署名。禁止把归档提交或上传。

| 游戏分支 | 本地保全版本 | 四文件校验清单 SHA-256 |
| --- | --- | --- |
| master | `8a9cb81461a2e198334e3d8714d56d34fa084160` | `c290c287e2796ad446e83bad33ed1374e55f34fd075dc5b3c862346a9fe26778` |
| main | `c93b45e021bf392a6c84ca4dbee4d90e9fbf78d5` | `b275a51075dda76e1bb1ef7f075a0d73f3153b963411d0c3ecd42980069576be` |

校验方法为计算四个文件的 SHA-256，以使用正斜线的相对文件名为键、摘要为值，按键排序写成紧凑 UTF-8 JSON，再对该 JSON 计算 SHA-256。新机器需要项目改编版时，核对本机备份和表中摘要，再按工作室存储规则恢复。上游固定版本可单独下载。更新与安装使用仓外位置，不重建旧资料目录。
