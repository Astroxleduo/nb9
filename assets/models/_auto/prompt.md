读 `assets/models/_progress.json`，取第一个 `status=pending` 的件。

如果取到的件已经是 `status=building`，说明上一轮还在做，直接退出，不要重复开工。

用 Blender MCP 手工精修这一件：定尺寸与器型 → 做材质与贴图 → 打光渲染三张 → 导出 glb 和 README，然后标 done。

只做这一件。不要用参数化批量脚本（`_kit` 已移除），每件单独精修。

如果你发现这条提示词本身有明显问题（约束不清、导致误判、或漏了必要步骤），可以修改本文件 `assets/models/_auto/prompt.md`，但必须守住两条：
- 不能删除「只做这一件」和「标 done」；
- 改完要在 `assets/models/_auto/prompt_history.md` 追加一条记录：时间、改了什么、为什么改。

当 `_progress.json` 里所有件都完成（pending 和 building 都是 0，failed 也是 0）时，说明全部建完，由程序在 5 分钟后关机；在那之前不要自己执行关机。