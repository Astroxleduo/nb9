# git-annex 本地大模型资产方案（阶段 G 预留）

> 状态：**已落地（2026-12-19）**。阶段 G 49/49 件已导入并通过兄弟仓 `E:\GitRepositories\MetaCourseDesign\nb9-assets-annex` 用 git-annex 管理（`adjusted/main(unlocked)` 分支，无 annex remote；`git annex whereis` 显示本地 `nb9-local-model-vault [here]`）；模型已校验并复制到 `nb9/assets/models/stage_g/`，该目录的 glb/png 经 `.git/info/exclude` 忽略，不入 `nb9` git 历史（历史已重写剔除）。
> 适用范围：阶段 G 已结项（100 件目标达成）；既有 51 件资产与 Git LFS **保持不动**。本方案文档保留为操作/分发手册，不再执行初始化步骤。

## 1. 结论

- 采用 **git-annex 独立本地资产仓**（建议路径 `E:\GitRepositories\MetaCourseDesign\nb9-assets-annex`，与 `nb9` 平级、不放进 `nb9` 工作树）管理阶段 G 新增大模型。
- Git 里只提交很小的指针/符号链接和清单；真实模型内容保存在本地仓的 `.git/annex/objects/`，**不进 GitHub、不占 Git LFS 1 GiB 免费额度**。
- 需要给组员/老师时，用 **目录特殊远程（directory special remote）** 或 **`git annex export` 导出普通文件树** 拷到 U 盘/移动硬盘/对方电脑；不需要云端账号，也不需要把大文件传给 GitHub。
- 主仓库 `nb9` 只登记清单/说明，不把这两个仓库合并；等阶段 G 真正执行时再做首次试点，当前仅写进计划。

## 2. 与现有 Git LFS 的分工

| 场景 | 存放位置 | 说明 |
| --- | --- | --- |
| 当前已入库 51 件展品、贴图、音频、Unity 插件等 | `nb9` 仓库 + Git LFS（现状不动） | 已有历史与远端 LFS 资产不迁移，避免重写历史和破坏现有 clone |
| 阶段 G 49 件新增大模型（当前已落地） | 独立 git-annex 本地资产仓 `nb9-assets-annex` | 本地存内容，Git 只存指针；不推 GitHub LFS；nb9 只保留索引/README |
| 最终确定要随 `nb9` 发布的精简展品 | 后续单独评估 | 若必须先解决 LFS 容量/预算，再另行确认是否导入 `nb9`；大源文件继续留 annex |

**不要在 `nb9` 仓库内直接执行 `git annex init`**：根目录 `.gitattributes` 已把 `*.glb/*.png/*.jpg/*.mp3/*.blend` 等设为 `filter=lfs`，且 LFS 有 pre-push hook；同一工作树混用 LFS 与 annex 过滤器容易把新模型误送进 LFS，Windows 的符号链接/解锁分支也会影响整个 Unity 工程。独立 annex 仓可完全隔离风险。

## 3. 一次性准备（阶段 G 开工时执行）

当前机器已安装 git-annex（实测 `git annex version` = `10.20261215`）并已完成下列初始化；以下步骤仅作为重建/迁移时的参考，**日常维护不再重复执行**。

1. 确认已安装 Git for Windows；从 git-annex 官方 Windows 页面下载安装器并确认 `git annex version` 可用（官方安装页：<https://git-annex.branchable.com/install/Windows/>，当前下载目录：<https://downloads.kitenet.net/git-annex/windows/current/>）。
2. 先在临时目录做小文件试点，验证 Windows 权限、文件是否可被 Unity/Blender 直接读取，再用于真实模型；不要直接在正式模型目录试错。
3. 建议把新 annex 仓放在 `nb9` 之外，并开启解锁添加（避免 Windows 无符号链接权限时 Unity 读到链接/指针文本）：

```powershell
$AnnexRoot = 'E:\GitRepositories\MetaCourseDesign\nb9-assets-annex'
New-Item -ItemType Directory -Force $AnnexRoot | Out-Null
Set-Location $AnnexRoot
git init
git annex init "nb9-local-model-vault"
git config annex.largefiles 'largerthan=1mb'
git config annex.addunlocked true
git annex numcopies 2
```

- 说明：`annex.addunlocked true` 让 annex 文件以普通文件形式出现在工作区（便于 Unity/Blender 读取），Windows 上可能同时保留工作区副本与 `.git/annex/objects` 副本，需预留双份磁盘空间；若环境支持符号链接且确认兼容 Unity，也可用默认锁定模式。具体以试点实测为准，不在本阶段改动。
- 在 annex 仓内先放一个 `README.md` 和 `manifest.json`（纯文本），`git add`、`git commit` 后再正式 `git annex add` 模型文件。

## 4. 放入模型与核对

模型按展品 id/批次放入 annex 仓的 `models/<id>/`（目录名保持可读），每个模型登记 id、许可、来源 URL、作者/机构、SHA256、字节数、面数、对应 `nb9` 任务批次；许可不明或禁止再分发的模型不放入。命令示例：

```powershell
Set-Location 'E:\GitRepositories\MetaCourseDesign\nb9-assets-annex'
# 将模型文件放入 models/<id>/ 后：
git annex add models\<id>
git commit -m "models: add <id>"
git annex whereis models\<id>\model.glb
git annex fsck models\<id> --fast
```

- 不要用 `git add` 直接提交大模型；统一使用 `git annex add`（或确认 `annex.largefiles` 规则已生效）。
- 清单/说明文件可同步记录到 `nb9` 的 `docs/design/assets.md` 或阶段 G 清单文档（只提交文字/JSON，不提交模型二进制）。
- 查看本地内容占用：`git annex status`、`git count-objects -vH`、`Get-ChildItem -Recurse .git\annex\objects | Measure-Object Length -Sum`。

