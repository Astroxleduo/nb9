# 越窑青瓷双鹤纹瓜棱执壶 · celadon_crane_ewer

宁波博物院「东方神舟——宁波历史陈列」展品之一。越窑青瓷，五代至北宋风格，腹部两面刻划双鹤与流云。

## 一、形制与尺寸

| 项 | 数值 |
|---|---|
| 通高 | 200 mm（含盖钮） |
| 最大腹径 | 130 mm（半径 65 mm） |
| 口径 | 约 48 mm |
| 足径 | 约 52 mm |
| 壁厚 | 4 mm（恒定，内壁独立环） |
| 瓜棱 | 八瓣，凹槽深 6.2%（约 4 mm），窄槽型（`pow(|cos4θ|, 2.6)`） |

结构分件：壶身（回转 + 八棱调制）、壶流（曲线倒角圆管，根部 Ø18.8 → 口部 Ø14）、流口小盘、曲柄（Ø16.4 圆管）、覆碗形盖、宝珠钮、矮圈足外撇。

## 二、纹饰

腹部正反两面各一组「双鹤 + 流云」，另有次鹤一只作呼应。

**实现方式：贴图线描，不是几何刻划。** 在 2048² albedo 上按 UV 柱面展开定位（正面 u=0.25、背面 u=0.75，腹部 v≈0.25–0.55），以底色 52% 明度绘制鹤形（扁长身、S 颈、小头短喙、三根翅羽、两细腿）与卷云弧线，随后整体 0.5 px 高斯柔化。

绘制的两个关键补偿：
- **横向预压缩 0.47 倍**——柱面 UV 在腹部把周向弧长摊到 2048 px，横向被拉伸约 2.1 倍，不补偿会把鹤画成扁盘。
- **Blender 端 `img.reload()`**——`bpy.data.images.load(check_existing=True)` 会复用旧像素缓存，前 4 轮改贴图都没有生效，根因就在这里。

## 三、材质

M_Celadon_Crane，Principled BSDF：

- 底色：albedo 与 `#5C7A63`-系青绿按 0.16 混合（比前三件更淡，保留更多开片纹理）
- 粗糙度：rough 贴图重映射到 0.09–0.30
- 法线：normal 贴图，强度 0.09
- 次表面：权重 0.26，半径 (14, 23, 18) mm
- 清漆层：权重 0.34，粗糙 0.08
- IOR 1.52

## 四、渲染

Cycles CPU / 160 采样 / denoise / 1400² / AgX / Medium High Contrast / exposure −0.12。
四灯：Key（右上后 7.2W，暖）、Fill（左前 1.6W，冷）、Rim（右后 3.4W）、Top（0.42 m 顶光 2.2W）。地面为深灰 0.21、粗糙 0.44 的无限平面。

三张成图：`front`（85 mm 正视）、`3q`（85 mm 三分之四俯视）、`detail`（135 mm 近景，f/32，焦点落在腹部纹样）。

## 五、交付

| 文件 | 说明 |
|---|---|
| `celadon_crane_ewer.blend` | 完整场景，含灯光、相机、地面 |
| `celadon_crane_ewer.glb` | 单网格，18616 三角面，7.11 MB，含 PBR 贴图 |
| `celadon_crane_ewer_front.png` | 正视 |
| `celadon_crane_ewer_3q.png` | 三分之四 |
| `celadon_crane_ewer_detail.png` | 纹样近景 |
| `textures/` | albedo / rough / metal / normal 各 2048² |

## 六、迭代记录与已知不足

共 6 轮：① 首版流柄用自写扫掠，小半径端盖破面；② 改曲线倒角仍扁片（Bezier 自动手柄把折线拉成回环）；③ 双鹤放到 θ=0/π 即壶体左右两侧，不在可见面；④ 改 POLY 折线仍像乱线；⑤ 改贴图绘制，但贴图缓存未刷新，纹样不显示；⑥ 补 UV 横向压缩 + reload，纹样才出现。

**必须说明的不足：**

