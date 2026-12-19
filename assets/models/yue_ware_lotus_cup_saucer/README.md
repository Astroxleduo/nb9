# 越窑青釉荷叶带托茶盏 · 交付说明

> **示意性复刻**：本器型以唐代越窑青瓷为参照作示意性复刻，不对应任何一件具体馆藏文物。
> 展签、图录、Unity 场景中均以「示意性复刻」标注。

---

## 1. 交付文件

| 文件 | 说明 |
|---|---|
| `yue_ware_lotus_cup_saucer.blend` | **主文件（可编辑）**。Blender 4.2.23 LTS / Cycles / 米制 / Z 轴向上。含完整程序化节点材质、灯光、相机、450 帧动画、展签文字对象（字体已打包，跨机打开不丢中文字形）。 |
| `yue_ware_lotus_cup_saucer.glb` | **Unity 用模型**。glTF 2.0，内嵌贴图与**单一合并动画 clip `Scene`**，材质分球命名、可整体替换。 |
| `textures/` | 6 组贴图（Base Color / Roughness / ORM），1024² PNG，供 Unity 端复用或替换。 |
| `stills/` | Cycles 成片静帧 3 张，1280×720 / 64 samples / 降噪：`still_01_turntable_f001.png`（转台）、`still_02_lift_f220.png`（升起）、`still_03_section_f330.png`（剖切）。 |
| `preview/` | 动画预览视频 `yue_ware_preview.mp4`：640×360 / 8 samples / 15 fps / 15 秒，覆盖转台—升起—剖切三段。 |
| `README.md` | 本文件。 |

> 仓库策略说明：本仓库提交了 `.glb` 与 `README.md`；`.blend` 源文件按 `.gitignore` 规则不入库（需本地/网盘保存），上表中的 `textures/`、`stills/`、`preview/` 为交付时另行提供的配套大文件，同样未纳入 Git（见 `docs/design/assets.md`）。

---

---

## 2. 器型规格对照

| 项目 | 规格 | 实现 |
|---|---|---|
| 茶盏口径 | 0.120 m | 荷叶瓣尖处直径 0.1200 |
| 茶盏高 | 0.065 m | 瓣尖最高点 0.0651，口沿基准面 0.0610 |
| 茶盏足径 | 0.045 m | 圈足外径 0.0450 |
| 花口 | 五出荷叶形 | 径向摆幅 ±3.8 mm，瓣间为窄而圆的凹槽，衔接平滑无硬棱 |
| 花瓣起伏高差 | 8 mm | 瓣尖 +4.0 mm / 凹缺 −4.0 mm（峰值-谷值 8.0 mm） |
| 腹壁压棱 | 五道浅压棱 | 与花口同相位，棱高 1.3 mm，分布在腹段 z = 24–46 mm，向口沿与圈足两端自然收没 |
| 盏壁厚 | 4 mm | 外轮廓沿法向内偏移 4 mm 生成内壁，逐点等厚（口沿实测 ≈ 4.15 mm） |
| 圈足高 | 8 mm | 足底 z=0 至盏底外表面 8.3 mm（8 mm 裸露圈足 + 0.3 mm 咬合） |
| 盏托口径 | 0.160 m | 荷叶瓣尖处直径 0.1600 |
| 盏托高 | 0.028 m | 荷叶瓣尖最高点 0.0280 |
| 承盏圈 | 直径 0.050 / 深 6 mm | 托面中央圆形凹圈，中心深 6.0 mm，杯足落于圈内 |
| 盏托花口错位 | 半个瓣距 | 盏瓣心 0°/72°/…，托瓣心 36°/108°/…，正好互补 |
| 托壁厚 / 圈足 | 4 mm / 8 mm | 同上 |
| 支烧痕 | 5 个细小深色斑点 | 圈足底面均布 5 点，程序化生成 |

**可分可合**：茶盏（含独立圈足对象）与盏托为两件，可分离陈列；默认状态杯足坐入托的承盏圈。

---

## 3. 文件结构

```
YueWare_Cup_Saucer (Scene)
├─ Cup            集合：茶盏
│   ├─ Cup            盏身（空心，壁厚 4 mm，含花口与腹壁压棱）
│   └─ Cup_Section    沿中轴剖开的半盏（10–15 s 用）
├─ Saucer         集合：盏托
│   ├─ Saucer         托盘（含承盏圈、五出荷叶边）
│   └─ Saucer_Foot    托的圈足
├─ Foot           集合：茶盏圈足
│   └─ Foot           圈足（高 8 mm，足底露胎 + 5 支烧痕）
├─ Stand          集合：展台
│   └─ Stand          陈列展台底座（Ø176 mm，高 30 mm）
└─ Studio         集合：灯光 / 相机 / 背景 / 展签
    ├─ Key_Softbox  顶部柔光箱
    ├─ Rim_A / Rim_B  两侧轮廓光
    ├─ Fill         正面补光
    ├─ Section_Fill 剖面补光（让 4 mm 胎壁可读）
    ├─ Backdrop     浅灰无缝渐变背景（自发光）
    ├─ Camera       85 mm 三分之四俯视
    └─ Exhibit_Label 展签文字（默认不参与渲染，可在文件内编辑）
```