## 5. 本地保存与备份

真实内容默认只在本机 `.git/annex/objects/`，Git 仓本身只有指针；**`nb9` 推送到 GitHub 不会上传这些内容**。本地单副本有硬盘损坏风险，建议阶段 G 至少接一个移动硬盘/另一块盘作为目录特殊远程，并让 `numcopies=2` 生效：

```powershell
Set-Location 'E:\GitRepositories\MetaCourseDesign\nb9-assets-annex'
New-Item -ItemType Directory -Force 'F:\nb9-annex-backup' | Out-Null
git annex initremote backup type=directory directory=F:\nb9-annex-backup encryption=none
git annex copy --to backup --all
git annex fsck --from backup --fast
git annex whereis models\<id>\model.glb
```

- 目录特殊远程要求目标目录**事先存在**；建议 NTFS/exFAT。若目标盘是 FAT32 且单文件可能超过 4 GB，初始化时加 `chunk=1GiB`（分区/文件系统限制需先确认）。
- 日常只读核对：`git annex whereis` 应能看到本地与 `backup` 两个位置；`git annex drop` 前确保 `whereis` 至少还有另一份，默认 `numcopies=2` 会阻止降到不安全副本数。

## 6. 专门拷给别人（离线分发）

### 方式 A：对方只需要普通模型文件（最简单，无需安装 git-annex）

先保证本地内容已取回（若模型只存在于远程，用 `git annex get models\<id>`），然后直接把工作区 `models/<id>/` 拷到 U 盘/移动硬盘/对方电脑；或使用 `exporttree=yes` 目录远程导出一份干净文件树：

```powershell
Set-Location 'E:\GitRepositories\MetaCourseDesign\nb9-assets-annex'
New-Item -ItemType Directory -Force 'F:\nb9-share-plain' | Out-Null
git annex initremote plain type=directory directory=F:\nb9-share-plain encryption=none exporttree=yes
git annex export HEAD --to plain
```

导出的 `F:\nb9-share-plain` 是按原文件名排列的普通文件，对方无需 git-annex 即可使用。`exporttree=yes` 的目录远程只用于 export，不能再拿来做 `copy --to`；且不要让其他软件直接修改该目录。

### 方式 B：对方也用 git-annex，需要按需取用/校验

1. 你可以把整个 annex 仓（含 `.git`）复制给对方，或让对方从本地路径 clone 该仓；也可以只准备一个共享目录远程：

```powershell
Set-Location 'E:\GitRepositories\MetaCourseDesign\nb9-assets-annex'
New-Item -ItemType Directory -Force 'F:\nb9-share-annex' | Out-Null
git annex initremote usb type=directory directory=F:\nb9-share-annex encryption=none
git annex copy --to usb -- models\<id>
git annex fsck --from usb --fast
```

2. 对方拿到 annex 仓后，把 `usb` 指向同一个目录（若已有远程配置用 `git annex enableremote usb directory=F:\nb9-share-annex`；若新建配置用 `git annex initremote usb type=directory directory=F:\nb9-share-annex encryption=none`），再按需取文件：

```powershell
git annex get models\<id> --from usb
git annex whereis models\<id>\model.glb
```

- 拷给别人前先核对模型许可是否允许再分发/离线拷贝，并附上来源、署名与许可说明。
- 不需要把 annex 仓 push 到 GitHub；如果要备份 Git 元数据，可另建私有远端只推 Git 指针/`git-annex` 分支（内容仍在本地/远程目录特殊远程）。

## 7. 阶段 G 执行前的验收清单

- [x] git-annex 安装可用，试点目录中新增、`whereis`、`get`、`fsck`、`export` 均已实测。
- [x] 独立 annex 仓位于 `nb9` 之外（`nb9-assets-annex`），`nb9` 既有 LFS 规则/历史保留（v0.7 仅剔除阶段 G 新 glb/png）。
- [x] 49 件阶段 G 模型已进入 annex，`extended_index.json`、`stage_g/README.md` 与 `manifest.json` 登记完整（SHA256 已校验）。
- [ ] 已配置第二个副本/备份远程（当前实测 annex 无 remote、仅本地一份；建议尽快按第 5 节补 backup）。
- [ ] 给无 git-annex 的人导出过普通文件树并确认可读；给有 git-annex 的人演练过 `copy --to` / `get`（操作说明见第 6 节与 `release-v0.7.md` 第 5 节）。
- [x] 确认未向 GitHub/LFS 提交阶段 G 大模型（v0.7 历史改写后 `git ls-files assets/models/stage_g` 仅 `README.md`）。

## 8. 参考（官方文档，2026-12-19 查阅）

- git-annex 工作原理（指针/`.git/annex/objects`/`git-annex` 分支）：<https://git-annex.branchable.com/how_it_works/>
- Windows 安装：<https://git-annex.branchable.com/install/Windows/>
- `annex.largefiles` 配置：<https://git-annex.branchable.com/tips/largefiles/>
- 解锁文件/`annex.addunlocked` 与 `annex.thin` 说明：<https://git-annex.branchable.com/tips/unlocked_files/>
- directory 特殊远程：<https://git-annex.branchable.com/special_remotes/directory/>
- `git annex export`（导出普通文件树）：<https://git-annex.branchable.com/git-annex-export/>
- 基本 walkthrough（`copy`/`get`/`move`）：<https://git-annex.branchable.com/walkthrough/>