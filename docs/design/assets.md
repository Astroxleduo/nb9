# 外部资产清单（模型 / 贴图 / 视频）

> 本文件登记**不进 Git 仓库**的大体积二进制资产，包括模型、贴图库、演示视频、安装包等。
> 代码和场景靠 Git 管，大文件靠网盘管，本文件是两者之间的**索引**。
> 修改资产后请同步更新本文件，否则三个月后没人知道该下哪一版。

## 1. 为什么不把模型直接提交到仓库

Git 存的是**完整快照**，不做二进制差异压缩。模型改一个顶点，Git 会新存一整份 41 MB 的文件，改 10 版就是 410 MB，且永久留在历史里——即使后来 `git rm`，每个 clone 的人还是要下这 410 MB。

GitHub 的硬限制（2026 现行）：

| 限制项 | 数值 | 超限后果 |
| --- | --- | --- |
| 单文件警告线 | 50 MiB | 能推成功，但应改用本流程 |
| 单文件硬限制 | 100 MiB | **整个 push 被拒绝** |
| 仓库总体积 | 建议 < 1 GB，强烈建议 < 5 GB | 持续超标会收到 GitHub 警告 |
| 单次 push 总量 | 2 GB | 推送失败 |
| Git LFS 单文件上限 | Free 档 2 GB | LFS 也无法承载 |
| Git LFS 免费额度 | 1 GiB 存储 + 1 GiB/月带宽 | 超额后 clone 只得到指针文件 |

## 2. 放在哪：三类去向

判断只需问一句：**这个文件改了，别人 `git pull` 之后能不能自动拿到？**

| 去向 | 适用条件 | 本项目的典型文件 |
| --- | --- | --- |
| **普通 Git** | 文本或小文件 | `.unity` 场景、`.mat`、`.prefab`、`.cs`、`.meta`、后端代码、小图标 |
| **Git LFS（已启用）** | 二进制资源，需随 clone/pull 自动到位 | `glb/fbx` 模型、`jpg/png/tif` 贴图、`wav/mp3/mp4` 音视频、`dll/so/dylib` 插件 |
| **网盘** | 大体积**源文件**或超大文件，只有 1–2 人需要编辑 | `.blend` / `.max` 源文件、高清原图、演示视频、APK |

**当前策略**：Unity 直接引用的大文件走 **Git LFS**（规则见根目录 `.gitattributes` 与 [AGENTS.md](../../AGENTS.md) 第 13 节）；`.blend` 源文件默认不入库，走网盘并在本文件登记。注意 LFS 免费额度有限（见上表），超出后 clone 只能拿到指针文本。

**阶段 G 已落地（git-annex，2026-12-19）**：阶段 G 49 件新增模型不进入现有 Git LFS，改用独立 **git-annex 本地资产仓**（兄弟目录 `E:\GitRepositories\MetaCourseDesign\nb9-assets-annex`，远端无 annex remote）保存内容（Git 只存指针，`.git/annex/objects/` 留在本地）；`assets/models/stage_g/` 下 49 个 glb 与 2 张缩略图来自该 annex 仓、经 `.git/info/exclude` 忽略，不入 `nb9` git 历史，GitHub 克隆后需按 [release-v0.7.md](../releases/release-v0.7.md) 第 5 节或 [git-annex-asset-plan.md](git-annex-asset-plan.md) 第 6 节补齐。**不在 `nb9` 仓库内混用 annex**，现有 LFS 资产与历史保持不动。

Unity 工程**绝对不能引用网盘路径**。正确做法：把最终要用的模型精简后拷进 `UnityVR/Assets/Models/`，按 `.gitattributes` 规则自动走 LFS 或普通 Git。

## 3. 资产登记表

状态说明：`已入库` 表示在网盘且校验通过；`待上传` 表示本地有但还没放网盘；`已废弃` 表示被新版本取代，网盘旧文件保留不删。

> 本节只登记**走网盘**的资产。已通过普通 Git / Git LFS 进入仓库的文件（如 `assets/models/` 下的 glb、`UnityVR/Assets/Textures/` 贴图）无需在此登记，其版本由 Git 提交记录追踪。

| 资产 | 版本 | 文件名 | 大小 | SHA256（前 16 位） | 存放位置 | 维护人 | 关联提交 | 状态 |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 暂无登记资产 | — | — | — | — | — | — | — | — |

**当前尚无资产入网盘。** 首次上传后，删除上面这行占位，按下方格式逐条追加。

每行各字段的填写方式：