**父子层级（与 Unity 导入层级一致）**

```
Stand → Saucer → Cup → Foot
             ├→ Saucer_Foot
             └→ Cup_Section
```

---

## 4. 材质

### 4.1 Blender 端（程序化节点，无外部贴图依赖）

全部为程序化节点（Principled BSDF + Voronoi / Noise / AO / Pointiness）：

- **M_Cup_Glaze / M_Saucer_Glaze**（盏与托**分材质球**，便于整体替换）
  - 基色在 **#6E8F7B ↔ #8FAF96** 之间随大尺度噪声轻微漂移；
  - 曲率与 AO 共同驱动**积釉**：凹处釉色更深、饱和度更高；
  - **开片**用 Voronoi「Distance to Edge」生成稀疏细裂纹（尺度 150，线宽约 0.2 mm），**仅改变颜色与粗糙度**，不改变几何；
  - 粗糙度基准 0.15，裂纹线内提升至约 0.45；
  - 轻微次表面散射（Subsurface Weight 0.13，半径约 0.3 mm），模拟薄釉透光。
- **M_Cup_Body / M_Saucer_Body**（露胎）：粗糙灰黄无釉材质（#9E9276–#BCAF91），粗糙度 0.80–0.93，细微颗粒凹凸 + 5 个深色支烧痕斑点。
- **M_Cup_Section**（剖切面）：按顶点色通道 R 记录「壁层位置」，外侧/内侧各留薄釉层，中部为胎体本色，用以显示 **4 mm 胎壁与内外釉面层次**。
- **M_Stand / M_Backdrop**：展台与背景的哑光深灰 / 浅灰自发光。

### 4.2 GLB / Unity 端（贴图，非烘焙）

glTF 不支持程序化节点，因此 Unity 端材质改用**贴图驱动**。
贴图由脚本 `build/make_textures.py` + `build/make_orm.py` **在 UV 空间直接数值生成**（numpy 合成，非 Cycles 烘焙），
以保证与 Blender 端观感一致：

| 贴图文件 | 内容 |
|---|---|
| `cup_glaze.png` / `saucer_glaze.png` / `cupsec_glaze.png` | 釉面 Base Color：#6E8F7B↔#8FAF96 漂移 + 积釉加深 + 开片裂纹网络 |
| `cup_body.png` / `saucer_body.png` | 露胎 Base Color：灰黄胎色颗粒 + 5 处支烧痕斑点 |
| `cupsec_face.png` | 剖切面 Base Color：外皮 / 内皮 / 胎体三层带状分布 |
| `*_rough.png` | 单通道粗糙度（G）便于直接使用 |
| `*_orm.png` | 打包图：**R = AO，G = Roughness，B = Metallic**，供 glTF 标准 `metallicRoughness` 通道直接识别 |

---

## 5. 灯光与相机

- Cycles，CPU，AgX（Base Contrast）色彩变换，渲染开启去噪。
- **顶部柔光箱**：0.40 × 0.40 m 面光源，位于展台上方，色温微暖。
- **两侧轮廓光**：左右各一矩形面光源，冷/暖各偏一点，勾出釉面反光与荷叶边轮廓。
- **正面补光**：相机轴线方向的低强度面光源，专为让剖切面（4 mm 胎壁）读得清楚。
- **背景**：自发光无缝背景板（地面 + 圆角过渡 + 竖墙），垂直方向浅灰渐变，无接缝。
- **相机**：85 mm / 36 mm 传感器，方位角 54°、俯角 30°、距离 0.70 m 的三分之四俯视；景深关闭，保证展陈全景清晰。升起段相机自动后撤并抬高（0.70 → 0.98 m，俯角 30° → 22°）以跟住升起的茶盏；剖切段再拉远 0.16 m 后复位。

---

## 6. 动画（450 帧 / 30 fps / 15 秒）

| 时间 | 帧 | 内容 |
|---|---|---|
| 0–5 s | 1–150 | 整器转台一周（360°），展示花口起伏与积釉；匀速线性插值 |
| 5–10 s | 150–300 | 茶盏沿 Z 轴升起 **0.12 m** 并缓慢自转一周，露出盏托承盏圈与圈足，随后落回承盏圈；相机同步后撤抬高跟拍 |
| 10–15 s | 300–450 | 茶盏沿中轴剖开一半，露出 **4 mm 胎壁与内外釉面层次**；相机同时拉远后复位回初始机位 |

剖切实现：`Cup_Section` 为同一截面生成的半盏网格（含剖面盖），与整盏共用同一套顶点色与材质，切换时形体、釉色、裂纹连续；
切换通过 scale 互换完成（整盏 299–307 帧缩至 0，半盏 305–315 帧放大至 1），因此 Blender 与 Unity 两端行为完全一致。

---

## 7. 三角面统计