1. **双鹤是贴图线描，不是胎体刻划。** 放大看没有凹槽的阴影与积釉，线条是平的、浮在釉下，与真实「刻划花」的质感差距明显。真正做对需要在几何上开槽（布尔或位移），本轮未做。
2. **鹤形是简笔。** 长颈、身、翅羽、腿的骨架对，但没有翎毛、没有动态，更像示意符号。
3. **瓜棱偏弱。** 6.2% 的窄槽在 smooth shading + 正面主光下几乎读不出来，需要侧逆光才看得见。
4. **流与柄是光管。** 真实器物在流根、柄根有明显接胎痕和釉厚变化，这里没有。
5. 盖与口沿是硬接触，没有子口。

前三条建议在正式布展前重做，尤其是第 1 条——刻划纹是这个器物的核心识别特征。

## 七、精修版（T18-8 静态模型精修第三批，2026-12-16）

> 针对前文「双鹤只是贴图线描、单网格不可编辑」两项核心不足：把原单网格 `YW_Crane_Ewer` 拆为 **5 个可编辑对象**（原 **18,616 三角面全部保留**），新增腹部前后**几何浅浮雕双鹤流云**、盖沿子口、流根泥条圈与 refined 积釉贴图（**合计新增 1,368 面 → 19,984 面 ≤ 提示词上限 2 万**）。原 `.blend` / `.glb` / 三张原图 / `textures/` 均未改动，精修版全部另存 `*_refined*`。

### 7.1 对象拆分（原 11 个连通分量 → 5 个对象）

| 对象 | 原面数 | 三角面 | 内容 |
|---|---:|---:|---|
| `YW_Body` | 6,800 | 13,600 | 瓜棱壶身 + 短颈 + 口沿 + 内壁（主回转体） |
| `YW_Lid` | 774 | 1,908 | 覆碗形盖（482 面）+ 宝珠钮（194 面）+ 盖内子口圆筒（98 面） |
| `YW_Spout` | 596 | 1,172 | 多段弯流（576 面）+ 流根/流口端面（10 面 ×2） |
| `YW_Handle` | 596 | 1,172 | 扁带曲柄（576 面）+ 柄根上下端面（10 面 ×2） |
| `YW_Foot` | 290 | 764 | 矮圈足 |
| **合计** | **9,056** | **18,616** | 与原单网格完全守恒（逐对象核对未减面） |

### 7.2 新增细节与材质（+1,368 三角面）

| 对象 / 项 | 父对象 | 新增三角面 | 内容 |
|---|---|---:|---|
| `YW_Crane_Pair` | `YW_Body` | 1,064 | 腹部前后（世界 -Y / +Y，u=0.25 / 0.75）各一组**双鹤 + 流云几何浅浮雕线**：20 条折线/面 ×2 面，经 `YW_Body.ray_cast` 投射贴合瓜棱外表面；三角截面凸棱宽 **1.1 mm**、凸起 **0.55 mm**、采样步距 3.0 mm；材质 `M_Celadon_Crane_Relief`（线性深青绿 `(0.065, 0.135, 0.095)`、`Mix` 系数 0.78，示意刻线处积釉） |
| `YW_LidLip` | `YW_Lid` | 160 | 盖口外沿滚边子口圆环（major r 25.4 mm / 线径 1.2 mm，20×4 环面），柔化盖与口沿硬接触 |
| `YW_RootBead` | `YW_Body` | 144 | 流根按压泥条圈（major r 10.6 mm / 线径 1.5 mm，18×4 环面，沿流轴 `(0.695,0,0.719)`），示意流根接胎痕 |
| `M_Celadon_Crane_Refined`（原 `M_Celadon_Crane.011` 重命名） | — | — | 由原 2048² albedo 生成 packed **`celadon_crane_ewer_refined_albedo.png`**（不覆盖原 textures）：在 8 道瓜棱凹槽（u=0, 0.125, …, 0.875，腹部 v≈0.10–0.62）压深积釉（趋近 `#5C7A63`）并叠纵向流釉条纹；圈足/肩颈/盖沿另有轻微积釉带；`Mix` 系数 0.16、粗糙度/法线/次表面/清漆/IOR 保持原设置 |
| `M_Celadon_Crane_Relief` | — | — | 复制自精修釉面材质：共享 refined albedo / rough / normal，仅将 `Mix` B 改为深青绿线性色并提高混合，形成可读的刻线积釉色 |

