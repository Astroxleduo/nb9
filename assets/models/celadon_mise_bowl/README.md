# celadon_mise_bowl 越窑秘色瓷碗

对应提示词：[模型提示词/宁波博物馆_展品建模提示词.md](../模型提示词/宁波博物馆_展品建模提示词.md) 第 8 条

| 项目 | 数值 |
| --- | --- |
| 分类 | vessel |
| 材质 | celadon |
| 尺寸 | 最大径 160 毫米，高 60 毫米 |
| 三角面 | 4348（预算 12000） |
| 贴图 | 四张 2048² PBR，已 packed 进 .blend |
| 交付 | `.blend`、`.glb`、三张预览图 |

## 结构

- `YW_CeladonMiseBowl` 顶层对象，4348 三角面

## 生成方式

本件由脚本生成，不是手工建模：

```bash
python _kit/texgen.py --type celadon --prefix celadon_mise_bowl --out assets/models/celadon_mise_bowl/textures
blender --background --python _kit/build_one.py -- --item celadon_mise_bowl
```

## 已知不足

- 造型为参数化还原，纹饰按同类器型合理补充，未按实物逐点对位。
- 无铸造/烧造瑕疵、无使用痕迹，表面细节靠贴图承担。
- 展柜旋转时背面与正面同精度（回转类天然满足，体块拼装类需复核）。
