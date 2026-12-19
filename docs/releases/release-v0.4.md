# NB9 v0.4 发布说明

> 日期：2026-12-18　｜　对应 `main` 提交：`329b62a`（含 T26 全模型网页、Draco 5.2.0、入口陈设与小批次、E-1/E-2 语音导览）
> 发布依据：用户已授权「重大更新完成后即可继续发 Release，不强制先做 Unity Play 验收」（`docs/planning/重大决策待确认.md` M12）。

## 一、本版亮点

1. **主清单 v8 / 31 件 + 12 展板**：19 件宁波博物馆展品 + 12 件圆明园十二兽首；7 个换展预设（all / focus / bronze / celadon / silver / folk / zodiac）；后端 5 个内容批次 7/7/5/7/5；`pytest 48 passed`。
2. **Unity 展厅与性能优化**：
   - 主厅每批 3 件（31 件→11 个运行时批次）、`loadRadius 9 m` / `unloadRadius 14 m`、`maxLoadedBatches=2`（同屏最多驻留约 6 件），单批串行并逐件让帧；
   - 特别展 20 件（17 件展品分 6 个 3 件小批次 + 3 件入口大厅场景陈设），`maxLoadedBatches=2`、开场不预载；
   - 早期 2 台 E61 咖啡机置于入口大厅西侧新建 `Decor_CafeCounter` 矮柜台面，落地长摆钟立于入口大厅东侧（非展品：无展台/铭牌/聚光灯，可点击查看许可与来源）；
   - 嵌入 `com.unity.cloud.draco 5.2.0` + `glTFast 6.4.0`（Burst 1.8.21），8 件 Zenodo Draco 模型已可真实解码，失败保留占位与许可署名；Play 实测主厅/特别展驻留 ≤2 批、`placeholder=0 fail=0`（入口陈设与特别展 6 批均已验证）。
3. **T26 全模型图鉴（网页）**：`docs/exhibit-preview-v2.html` + `docs/exhibit-preview-data.js` 支持 51 件可加载模型（主展厅 31 / 开放许可 14 / 课程早期 6）+ 12 展板，分类/搜索/详情懒加载/5 件实时拆解/移动端；API `/exhibits` + `/exhibits/extended` 与静态回退均可用；主文件 <1 MB；许可署名与「推测复原，非文物实测」标注完整。
4. **T27 语音导览 E-1 / E-2**：31 件主展品中文口播稿（`docs/design/audio-scripts.md`、`audio-scripts.json`，182–204 字/估算 45.5–51.0 秒；5 件推测复原逐字含「推测复原，非文物实测」）+ 31 条离线 MP3（`docs/audio/<id>.mp3`，64 kbps 单声道，单条 276–390 KB，共 9.61 MB，LFS）+ `voice_index.json` 与两套只读校验脚本通过。
5. **工程与文档**：清理旧版 10 MB 预览页、`docs/pagoda/`、过时计划/发布稿，合并博物馆调研与场景方案；新增 `docs/maintenance/工具与能力清单.md`、`docs/design/museum-interior.md`；新模型整理至 `assets/models/incoming_2026-12-18/`（未接入、许可待确认）。

## 二、验证结果

| 项目 | 结果 |
| --- | --- |
| 后端 | `GET /exhibits` version 8 / 31 件 + 12 展板；`GET /exhibits/extended` 20 件；`pytest` 48 passed |
| 网页 | 51 件数量/搜索/分类与 Chrome 无头实测通过；截图 `t26-home.png`、`t26-all-models.png`、`t26-open-license-detail.png`（LFS） |
| Unity Play | Draco 8 件、特别展 20/20（含入口陈设）、主厅首批 3/31 与驻留 ≤2 批（6/31）均实测；`fail=0`、控制台无应用错误 |
| 语音导览 | `validate_audio_scripts.py` 与 `validate_audio_index.py` 均 `ok=true, count=31, errors=[]` |

## 三、已知限制 / 未验证

- **未做 PICO 真机 / Android APK 构建验证**（Draco Android 原生库已随包保留）；未做帧率/内存定量测试。
- 语音导览当前仅完成文案与离线音频：**网页播放器（E-3）与 Unity/VR 播放（E-4）尚未实现**；音频未做人工试听。
- 入口大厅矮柜与摆钟为运行时脚本生成，未改 `SampleScene.unity`；`docs/validate_extended_layout.py` 仍按旧 20 槽校验。
- 新模型批次（11 件）仅本地整理，未入库/未接入；来源与许可待用户确认。
- T18 剩余 P2 静态精修按用户指示暂停。

## 四、升级 / 回滚

- 升级：`git pull` + `git lfs pull`；重启后端（`backend\.venv\Scripts\python.exe -m uvicorn app.main:app --host 0.0.0.0 --port 8000`）；清掉 Unity 旧缓存（`%LOCALAPPDATA%Low\DefaultCompany\qmyyz\cache\exhibits`）后进 Play。
- 回滚：可回到上一稳定版本 `v0.3` 或回退 `main` 到 `e4bb766`；旧 tag `v0.2` / `v0.3` 保持不动。
- 后续：E-3 网页播放器 → E-4 Unity/VR 导览 → 下一版本（阶段 F / T28 运行时 AI 助手已列入 `docs/planning/后续制作计划.md` §7.4）。