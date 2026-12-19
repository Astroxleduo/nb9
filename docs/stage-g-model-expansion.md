# 阶段 G：免费展品模型扩充至 100 件（执行记录）

> 目标：可加载展品模型由 51 件（31 主 + 20 扩展）扩充至约 100 件，还需约 49 件。只选免费/开放许可模型；大文件放独立 git-annex 本地资产仓，不进 `nb9` / Git LFS。

## G-1 环境准备与资产仓初始化（2026-12-19，已完成）

- **git-annex 安装**：通过官方 `git-annex-installer.exe`（39.6 MB）静默安装成功，`git annex version` → `10.20261215-...`。原安装器要求 `C:\Program Files\Git`，而本机 Git 位于 `E:\Git`，已建目录联接 `C:\Program Files\Git` → `E:\Git` 后安装通过。
- **独立资产仓**：`E:\GitRepositories\MetaCourseDesign\nb9-assets-annex`（位于 `nb9` 之外，`git init -b main`）。
  - `git annex init "nb9-local-model-vault"` 成功；文件系统不支持 FIFO，自动进入 adjusted 分支 `adjusted/main(unlocked)`（文件为普通文件，便于 Unity/Blender 读取）。
  - 配置：`annex.largefiles=largerthan=1mb`、`annex.addunlocked=true`、`numcopies=2`；UUID `469fd747-1b15-478b-96aa-b7e0078a1a03`。
  - `README.md` 与 `manifest.json`（version 1，`existing_in_nb9=51`、`need_new=49`、`models=[]`）已提交，最新提交 `c7cbe54`。
- **试点验证**：
  - 小文件（<1 MB）走 Git 普通对象；2 MB `large.bin` 走 annex：`git annex add` → `whereis` 显示本地 1 份 → `fsck --fast` 提示仅有 1/2 副本（预期，备份远程尚未建）。
  - 目录特殊远程导出：`initremote ... type=directory exporttree=yes` + `git annex export HEAD --to ...` 导出普通文件树成功（导出文件 2,097,152 B），随后已移除试点远程并清理 `_pilot`。
- **未验证/待办**：`backup` 目录远程（需要移动硬盘/另一块盘，暂未接入）；模型下载尚未开始。

## G-2 下一步（模型筛选与下载）

1. 在开放许可来源（Smithsonian Open Access、Europeana、Zenodo、Sketchfab Open Heritage 等）筛选适合博物馆展陈、许可允许课程展示/再分发的模型，优先 glb/gltf，记录许可、来源 URL、作者/机构、署名要求。
2. 逐件下载到 annex 仓 `models/<id>/`，`git annex add` + `git commit`，记录 SHA256、bytes、三角面、贴图尺寸；同步更新 `manifest.json` 与本文件。
3. 达到约 49 件后统一评估分区（主展/扩展/新专题）、网页/Unity 接入与性能；未经确认不导入 `nb9` 主清单。
