# AGENTS.md

> 本文件面向 **AI 编码助手 / 自动化代理**，是提交与分支的**机器可读规范**。
> 人类协作者请看 [CONTRIBUTING.md](CONTRIBUTING.md)。两者冲突时，以本文件为准。

## 0. 适用与优先级

- 适用范围：所有在本仓库生成提交、创建分支、执行推送的 AI 代理。
- 优先级：本文件 > CONTRIBUTING.md > 提交历史中的既有习惯。
- 违反规则的提交视为不合格，应重写提交信息而非追加"修正提交"。

## 1. 提交信息格式

```text
<type>(<scope>): <subject>

<body>

<footer>
```

- 第 1 行必须匹配下方正则，**不得**省略 type 或 scope。
- 第 1 行后若写 body，必须空一行。
- subject 与其后内容之间不得用 `-` 或 `:` 连接。

## 2. type 枚举（只允许以下值，小写）

| type | 用途 |
| --- | --- |
| `feat` | 新增功能 |
| `fix` | 修复缺陷 |
| `docs` | 文档、注释、README、网页文案 |
| `style` | 格式调整，不改逻辑 |
| `refactor` | 重构，不改行为 |
| `perf` | 性能优化 |
| `test` | 测试相关 |
| `build` | 构建、依赖、打包配置 |
| `ci` | 持续集成配置 |
| `chore` | 杂务（不影响源码与测试） |
| `revert` | 回滚既有提交 |

## 3. scope 枚举（本项目）

`vr`、`scene`、`interaction`、`ui`、`backend`、`assets`、`docs`、`deps`、`repo`

- 取值须小写，可含连字符（如 `vr-input`）。
- 使用枚举外的 scope 时，必须在 body 首行说明原因。

## 4. subject 规则

- 使用**中文**，动词开头（实现 / 修复 / 补充 / 调整 / 移除）。
- 长度 ≤ 50 个字符，结尾不加句号。
- 禁止空泛表述：`update`、`修改`、`改一下`、`fix bug`、`提交`。
- 专有名词保留原文：Unity、PICO、FastAPI、Addressables。

## 5. body 与 footer

- body 说明**为什么改**、影响范围、验证方式；每行 ≤ 72 字符。
- 破坏性变更以 `BREAKING CHANGE:` 开头，并在 body 说明迁移方式。
- footer 关联任务：`Closes #12`、`Refs #34`。

## 6. 示例

合格：

```text
feat(interaction): 实现手柄射线拾取与展品高亮
fix(backend): 修正展品清单版本号未随更新递增
docs(docs): 补充虚拟展厅开题报告
perf(scene): 合并静态展台材质以降低 Draw Call
```

不合格：

```text
update
修改
fix bug
feat: 加了很多东西
feat(interaction) 实现射线抓取
```

## 7. AI 执行规则（强制）

0. **开工先读工具清单**：每轮开始先看 [docs/maintenance/工具与能力清单.md](docs/maintenance/工具与能力清单.md)——Unity MCP（`127.0.0.1:8080`，客户端 `RSI/tools/unity_mcp.py`）、Blender MCP/CLI（`127.0.0.1:9876`，5.3 无头只读）、Chrome CDP/截图、后端 pytest、Roslyn 编译与自动循环命令都在其中，避免忘记调用已有能力。
1. **一次提交只做一件事**：功能、格式化、依赖升级分开提交。
2. **显式添加文件**：禁止 `git add -A` / `git add .`；按路径逐个添加。
3. **提交前检查**：运行 `git status`，确认未包含 `Library/`、`Temp/`、`.venv/`、`*.apk`、`*.unitypackage`、`.env`。
4. **禁止** `--no-verify`、`--force` 推送 `main`、修改他人提交历史。
5. **不提交**密钥、证书、个人隐私数据；二进制文件按第 13 节（Git LFS）处理，未经 LFS 的单文件不得 ≥ 20 MiB。
6. **跨模块改动拆分**：涉及前后端时，按 `backend` 与 `vr` 分别提交。
7. **推送前先同步**：`git pull --rebase origin main`；遇冲突停止并报告，不自动合并。
8. **提交后自检**：用第 8 节正则校验第 1 行；不匹配则 `git commit --amend` 重写（未推送时）。
9. **定期维护**：按 [docs/maintenance/项目维护规范.md](docs/maintenance/项目维护规范.md) 执行项目维护梳理（检查结构/核心模块/依赖/文档现状、更新 README 与相关文档、按规则整理文件与标记/清理临时文件，不改现有功能）；每次完成后在回复与 [docs/maintenance/维护记录.md](docs/maintenance/维护记录.md) 列出**已修改文件、主要变更、仍需人工确认的问题**，并追加测试记录。未确认的用户文件、`.meta`、`incoming_*`、需求原文 txt 不删除、不擅自入库。
10. **阶段 F 运行时 AI 任务**：除 F-1 设计文档（`docs/design/runtime-ai-assistant-design.md`、`runtime-ai-tools.json`、`schemas/runtime-ai-state.schema.json`、`runtime-ai-provider-comparison.md`）外，必须同时参考本地需求原文 `docs/PICO Neo 3 Unity 项目内运行时 AI 助手.txt`（当前未跟踪，仅只读参考；是否入库待用户确认）。

