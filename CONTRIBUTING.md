# 协作规范（4 人小组）

为保证多人协作顺畅、避免互相覆盖代码，请所有人遵守以下约定。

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

提交信息格式：`类型: 简要描述`

| 类型 | 含义 |
| --- | --- |
| `feat` | 新功能 |
| `fix` | 修复 Bug |
| `docs` | 文档 / 网页 |
| `test` | 测试 |
| `refactor` | 重构 |

示例：`feat: 实现手柄射线抓取`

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
