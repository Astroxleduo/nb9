# NB9 Unity VR 客户端（前端）

基于 Unity 的 VR 应用，运行于 PICO VR 一体机，通过 HTTP/WebSocket 与 Python 后端通信。

## 环境

- Unity Hub + 与 PICO SDK 兼容的 LTS 版本
- PICO SDK（Unity 包，见仓库根目录 `新建PICO项目-只装SDK.bat`）

## 目录约定

```text
UnityVR/
├── Assets/
│   ├── Scenes/       # 场景
│   ├── Scripts/      # C# 脚本
│   ├── Prefabs/      # 预制体
│   ├── Materials/    # 材质
│   └── Plugins/      # 插件（PICO SDK 相关）
├── Packages/         # manifest.json 包依赖
└── ProjectSettings/
```

> 当前该目录为空骨架，等待将 Unity 工程文件迁入。
> Unity 自动生成的 Library / Temp / Obj / Logs 等目录已被 `.gitignore` 忽略，无需提交。

## 联调提示

- 后端地址配置建议集中放在一个配置文件中，便于切换本机 / 局域网地址。
- PICO 真机测试前，确认设备与后端服务在同一局域网。
