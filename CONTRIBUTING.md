# 协作规范（4 人小组）

为保证多人协作顺畅、避免互相覆盖代码，请所有人遵守以下约定。

> **当前基线（2026-12-29）**：主清单 v8（32 主展 + 12 展板）、扩展 77、可加载模型 109、语音 108、默认 5 厅 + 动态展厅示例 2 个（`dynamic_halls.json` version 2）、`pytest 124 passed`、最新 Release `v0.9`。改动前先读 [docs/planning/项目现状与后续完善清单.md](docs/planning/项目现状与后续完善清单.md)；文档统一以当前代码/配置为准，历史发布说明只作参考。

## 1. 分支管理

- `main`：主分支，始终保持可运行、可演示状态，禁止直接提交。
- 功能分支从 `main` 切出，命名格式：
  - `feature/场景搭建`
  - `feature/手柄交互`
  - `feature/后端接口`
  - `fix/xxx`：修复问题
  - `docs/xxx`：文档相关

```bash
git switch main
git pull origin main
git switch -c feature/你的功能
```

## 2. 提交规范

提交信息格式：`类型(范围): 简要描述`

| 类型 | 含义 |
| --- | --- |
| `feat` | 新功能 |
| `fix` | 修复缺陷 |
| `docs` | 文档 / 网页 |
| `style` | 格式调整（不改逻辑） |
| `refactor` | 重构（不改行为） |
| `perf` | 性能优化 |
| `test` | 测试 |
| `build` | 构建 / 依赖 |
| `ci` | 持续集成 |
| `chore` | 杂务 |
| `revert` | 回滚 |

范围（scope）：`vr`、`scene`、`interaction`、`ui`、`backend`、`assets`、`docs`、`deps`、`repo`

示例：

```text
feat(interaction): 实现手柄射线拾取与展品高亮
fix(backend): 修正展品清单版本号未随更新递增
perf(scene): 合并静态展台材质以降低 Draw Call
docs(docs): 补充虚拟展厅开题报告
```

要求：subject 用中文、动词开头、不超过 50 字、结尾不加句号；一次提交只做一件事。

> **AI 编码助手**：请严格遵循 [AGENTS.md](AGENTS.md)。该文件为机器可读规范，包含 type/scope 枚举、校验正则与强制执行规则。

**署名**：Git 作者由个人 `user.name` / `user.email` 决定，提交信息里不必再写"由 XX 提交"；代他人提交时用 `Co-authored-by: 姓名 <邮箱>` 注明。禁止冒用他人身份。详见 [AGENTS.md 第 12 节](AGENTS.md)。

## 3. Pull Request

1. 功能完成后推送分支到 GitHub。
2. 在 GitHub 上创建 Pull Request，目标分支为 `main`。
3. 描述改动内容与测试方法。
4. 至少一位其他成员 review 后再合并。
5. 合并后删除功能分支。

## 4. 冲突处理

- 遇到冲突先 `git pull`，与相关成员沟通后解决。
- 禁止使用 `git push --force` 覆盖 `main` 或他人分支。
- 大文件（场景、模型、贴图）合并前先同步，避免二进制冲突。

## 5. 任务分配

建议每周同步一次进度，按 README 中的四个角色分工，每人负责的模块在自己的功能分支上开发，定期合并到 `main` 联调。

## 6. Git LFS（大文件）

模型、贴图、音视频等二进制资源走 **Git LFS**（规则见根目录 `.gitattributes`），克隆后必须装好 git-lfs，否则只能看到指针文本。

```bash
brew install git-lfs   # 每台机器一次
git lfs install        # 每台机器一次
git lfs pull           # 拉取真实文件；git lfs ls-files 中 * 表示已下载
```

- 新增大文件直接 `git add` 即可自动走 LFS（`.gitattributes` 已配置）。
- **例外**：阶段 G 49 件模型（`assets/models/stage_g/`）与任务池第 15 项 8 件模型（`assets/models/task15/`）由兄弟仓 `nb9-assets-annex`（git-annex）分发，**不要 `git add`**；克隆后需按 `docs/releases/release-v0.7.md` 第 5 节或 `docs/协作者上手指南.md` 第 4 节补齐本地模型，详见 [AGENTS.md 第 13 节](AGENTS.md)。
- 动态展厅配置由后台写入 `backend/content/dynamic_halls.json`；提交前确认保持 `version=2`、2 个示例厅，不带入测试厅数据。`docs/reports/`、`RSI/`、`backend/data/` 不提交。
- `.cs` / `.unity` / `.prefab` / `.mat` / `.meta` 保持普通 Git，便于 diff 与合并。
- 来源以 `docs/design/assets.md` 为准：`.blend` 源文件走网盘/不入库，`Library/`、`Build/`、`*.apk` 不提交。
- 规则修改单独提交（`chore(deps): ...`），不要和业务代码混在一起。
- **AI 代理**：完整强制规则见 [AGENTS.md 第 13 节](AGENTS.md)。

## 7. 定期项目维护

每完成一个阶段/里程碑、发布前或用户要求时，按 [docs/maintenance/项目维护规范.md](docs/maintenance/项目维护规范.md) 做一次项目维护梳理：

1. 检查项目结构、核心模块、依赖关系与文档现状，找出过时说明、重复或散乱文件；
2. 更新 README 与相关文档，使其与当前代码结构和用法一致（只改文档，不改现有功能）；
3. 按规范整理文件命名/目录归类，标记或清理明确无用的临时文件；不确定的文件不删、不移动，只记录待确认；
4. 每次完成后列出**已修改文件、主要变更、仍需人工确认的问题**，并追加到 [docs/maintenance/维护记录.md](docs/maintenance/维护记录.md)。

阶段 F 运行时 AI 助手相关任务还须参考本地需求原文 `docs/PICO Neo 3 Unity 项目内运行时 AI 助手.txt`（当前未跟踪，是否入库待确认）。
