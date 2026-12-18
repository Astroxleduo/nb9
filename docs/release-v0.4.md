# v0.4 发布说明（草案，待 Play 验收后打 tag / 发布）

> 状态：**代码已合并进 `main` 并推送（`e4bb766`），尚未打 tag、未创建 GitHub Release。**
> 原因：本轮不做 Unity Play 实机验收（编辑器 PID 33236 由用户占用，且用户要求不接管桌面），按流程暂缓发布；见 `docs/重大决策待确认.md` M12。
> 日期：2026-12-18

## 一、本版亮点

1. **主清单扩到 31 件**：19 件宁波博物馆展品 + 12 件圆明园十二兽首转换版（`zodiac_*`），`backend/content/exhibits.json` version **8**，7 个换展预设（新增 `zodiac`）。
2. **兽首专题区落位**：12 件移入北侧专题区（`z=-24.2/-18.8` 两排、6 列、`scale 1.7` ≈0.75 m 高、面向入口），与 19 件宁波展品、12 块展板无重叠（展品间最小 4.40 m、展品↔展板 2.50 m）。
3. **批次按展区分组**：`batch-1..3` 宁波 7/7/5，`batch-4..5` 兽首 7/5，共 5 批 **7/7/5/7/5**，不再跨区混批（每批 ≤7 不变）。
4. **T25 放大观察界面重做**：进入观察即隐藏全景 HUD 顶栏/9 个展区页签/准星；按 UI 安全区（92/136/56 px）重算入画距离（`fitMargin` 1.18、包围盒半高与 XZ 投影半径取大），解决银殿底部被页签栏切掉；128² 径向渐晕替代 52% 纯色遮罩；`ExhibitLighting` 观察态改为顶前方 92° 柔光；右上「自动旋转/复位/返回」+ 倍率与角度读数；右下信息卡带「推测复原 · 非文物实测」徽标；F1 快捷键浮层；新增 R/Home/Tab。
5. **扩展资产整理（不进主展厅）**：`assets/models/extended_index.json` + `EXTENDED.md` 登记 20 件（早期机械 6 件 262,249 面 + 开放许可 14 件 1,699,938 面，合计 1,962,187 面 / 约 91.6 MB），逐件含来源、许可、面数、建议用途；`zizha_niaozun` 仅 FBX+贴图，归档说明不转换。

## 二、数据与校验

| 项目 | 结果 |
| --- | --- |
| `GET /exhibits` | version **8** / **31 件** + 12 块展板 |
| `GET /exhibits/batches` | 5 批 **7/7/5/7/5** |
| `GET /exhibitions/presets` | 7 个（all / focus / bronze / celadon / silver / folk / zodiac） |
| 资产完整性 | 31 件 `model` + `cover` 全部存在，GLB 魔数 `glTF` 全通过；清单声明三角面合计 **925,293** |
| `pytest` | **39 passed, 1 warning** |
| Roslyn 静态编译 | `Assets/Scripts` 27 个运行时脚本 **exit 0** |

## 三、已知限制 / 未验证

- **Unity Play 实机未验证**：31 件是否全部加载、兽首朝向/是否悬空或穿墙、首屏批次与帧率、T25 新界面观感，均需一次 Play 确认（截图 `docs/images/t25-inspect-after.png` 待补）。
- **PICO 真机 / Android APK** 未构建验证。
- **T12 实时拆解入口**仍缺 UI 挂载（`ExhibitInfoPanel.cs` 为远端版本，无拆解按钮），5 件 `*_explode.glb` 与控制器脚本在库。
- 扩展资产 20 件未接入主展厅，特别展入口待做（M11）。
- 旧 `docs/exhibit-preview.html`（10 MB）等历史文件未清理（D8）。

## 四、升级/回滚

- 升级：`git pull` 后重启后端（`backend/.venv/Scripts/python.exe -m uvicorn app.main:app --host 0.0.0.0 --port 8000`），清掉 Unity 旧缓存（`%LOCALAPPDATA%Low\DefaultCompany\qmyyz\cache\exhibits\v5`）再进 Play。
- 回滚：主清单可回退到 `version 7`（`git show v0.3:backend/content/exhibits.json`）；旧 T23 十二兽首仍完整保存在 `assets/models/_archive/yuanmingyuan_zodiac_t23_legacy/`。
- 旧 tag `v0.2` / `v0.3` 不动。

## 五、发布步骤（Play 通过后）

```powershell
git tag -a v0.4 -m "NB9 v0.4：31 件主清单、兽首专题区、扩展资产索引、T25 放大观察精修"
git push origin v0.4
gh release create v0.4 --title "NB9 v0.4" --notes-file docs/release-v0.4.md
git push origin --delete feature/asset-integration
git branch -d feature/asset-integration
```