# LFS 历史迁移后 · 组员操作单（交给 AI 执行）

| 项目 | 内容 |
| --- | --- |
| 日期 | 2026-12-15 |
| 事件 | 仓库完成 Git LFS 历史迁移（`git lfs migrate import --everything`） |
| 影响 | **所有 commit hash 已改变**；远程 `main` 与所有分支已强推；旧本地克隆与新远程历史没有共同祖先，直接 `git pull` 会冲突或混乱 |
| 适用对象 | **曾经克隆过 nb9 的组员**（新成员直接看 [新成员上手](新成员上手.md)） |
| 需要做的事 | 重新克隆（推荐）或原地重置，然后 `git lfs pull` 并验证 |

---

## 给 AI 的启动指令（复制这一段 + 本文件给 AI）

```text
请读取并严格执行《LFS 历史迁移后 · 组员操作单》。
目标：把我这台电脑上的 nb9 仓库同步到 2026-12-15 完成 Git LFS 历史迁移后的 GitHub 状态，并逐项验证。
原则：先检查、先备份、不丢我的本地改动、不 force push、不改远程、不删除任何备份。
遇到「未提交改动 / 本地独有提交 / 仓库路径不存在 / 网络或认证失败」立即停下来问我，不要自行决定。
完成后按文档第 4 节模板把结果报告给我。
```

---

## 1. AI 执行流程

> 以下命令以 macOS / Linux 为准；Windows 请在 **Git Bash / WSL** 中执行。
> 仓库路径以实际为准，下面的 `NB9` 变量先询问用户或按常见路径设置。

### Step 0　定位仓库并检查状态（只读，不改动）

```bash
NB9="/Users/leduo/AllProject/UnityProject/nb9"   # 若不存在，先问用户实际路径
cd "$NB9" || echo "路径不存在 -> 停下来问用户"

git remote -v
git status --porcelain
git log --oneline --branches --not --remotes | head -20
```

判定：

| 情况 | 处理 |
| --- | --- |
| `git status --porcelain` 有输出（未提交改动 / 未跟踪文件） | **停止**，把文件列表报告用户，请用户提交或确认后再继续；不要 reset |
| 有本地独有提交（`git log --branches --not --remotes` 有输出） | **停止**，报告这些提交；不要丢弃 |
| 正常 | 继续判断历史新旧 |

判断本地是不是迁移前的旧历史：

```bash
git fetch origin
git merge-base --is-ancestor HEAD origin/main && echo "SAME_HISTORY" || echo "OLD_HISTORY"
```

- 输出 `OLD_HISTORY` → 走 Step 1、Step 2、Step 3。
- 输出 `SAME_HISTORY` 且 `git status -sb` 没有 `ahead` / `behind` → 只需 `git lfs install && git lfs pull`，然后跳到 Step 3 验证。

### Step 1　备份（必须，先做）

```bash
BK="$HOME/nb9_pre_lfs_backup_$(date +%Y%m%d_%H%M)"
mkdir -p "$BK"
git bundle create "$BK/refs.bundle" --all
git diff > "$BK/working_changes.patch" 2>/dev/null || true
echo "备份目录：$BK"
```

### Step 2　重新克隆（推荐方案）

```bash
PARENT=$(dirname "$NB9"); BASE=$(basename "$NB9")
cd "$PARENT"
mv "$BASE" "${BASE}_old_lfs_$(date +%Y%m%d_%H%M)"    # 旧目录改名保留，不要删除
git clone git@github.com:Astroxleduo/nb9.git "$BASE"
cd "$BASE"
git lfs install
git lfs pull
```

- SSH 克隆失败时改 HTTPS：`git clone https://github.com/Astroxleduo/nb9.git "$BASE"`，成功后建议仍把 remote 换回 SSH。
- 旧目录里的 `.blend` 等未入库本地文件仍保留在改名后的目录里，后续需要时自行取回。

> 仅当用户**明确要求不换目录**时，改用附录 A 的原地重置方案。

### Step 3　验证（逐项执行，必须把实际输出写进报告）