| 列 | 填什么 | 示例 |
| --- | --- | --- |
| 资产 | 这堆文件的用途，用人能看懂的话 | 宁波博物馆主体模型 |
| 版本 | 递增的 `v1`、`v2`，不复用 | v1 |
| 文件名 | 网盘里的**实际**文件名，含后缀 | `nbbwg_wall_v1.blend` |
| 大小 | 保留一位小数即可 | 41.0 MB |
| SHA256 | 取前 16 位，便于人眼比对 | `A3F29C81B4D7E60F` |
| 存放位置 | 网盘名称 + 完整链接 + 提取码；若走 LFS 则写 `Git LFS` | 百度网盘 `https://...` 提取码 `ab12` |
| 维护人 | 谁负责更新这堆文件 | 林忠诚 |
| 关联提交 | 该版资产对应的代码提交号，用反引号包住 | `d28d6f5` |
| 状态 | `已入库` / `待上传` / `已废弃` | 已入库 |

规则：

- 新增资产在表尾追加一行，**不要覆盖已有行**。
- 版本升级时新增一行，把旧行状态改为 `已废弃`；网盘旧文件保留不删，否则历史提交无法复现。
- 文件已删除或方案废弃时，把该行状态改为 `已废弃` 并在维护人后注明日期，不要直接删行——记录「曾经存在过什么」本身有价值。

## 4. 校验方法

下载后核对哈希，防止下到损坏或被替换的文件。Windows 自带命令，无需装任何东西：

```powershell
Get-FileHash "nbbwg_wall.blend" -Algorithm SHA256
```

输出形如：

```text
Algorithm       Hash
---------       ----
SHA256          A3F29C81B4D7E60F5C2A18B93E7D4F60...
```

取前 16 位与上表比对即可。表格只记前 16 位是为人眼比对方便；如需完整校验值，可在同目录另存一份 `assets.sha256`（格式同 `sha256sum` 输出）。

## 5. 新增或更新资产的流程

```text
1. 另存新版本文件（如 nbbwg_wall_v2.blend），不覆盖旧版
2. 计算 SHA256
3. 上传网盘，拿到分享链接和提取码，旧版本链接保留不删
4. 更新本文件第 3 节表格：新增一行，旧行状态改「已废弃」
5. 提交本文件：
   git add docs/design/assets.md
   git commit -m "docs(assets): 更新宁波博物馆模型至 v2"
6. 推送到当前功能分支，随 PR 一起合并
```

全程只提交一个几 KB 的 Markdown，但版本谱系、校验信息、下载地址都完整留痕。

## 6. 提交前自查

`.gitignore` 与 Git LFS 规则已生效，但提交前仍应检查，避免漏网大文件：

```bash
# 暂存文件里的大文件（按大小排序）
git diff --cached --name-only | while read f; do [ -f "$f" ] && du -h "$f"; done | sort -h | tail

# 大文件是否命中 LFS
git check-attr filter -- path/to/file.glb    # 期望：filter: lfs

# 当前 LFS 文件及下载状态（* 已下载，- 指针）
git lfs ls-files
```

完整强制规则见 [AGENTS.md](../../AGENTS.md) 第 13 节。Windows 可用 `Get-ChildItem -Recurse -File | Where-Object { $_.Length -gt 10MB }` 辅助排查。

## 7. Git LFS（已启用）

2026-12-15 起启用，规则写在根目录 `.gitattributes`（贴图 / 模型 / 音视频 / 插件二进制），按文件后缀自动生效；**2026-12-15 已完成历史迁移**（`git lfs migrate import --everything`，所有旧 commit hash 已变更，旧克隆需重新克隆）：

```bash
git lfs install          # 每台机器一次
git lfs pull             # 克隆后补齐真实文件
git lfs ls-files         # 查看受管文件及下载状态（* 已下载，- 指针）
```

- 当前 LFS 管着历史与现有大文件（2026-12-19 维护实测 `git lfs ls-files` 为 **555** 条，含既有 51 件资产、贴图、音频与 Unity 插件二进制；阶段 G 的 49 个 glb 与 2 张缩略图不再纳入 LFS，具体数量以 `git lfs ls-files` 为准）。
- 新增扩展名：先改 `.gitattributes`（单独提交，`chore(deps): ...`），再 `git add` 对应文件。
- 历史迁移已完成，**不要再次重写历史**；2026-12-15 前克隆的旧目录按 [归档操作单](../archive/2026-12-15_LFS迁移后组员操作.md) 重新克隆。
- `.blend` 与 `*.mp4` 被 `.gitignore` 忽略，不会自动进 LFS；拆解动画正式交付为 Unity 实时拆解，mp4 仅本地预览、无需入库。
- 免费额度为 1 GiB 存储 + 1 GiB/月带宽；超额后 clone/pull 只能拿到指针文件；早期无关外部资产 `docs/pagoda/` 已删除；`UnityVR/Assets/Artifacts/Pagoda/` 待确认。
- 强制规则（AI 与成员）见 [AGENTS.md](../../AGENTS.md) 第 13 节。