## 8. 机器校验

提交信息校验正则（JavaScript 语法）：

```js
const COMMIT_RE = /^(feat|fix|docs|style|refactor|perf|test|build|ci|chore|revert)\((vr|scene|interaction|ui|backend|assets|docs|deps|repo)\): .{1,50}$/;
```

校验规则：

```json
{
  "pattern": "^(feat|fix|docs|style|refactor|perf|test|build|ci|chore|revert)\\((vr|scene|interaction|ui|backend|assets|docs|deps|repo)\\): .{1,50}$",
  "types": ["feat","fix","docs","style","refactor","perf","test","build","ci","chore","revert"],
  "scopes": ["vr","scene","interaction","ui","backend","assets","docs","deps","repo"],
  "subjectMaxLength": 50,
  "subjectLanguage": "zh",
  "forbidTrailingPeriod": true
}
```

## 9. 分支命名

```text
feature/<简短功能>     例：feature/vr-teleport
fix/<问题>             例：fix/exhibit-version
docs/<文档>            例：docs/opening-report
```

- 分支名小写，用连字符分词。
- `main` 为团队约定的受保护分支（GitHub 当前未开启技术性分支保护）：AI 不得直接推送，须走 Pull Request。

## 10. 提交前自检清单

- [ ] 第 1 行符合 `<type>(<scope>): <subject>`
- [ ] type 与 scope 在枚举内
- [ ] subject 为中文、≤ 50 字、无结尾句号
- [ ] 只包含本次任务相关文件
- [ ] 无忽略文件、大文件、密钥
- [ ] 二进制文件已按第 13 节走 LFS（`git check-attr filter -- <path>` 为 `lfs`）
- [ ] 已 rebase 到最新 `main`
- [ ] 跨模块改动已拆分

## 11. 本项目常用提交（参考）

```text
feat(scene): 搭建中央大厅与三个主题展区
feat(interaction): 实现射线拾取与信息面板
feat(backend): 提供展品清单与资源下载接口
perf(vr): 启用 LOD 与 ASTC 贴图压缩
docs(repo): 新增 AI 可读的提交规范
```

## 12. 作者与署名

Git 的归属由提交的作者字段决定，**不需要在提交信息里额外写"由 XX 提交"**。

### 12.1 基本原则

- 每个成员必须把本地 Git 身份配置为**本人**：

```bash
git config user.name  "真实姓名"
git config user.email "本人邮箱"
```

- **禁止**冒用他人姓名或邮箱提交；作者字段与实际贡献者必须一致。
- 提交信息的 subject / body 中**不写**"由某人提交""代某某提交"之类的署名，避免与作者字段重复。

### 12.2 代他人提交时

若一个成员代他人提交其改动（如协助合并、代为修复），在 footer 注明共同作者：

```text
fix(interaction): 修复射线在近距离失效

Co-authored-by: 张三 <zhangsan@example.com>
```