保留原材质 `M_Celadon_Crane_Refined`、`M_Celadon_Crane_Relief` 两种；子对象挂在对应父对象下并置于 `Refined_Details` 集合，带 `REFINED=1` / `REFINED_NOTE` / `REFINED_TRIS` 属性。壶体 4 段式 UV（柱面 + 高度 `v=5.1512z+0.006`）保持，新增件按同套柱面映射。

### 7.3 交付物与复现

| 文件 | 说明 |
|---|---|
| `build_refined.py` | 可复现脚本：`blender -b celadon_crane_ewer.blend --python build_refined.py`（`-- --preview` 700² 预览到 `%TEMP%`；`-- --render-stills` 出 3 张 1400² 正式图） |
| `celadon_crane_ewer_refined.blend` | 精修源场景（5 原分件 + 3 新件 + 原灯光/地面/世界 + `Refined_CAM`；**被 `.gitignore` 忽略，本地保留**） |
| `celadon_crane_ewer_refined.glb` | **8 节点**（`YW_Body` 子节点 `YW_Crane_Pair`/`YW_RootBead`；`YW_Lid` 子节点 `YW_LidLip`；`YW_Spout`/`YW_Handle`/`YW_Foot` 独立）/ 8 mesh / **19,984 三角面** / 2 材质 / 3 内嵌贴图 / **7.65 MB**（8,018,892 bytes，LFS；不含相机/灯光/地面） |
| `celadon_crane_ewer_refined_front.png` | 正视 85 mm（1400×1400，Cycles 160 spp / AgX Medium High Contrast / exposure −0.12，LFS） |
| `celadon_crane_ewer_refined_3q.png` | 三分之四俯视 85 mm（az −72° / el 14°，1400×1400，同上） |
| `celadon_crane_ewer_refined_detail.png` | 双鹤纹近景 135 mm f/32（焦点前腹浮雕，1400×1400，同上） |

### 7.4 校验与原资产保护

- 构建校验：`baseline faces 9056 tris 18616` → 5 分件 `YW_Body 13600 / YW_Lid 1908 / YW_Spout 1172 / YW_Handle 1172 / YW_Foot 764` 合计 18,616；新件 `YW_Crane_Pair 1064 / YW_LidLip 160 / YW_RootBead 144`；`total tris 19984 ≤ 20000`。
- GLB 魔数 `glTF` v2，8 nodes / 8 meshes / 19,984 tris / 2 materials（`M_Celadon_Crane_Relief`、`M_Celadon_Crane_Refined`）/ 3 images；3 张 PNG 均 1400×1400、非空（1.71–1.81 MB）；700×700/24 spp 预览与正式图核对主体完整、盖钮/流口/底足不裁切、双鹤纹可读。
- 原 `celadon_crane_ewer.glb` 7,451,256 bytes（1 节点 / 3 张贴图）、原三张渲染图（2.06 / 1.99 / 1.97 MB）、`textures/` 与 `celadon_crane_ewer.blend` 未改动。

### 7.5 仍保留的已知不足

1. 双鹤纹为**几何化浅浮雕线**，非真实胎体深刻/羽状刻划，近看可见折线分段与三角截面反光，鹤形仍属示意而非精细翎毛；2. 原 albedo 中旧的贴图简笔双鹤仍保留（不覆盖原贴图，仅在其上覆盖几何浮雕，局部可见旧线描）；3. 瓜棱凹槽积釉为贴图高度带近似，未逐槽 AO/曲率烘焙；4. 流根泥条圈为圆环示意，柄根上下两端接胎痕未逐处加泥条；5. 壶盖宝珠钮/曲柄主体造型保持原样未重塑；6. 尚未做拆解动画（现 5 分件已具备按 Body/Lid/Spout/Handle/Foot 拆解的基础）；7. 未在 Unity 场景替换为 refined 资产。