| 对象 | 三角面 |
|---|---|
| Cup | 8,200 |
| Cup_Section | 4,180 |
| Saucer | 6,200 |
| Foot | 800 |
| Saucer_Foot | 800 |
| Stand（展台） | 384 |
| **器物合计** | **20,564** |
| Backdrop（背景板） | 20 |

远低于 2.5 万上限；任意时刻可见器物三角面约 16,384（全盏 + 托 + 两只圈足）。

---

## 8. Unity 使用说明

1. 导入 `yue_ware_lotus_cup_saucer.glb`。GLB 内已包含 15 秒动画（转台 / 升起 / 剖切三段），
   导出时使用 **SCENE 模式 + 不按对象拆分**，因此整段动画被合并为**唯一一个 AnimationClip：`Scene`**（7 条通道：Cup / Cup_Section / Saucer / Camera 的位移·旋转·缩放）。
   Unity 导入后直接使用该 Clip 即可，无需手动拼接多段。
2. **材质分球**：GLB 内为 6 个独立材质球，互不共享，可按需求整球替换：
   - `EXP_M_Cup_Glaze`（盏釉）、`EXP_M_Cup_Body`（盏露胎）
   - `EXP_M_Saucer_Glaze`（托釉）、`EXP_M_Saucer_Body`（托露胎）
   - `EXP_M_Cup_Glaze_SKIN`（半盏釉，与整盏同参数）
   - `EXP_M_Cup_Section`（剖切胎壁面）
   另有 `M_Stand`（展台）与 `M_Backdrop`（背景）为纯色参数材质，Unity 端可按需替换。
3. **网格与材质对应**：
   | 网格 | 材质槽 |
   |---|---|
   | `Cup_Mesh` | EXP_M_Cup_Glaze |
   | `Cup_Section_Mesh` | EXP_M_Cup_Glaze_SKIN + **EXP_M_Cup_Section（第二个 primitive，剖切胎壁）** |
   | `Foot_Mesh` | EXP_M_Cup_Body |
   | `Saucer_Mesh` | EXP_M_Saucer_Glaze |
   | `Saucer_Foot_Mesh` | EXP_M_Saucer_Body |
   | `Stand_Mesh` | M_Stand |
   | `Backdrop_Mesh` | M_Backdrop |
4. 若需更精细的釉面表现，可在 Unity 端自行绘制青釉材质并整体替换上述材质球——几何与 UV 已按器物分区铺好（`UVMap`），可直接贴图。
5. 注意：glTF 不支持次表面散射与程序化节点，Unity 端的釉层通透感需靠材质自行补足（可在 Shader 中加入 Translucent 或 Fresnel 项）。
6. 场景单位为米；Unity 端请确认导入缩放为 1.0。
7. GLB 内**不含**展签文字对象（文字在 .blend 中，导出时会转成上万面的网格，故已剔除）；展签文案见本文第 9 节。
8. **相机与灯光**：Unity 的 glTF 导入器默认忽略 glTF 相机与灯光，请在 Unity 端另建相机（建议 85 mm 等效、FOV 约 23.9°）与三点布光，或直接使用 `.blend` 中的灯光参数（Key_Softbox 1.6 W、Rim_A 0.45 W、Rim_B 0.40 W、Fill 0.22 W、Section_Fill 1.1 W，均为面光源）。
9. **合规性**：本 GLB 已通过 Khronos 官方 `gltf-validator` 2.0.0 校验，**0 error / 0 warning**（仅提示 5 个灯光扩展节点与展台网格未使用 UV，属正常现象）。

---

## 9. 展签文本（已写入 .blend 的 Exhibit_Label 文本对象）

```
越窑青釉荷叶带托茶盏
示意性复刻 · 非出土实物
唐代越窑青瓷风格｜口径 12cm｜高 6.5cm｜足径 4.5cm
```

字体：Noto Serif CJK SC Bold（已打包进 .blend）；对象默认 `hide_render = True`，仅作编辑参考，可在 Outliner 中打开渲染开关。

---

## 10. 复现脚本（build/）

| 脚本 | 用途 |
|---|---|
| `parts/p01–p05.py` → `build_scene.py` | 建模、材质、灯光、相机、动画全流程（合并后单文件运行） |
| `make_textures.py` / `make_orm.py` | UV 空间数值生成 Base Color / Roughness / ORM 贴图 |
| `export_glb2.py` | 贴图化材质替换 + 单一 clip 动画导出 GLB |
| `render_stills.py` / `render_preview.py` | 静帧与预览视频渲染 |
| `fix_label.py` | 展签字体与文案更新（已执行） |
| `final_check.py` | .blend 全量终检：集合 / 层级 / 面数 / 尺寸 / 材质 / 灯光 / 相机 / 关键帧 |
| `run_validator.js` | 调用 Khronos `gltf-validator` 校验 GLB 合规性 |

重建命令：

```bash
cd build
cat parts/p01.py parts/p02.py parts/p03.py parts/p04.py parts/p05.py > build_scene.py
blender --background --factory-startup --python build_scene.py
python3 make_textures.py && python3 make_orm.py
blender --background ../output/yue_ware_lotus_cup_saucer.blend --python export_glb2.py
```
