读 `assets/models/_progress.json`，取第一个 `status=pending` 的件。

如果取到的件已经是 `status=building`，说明上一轮还在做，直接退出，不要重复开工。

用 Blender MCP 手工精修这一件：定尺寸与器型 → 做材质与贴图 → 打光渲染三张 → 导出 glb 和 README，然后标 done。

只做这一件。不要用 `_kit` 里的参数化脚本。