- `Co-authored-by:` 每行一位，最多 3 位；更多作者请拆分提交。
- 共同作者必须是该改动的实际贡献者，不得虚挂。

### 12.3 不需要做的事

- 不需要在每次提交都写署名或签名；课程项目不强制签名。
- 不需要为"AI 生成"单独署名；如学校要求说明 AI 使用情况，写在 PR 描述或报告附录，而非提交信息。
- 署名**不替代**代码审查：合并前仍需至少一位成员 review。

### 12.4 可选：签名提交

需要证明提交确实来自本人时，可启用 GPG/SSH 签名：

```bash
git commit -S -m "feat(scene): 搭建中央大厅"
```

GitHub 会显示 Verified 标记。课程项目属可选项，团队约定一致即可。

## 13. Git LFS（强制）

提交任何二进制资源前，先读本节。规则以仓库根目录 `.gitattributes` 为准；本节与 `.gitattributes` 不一致时，以 `.gitattributes` 为准，并同步修正本节。

### 13.1 判定规则

| 文件 | 处理方式 |
| --- | --- |
| 命中 `.gitattributes` 的 LFS 规则（见 13.2），且不属于阶段 G git-annex 例外 | **必须**走 LFS |
| 阶段 G 新增模型（`assets/models/stage_g/*/*.glb` 与缩略图，已由 `.git/info/exclude` 忽略） | **禁止** `git add` / 走 LFS；由兄弟仓 `nb9-assets-annex`（git-annex）分发，不入 `nb9` 历史 |
| 未覆盖的二进制类型，且单文件 ≥ 5 MiB | 先把规则写进 `.gitattributes`，再 `git add` |
| 文本资源：`.cs` `.unity` `.prefab` `.mat` `.meta` `.asset` `.json` `.md` | 普通 Git，**禁止**走 LFS（需 diff 与合并） |
| 被 `.gitignore` 忽略的文件（`Library/`、`Build/`、`*.apk`、`*.blend` 等） | 不提交；**禁止**用 `git add -f` 强行加入 |
| 未走 LFS 的单文件 ≥ 20 MiB | 禁止提交 |
| 单文件 > 100 MiB（GitHub 硬限制） | 直接拒绝，改用网盘（见 `docs/design/assets.md`） |

### 13.2 已覆盖的 LFS 类型

贴图：`jpg jpeg png tif tiff tga psd exr hdr`
模型：`glb gltf fbx obj`
音视频：`wav mp3 ogg mp4 mov`
插件二进制：`dll so dylib aar`

### 13.3 前置环境检查（每次提交前）

1. `git lfs version` 必须可用；不可用时**停止并报告**，不得跳过 LFS 直接提交。
2. 确认本机已初始化钩子（`git lfs install` 每台机器执行一次；无 hook 时先执行）。
3. 若任务依赖的已跟踪资产显示为指针（`git lfs ls-files` 中状态为 `-`），先 `git lfs pull`。

### 13.4 提交前检查（AI 必须逐条执行）

```bash
# 1) 查看暂存文件清单
git diff --cached --name-only

# 2) 对每个二进制/大文件确认属性为 lfs
git check-attr filter -- "path/to/file.glb"      # 期望输出：... filter: lfs

# 3) 确认 LFS 列表与暂存一致
git lfs ls-files
git lfs status

# 4) 确认提交进去的是 LFS 指针（而不是整份二进制）
git show :path/to/file.glb | head -c 40          # 期望以 "version https://git-lfs" 开头
```

- 发现大文件未走 LFS 且**尚未提交**：改 `.gitattributes` 后重新 `git add` 该文件。
- 发现大文件未走 LFS 且**已提交但未推送**：`git rm --cached <path>` → 确认属性为 lfs → 重新 `git add` → `git commit --amend`。
- 已推送的普通 Git 大文件**不要擅自处理**：报告给用户，由用户决定是否迁移历史。

### 13.5 禁止操作

