# 圆明园青铜鎏金佛塔 · Unity / VR 使用说明

## 一、交付内容

```
unity/
  Assets/Artifacts/Pagoda/
    pagoda.fbx                      模型（含 UV，贴图外挂同级目录）
    texture_pbr_20250901.png        基础色（Base Color）
    texture_pbr_20250901_normal.png 法线
    texture_pbr_20250901_metallic.png  金属度
    texture_pbr_20250901_roughness.png 粗糙度
  Assets/Scripts/
    PagodaScaleNormalizer.cs   归一化高度、落地、居中、自动扶正、防躺倒
    PagodaTurntable.cs         缓慢自转，可开关（VR 手柄可调用）
  Assets/Editor/
    PagodaSceneBuilder.cs      菜单一键搭展台 + 三点光 + 观看机位
3d/
  pagoda.glb   同一模型的 GLB 版，已转为 Y 轴朝上、底面归零，可直接拖进任何 glTF 查看器
  预览与网页查看器见同级目录
```

### 模型规格

| 项目 | 值 |
|---|---|
| 三角面 | 300,000（单网格、单材质） |
| 贴图 | 基础色 / 法线 / 金属度 / 粗糙度，各 4096 级 |
| 生成时尺寸 | 高 0.921，宽 0.625，深 0.524（无单位，脚本会拉到 2 m） |
| GLB 坐标 | 已转 Y-up，底面 y=0，水平居中 |
| FBX | 顶点为 Z-up，已带 `autoFixOrientation` 自动扶正 |
| 包含内容 | 塔本体 + 两侧象牙 + 木质底座 + 塔前小供器 |

> 贴图单张最大 19 MB，导入 Unity 后请把 Max Size 设为 2048、开启 Crunch/平台压缩，否则包体会偏大。FBX 56 MB 属于高模，建议在导入后另存为 Prefab 变体并开启 Static Batching。

## 二、导入步骤

1. 新建项目：推荐 **Unity 2022.3 LTS**，模板选 **3D (URP)** 或 **3D Core** 均可。
2. 把 `Assets` 文件夹整个拖进项目根目录，保持目录结构。
3. 选中 `pagoda.fbx`，在 Inspector 的 **Model** 页按下表设置，然后 Apply：

| 选项 | 值 | 说明 |
|---|---|---|
| Scale Factor | 1 | 真实尺度由脚本统一归一化 |
| Convert Units | 勾选 | |
| Import Cameras / Lights | 取消 | |
| Mesh Compression | Off | 压缩会破坏塔刹细密的相轮 |
| Read/Write | 关闭 | 省内存；需要改网格时再开 |
| Generate Colliders | 取消 | 由 Editor 脚本按需添加 MeshCollider |
| Normals | Import | |
| Tangents | Calculate Mikktspace | 法线贴图必需 |
| Materials → Location | Use External Materials (Legacy) | 便于替换为 URP/Lit |

4. 贴图导入设置：Base Color 与 Metallic/Smoothness 勾选 **sRGB**，Normal Map 的 Texture Type 改为 **Normal map**，Max Size 建议 2048。
5. 如果用的是 URP：把生成的材质 Shader 从 `Standard` 换成 `Universal Render Pipeline/Lit`，Base Map / Normal Map / Metallic-Smoothness 一一对应。URP 下别忘了把项目里已有的 URP Asset 勾上。

## 三、尺度与站位（VR 里最影响观感的一步）

- 实物通高约 **2 米**（连座），这是本项目的基准。
- 挂上 `PagodaScaleNormalizer` 后会在运行时把包围盒高度精确拉到 2.00 m，并把底部对齐 y=0、水平居中——不用手动拖缩放。
- VR 视高按 **1.6 m** 设置（`Camera Offset` 的 Y）。观者站在塔前 1.2–1.5 m 处，略微仰视塔刹，和枫丹白露宫展柜前的实际观感接近。
- 建议加一个 0.9 m 高的展台（Editor 脚本会自动生成），把塔抬高到接近视线高度，避免全程低头。

## 四、VR 配置

1. Package Manager 安装 **XR Interaction Toolkit** 与 **OpenXR Plugin**。
2. Project Settings → XR Plug-in Management → 勾选 OpenXR，启用头显对应的交互配置（Quest 走 Meta Quest Support，PC VR 走 SteamVR/Meta）。
3. 场景层级：`XR Origin (VR)` → 其下 `Camera Offset` → `Main Camera`。
4. 渲染：URP 下勾选 **Single Pass Instanced**（Quest 用 Multi-view），否则双目会掉一半帧。
5. 性能预算参考：30 万面单物体 + 2K PBR 贴图，在 Quest 3 这类一体机上属于可接受范围；若掉帧，先降贴图到 1024，再考虑加 LOD。

## 五、已知限制（请务必先看）

- **底部前方有一个多余的白灰色团块**。那是原图前景里一团失焦的物体，被一起重建了。模型是单一网格，无法单独删除；最省事的办法是让模型底部下沉 3 cm 埋进展台（`PagodaScaleNormalizer` 的 `sinkIntoPlinth` 默认 0.03，调大到 0.05 可完全遮住）。若要彻底清除，在 Blender 里进编辑模式框选删除即可。
- 这个模型是 **AI 依据单张正面照片生成的形制复原**，不是激光扫描，也不是摄影测量。它解决的是"能在 VR 里转着看、有体积和质感"，**不能用于尺寸测绘、纹样比对或学术引用**。
- 参考图只有正面与左前侧，**背面、塔内、顶部俯视没有任何图像依据**，这些区域是模型自行推断的，可能与实物差异较大。
- 塔身镶嵌的绿松石、龛内佛像、须弥座上的纹样，在原始照片里分辨率不足（塔体在图中仅约 500 像素高），模型上属于"印象式还原"。
- 塔两侧的象牙与青铜雕龙**没有包含在模型内**，它们是独立陈设。需要的话可以再单独生成，或用简单几何体替代（象牙用弯曲圆柱，龙用占位体）。
- 若导入后发现模型整体倒置或侧躺，是 FBX 轴向差异，在模型根节点把 Rotation X 设为 90 或 -90 即可，`PagodaScaleNormalizer` 会按包围盒重新贴合地面。

## 六、许可证与用途

模型由 AI 生成，纹理来源于公开新闻报道中的照片（摄影者包括 SiefkinDR 等），仅建议用于个人学习、展示与教学。若要公开展出或商用，请自行确认照片版权，并注明"形制复原模型，非实物扫描"。
