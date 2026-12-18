# 子乍弄鸟尊 · 素材归档（无可用 glb）

> 2026-12-18 阶段 A-2 整理记录。本目录**不是**可加载展品，未进入主清单 `backend/content/exhibits.json`，也未参与 Unity 分批加载。

## 现有文件
| 文件 | 大小 | 说明 |
| --- | ---: | --- |
| `子乍弄鸟尊_兼容版.fbx` | 3.87 MB | 外部 FBX 素材（兼容版），未做本项目的单位/朝向/材质规范转换 |
| `bronze_albedo.png` | 137 KB | 青铜基色贴图 |
| `bronze_height.png` | 161 KB | 高度图 |
| `bronze_roughness.png` | 134 KB | 粗糙度贴图 |

## 判定
- 目录内没有任何 `.glb/.gltf`，Unity（glTFast）无法直接加载；FBX 转换需要 Blender 或其它转换工具。
- 当前阶段禁止 Blender 建模/精修，**本轮不做转换**，仅保留素材。
- 建议：需要上展时，按「只读转换」授权走一次 FBX→glb（含单位/朝向/材质校验），或另找可用的现成 glb。

## 相关
- 扩展资产总索引：[`../EXTENDED.md`](../EXTENDED.md)、[`../extended_index.json`](../extended_index.json)