- **禁止** `git lfs migrate`、`git filter-branch` 等历史重写操作（需用户明确同意并全员协调）。
- **禁止** 用 `GIT_LFS_SKIP_SMUDGE=1` 跳过下载后把指针当真实资产交付。
- **禁止** `git add -f` 加入被忽略的大文件（`Library/`、`Build/`、`*.apk`、`*.blend`）。
- **禁止** 为图省事把二进制用普通 Git 提交（≥ 20 MiB）。

### 13.6 阶段 G git-annex 例外（2026-12-19）

- 阶段 G 49 件开放许可模型由独立兄弟仓 `E:\GitRepositories\MetaCourseDesign\nb9-assets-annex` 用 git-annex 保管，并复制到 `assets/models/stage_g/<id>/` 供本地读取；`.git/info/exclude` 已忽略该目录下 `*.glb/*.png`。
- **禁止**把阶段 G 模型 `git add` 进本仓库或推送 GitHub/LFS，也**禁止**在 `nb9` 仓库内执行 `git annex init`。
- 协作者获取方式见 `docs/releases/release-v0.7.md` 第 5 节与 `docs/design/git-annex-asset-plan.md` 第 6 节；`.gitattributes` 既有 LFS 规则保持不变。

### 13.7 新增规则时

- 修改 `.gitattributes` 单独提交：`chore(deps): 扩展 Git LFS 规则 ...`
- 新增 LFS 资产：`feat(assets): ...`，body 写明用途与大致大小
- 不要让 `.gitattributes` 的修改和业务代码混在同一个提交

### 13.8 机器可读规则

```json
{
  "lfs": {
    "sourceOfTruth": ".gitattributes",
    "requiredExtensions": [".glb",".gltf",".fbx",".obj",".png",".jpg",".jpeg",".tif",".tiff",".tga",".psd",".exr",".hdr",".wav",".mp3",".ogg",".mp4",".mov",".dll",".so",".dylib",".aar"],
    "textExtensions": [".cs",".unity",".prefab",".mat",".meta",".asset",".json",".md"],
    "lfsThresholdBytes": 5242880,
    "maxNormalGitBytes": 20971520,
    "hardMaxBytes": 104857600,
    "forbid": ["git add -f", "git lfs migrate", "git filter-branch", "GIT_LFS_SKIP_SMUDGE=1"],
    "preCommitChecks": ["git lfs version", "git check-attr filter -- <file>", "git lfs ls-files", "git show :<file> | head -c 40"]
  }
}
```

## 14. 工具与能力清单（AI 代理必读）

- 详细清单、当前端口/路径状态、场景→工具速查与"是否需要用户下载工具"的评估见 [docs/maintenance/工具与能力清单.md](docs/maintenance/工具与能力清单.md)。
- 重点提醒：
  - **Unity 相关**先查 Unity MCP（`RSI/tools/unity_mcp.py state/console/screenshot/call`）；用户 2026-12-18 已授权通过项目内 Unity MCP 桥做任何事情（含 Play 验证/操作/场景与代码检查），不再限于只读；常规不杀 Unity 编辑器、不擅自停止用户 Play（需要时先确认无未保存改动）；旧 Play 未重编译时如实记录"待复验"；重大更新发布不强制要求先做 Play 验收（M12）。
  - **Blender 只允许对现成 `.blend` 做只读/导出转换**（5.3 CLI 无头），禁止建模/精修/改源几何；`.blend` 不入库。
  - **展示页**用 Chrome 无头截图 + Node 22 CDP 检查 JS 报错与移动端；后端改动用 `backend/.venv` 跑 pytest。
  - 当前无需用户再下载工具；**豆包 CLI 不需要**（不提供 Unity/Blender/桌面控制，自动循环已由 `RSI/auto_loop` 承担）；可选仅 `com.unity.cloud.draco`（需确认）与 ffmpeg（低优先）。
- **维护与参考**：定期维护规则见 [docs/maintenance/项目维护规范.md](docs/maintenance/项目维护规范.md)，维护记录见 [docs/maintenance/维护记录.md](docs/maintenance/维护记录.md)；阶段 F 后续任务须参考本地 `docs/PICO Neo 3 Unity 项目内运行时 AI 助手.txt` 与 F-1 设计文档。