```bash
cd "$NB9"
git status -sb                                   # 期望：## main...origin/main（无 ahead/behind）
git log --oneline -3                             # 应是新历史（最新提交提到"清理冗余文档"或更新）
git lfs version                                  # 期望 git-lfs/3.x
git lfs ls-files | wc -l                         # 期望 156（不少于 150）
git lfs ls-files | grep -c ' - '                 # 期望 0（没有未下载的指针）
git check-attr filter -- assets/models/yue_ware_lotus_cup_saucer/yue_ware_lotus_cup_saucer.glb
                                                  # 期望：filter: lfs
ls -lh assets/models/yue_ware_lotus_cup_saucer/yue_ware_lotus_cup_saucer.glb
                                                  # 期望约 7.6M（不是一百多字节）
head -c 30 assets/models/yue_ware_lotus_cup_saucer/yue_ware_lotus_cup_saucer.glb | cat -v
                                                  # 不应出现 "version https://git-lfs"
```

可选（用户要求时）：进入 `backend/` 按 README 启动后端并 `curl http://localhost:8000/ping`。

### Step 4　向用户汇报（模板）

```text
处理方式：重新克隆 / 原地方案 / 仅 lfs pull
旧目录备份：<路径>
当前 HEAD：<hash> <提交标题>
git status：clean（或异常说明）
LFS：<n> 个文件，未下载 0
抽样文件：yue_ware_lotus_cup_saucer.glb = 7.6M，非指针
遗留问题：无 / <说明>
```

---

## 2. 禁止事项（AI 必须遵守）

- **禁止** `git push --force` / `--force-with-lease`，不改远程分支。
- **禁止** `rm -rf` 旧仓库目录或备份；只允许 `mv` 改名保留。
- **禁止** 在存在未提交改动时执行 `git reset --hard`。
- **禁止** 再次执行 `git lfs migrate` 或任何历史重写（`filter-branch` 等）。
- **禁止** 修改 `~/.ssh/config`、全局 git 配置、远程 URL 以外的任何设置（除非用户要求）。
- **禁止** 用 `GIT_LFS_SKIP_SMUDGE=1` 跳过下载后把指针文件当完成。

---

## 3. 异常处理

| 现象 | 原因 | 处理 |
| --- | --- | --- |
| `git pull` 报错 `refusing to merge unrelated histories` / 大量冲突 | 本地是迁移前旧历史 | 回 Step 1–2 重新克隆 |
| `git lfs pull` 报额度 / 403 / 带宽不足 | 仓库 owner 的 LFS 免费额度（1 GiB 存储 + 1 GiB/月带宽）可能用尽 | 停止并告知用户，稍后重试或联系 owner；**不要**改用普通 git 提交大文件 |
| clone 失败（SSH） | 未配置 SSH key / 网络 | 改用 HTTPS 克隆；仍失败则报告用户，不反复重试 |
| `git lfs` 命令不存在 | 未安装 git-lfs | `brew install git-lfs`（macOS）；Windows 见 git-lfs.com |
| `git status --porcelain` 有输出 | 有未提交改动或未跟踪文件 | 停止，列清单给用户确认；不要自行提交或丢弃 |
| 验证时文件仍是一百多字节、`head` 出现 `version https://git-lfs` | LFS 对象未拉取 | `git lfs install && git lfs pull`，再看 `git lfs ls-files` 是否仍有 `-` |
| 其他报错 | — | 原样贴报错给用户，不要猜测性修复 |

---

## 附录 A　方案 B：原地重置（仅当用户明确要求保留目录）

> 前提：Step 0 已确认无未提交改动、无本地独有提交；Step 1 备份已完成。

```bash
cd "$NB9"
git fetch origin
git checkout main
git reset --hard origin/main
git lfs install
git lfs pull
```

```bash
# 本地若还有其它旧分支，先确认无独有提交后删除，再按需从 origin 重建：
# git branch -D <分支名>
# git checkout -b <分支名> origin/<分支名>
```

说明：旧本地分支与迁移后的远程分支无法合并；有独有提交时一律先导出 patch 再请用户确认，不要强推。

---

## 附录 B　本次迁移信息（供排查）

- 迁移时间：2026-12-15，工具：`git lfs migrate import --everything`
- 迁移后：156 个文件由 Git LFS 管理（仅模型 / 贴图 / 音视频 / 插件二进制；`.md`、`.cs`、`.meta` 等文本仍在普通 Git）
- 迁移前旧 `main` 顶端：`169673e`；迁移后（修复版）`main` 顶端：`8e425f0`（此后仍有新提交，以远程为准）
- 远程所有分支（`main`、`docs/assets-policy`、`feature/file-upload`、`feature/vr-scene`）均已重写
- 旧提交号、旧 PR 链接、旧截图中的 hash 均已失效
