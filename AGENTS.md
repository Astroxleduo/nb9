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

1. **一次提交只做一件事**：功能、格式化、依赖升级分开提交。
2. **显式添加文件**：禁止 `git add -A` / `git add .`；按路径逐个添加。
3. **提交前检查**：运行 `git status`，确认未包含 `Library/`、`Temp/`、`.venv/`、`*.apk`、`*.unitypackage`、`.env`。
4. **禁止** `--no-verify`、`--force` 推送 `main`、修改他人提交历史。
5. **不提交**密钥、证书、个人隐私数据、单文件 > 50MB 的二进制。
6. **跨模块改动拆分**：涉及前后端时，按 `backend` 与 `vr` 分别提交。
7. **推送前先同步**：`git pull --rebase origin main`；遇冲突停止并报告，不自动合并。
8. **提交后自检**：用第 8 节正则校验第 1 行；不匹配则 `git commit --amend` 重写（未推送时）。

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
- `main` 受保护：AI 不得直接推送，须走 Pull Request。

## 10. 提交前自检清单

- [ ] 第 1 行符合 `<type>(<scope>): <subject>`
- [ ] type 与 scope 在枚举内
- [ ] subject 为中文、≤ 50 字、无结尾句号
- [ ] 只包含本次任务相关文件
- [ ] 无忽略文件、大文件、密钥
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
