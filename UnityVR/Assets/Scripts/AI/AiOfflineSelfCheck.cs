#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using NB9.Exhibits;

namespace NB9.AI
{
    /// <summary>
    /// F-3 等待确认期间的纯离线一致性自检（2026-12-19）：无网络/无文件 IO/无场景修改。
    /// 用于检查工具白名单、主/扩展目录、命令词→工具参数→参数校验、Provider 占位默认值、
    /// 以及 AiLogSanitizer 的本地脱敏自检是否仍一致；不替代 Play 验收与 17 工具安全测试。
    /// </summary>
    public static class AiOfflineSelfCheck
    {
        static readonly string[] ExpectedTools =
        {
            "move_to", "teleport_to", "stop_move", "turn", "highlight_object", "hide_object",
            "show_object", "set_ui", "open_menu", "set_light", "set_environment", "play_guide",
            "switch_scene", "trigger_animation", "save_note", "query_task_state", "switch_hall", "swap_exhibit"
        };

        static void Check(bool ok, string name, List<string> failures, ref int total)
        {
            total++;
            if (!ok) failures.Add(name);
        }

        public static bool Run(out string summary)
        {
            var failures = new List<string>();
            int total = 0;

            string sanSummary = string.Empty;
            bool sanOk = AiLogSanitizer.SelfCheck(out sanSummary);
            Check(sanOk, "sanitizer(" + sanSummary + ")", failures, ref total);

            // 工具白名单：版本、18 项、无重复、每项有风险等级/审计字段且可被 Validate 识别（空参校验不崩）
            Check(AiToolRegistry.ToolsVersion == "1.0", "tools_version", failures, ref total);
            Check(AiToolRegistry.ToolNames != null && AiToolRegistry.ToolNames.Length == ExpectedTools.Length, "tools_count", failures, ref total);
            for (int i = 0; i < ExpectedTools.Length; i++)
            {
                string name = ExpectedTools[i];
                Check(AiToolRegistry.IsKnown(name), "tool_known:" + name, failures, ref total);
                Check(AiToolRegistry.GetRiskLevel(name) != "unknown", "tool_risk:" + name, failures, ref total);
                Check(AiToolRegistry.GetAuditFields(name).Length > 0, "tool_audit:" + name, failures, ref total);
            }
            for (int i = 0; i < AiToolRegistry.ToolNames.Length; i++)
            {
                for (int j = i + 1; j < AiToolRegistry.ToolNames.Length; j++)
                {
                    if (AiToolRegistry.ToolNames[i] == AiToolRegistry.ToolNames[j])
                        Check(false, "tool_dup:" + AiToolRegistry.ToolNames[i], failures, ref total);
                }
            }

            // 目录：32 主展品 + 20 扩展；旧版荷叶茶盏只属于扩展；5 件推测复原标记
            Check(AiMainCatalog.MainCount == 32, "main_count", failures, ref total);
            Check(AiMainCatalog.ExtendedCount == 20, "extended_count", failures, ref total);
            Check(AiMainCatalog.IsMain("bronze_yue_rowing"), "main_yue", failures, ref total);
            Check(AiMainCatalog.IsMain("qiangong_bed") && AiMainCatalog.FindExhibitIdInText("千工床在哪里", true) == "qiangong_bed", "main_qiangong_bed", failures, ref total);
            Check(AiMainCatalog.IsExtended("early_yue_lotus_cup") && !AiMainCatalog.IsMain("early_yue_lotus_cup"), "ext_old_lotus", failures, ref total);
            Check(AiMainCatalog.IsInferred("zodiac_dragon") && AiMainCatalog.IsInferred("zodiac_snake")
                && AiMainCatalog.IsInferred("zodiac_goat") && AiMainCatalog.IsInferred("zodiac_rooster")
                && AiMainCatalog.IsInferred("zodiac_dog") && !AiMainCatalog.IsInferred("zodiac_rat"), "inferred_set", failures, ref total);
            Check(AiMainCatalog.FindExhibitIdInText("播放羽人竞渡纹铜钺导览", true) == "bronze_yue_rowing", "catalog_alias_yue", failures, ref total);

            // 本地命令词 → 工具/参数 → AiToolRegistry.Validate 一致
            CheckCommand("停下", "", "stop_move", null, null, failures, ref total);
            CheckCommand("去大厅", "", "move_to", "target_id", "hotspot_lobby", failures, ref total);
            CheckCommand("传送到入口广场", "", "teleport_to", "target_id", "hotspot_entrance", failures, ref total);
            CheckCommand("播放羽人竞渡纹铜钺导览", "", "play_guide", "exhibit_id", "bronze_yue_rowing", failures, ref total);
            CheckCommand("播放鸡头壶导览", "", "play_guide", "exhibit_id", "celadon_chicken_ewer", failures, ref total);
            CheckCommand("当前任务", "", "query_task_state", null, null, failures, ref total);
            CheckCommand("打开菜单", "", "open_menu", "action", "open", failures, ref total);
            CheckCommand("打开助手", "", "set_ui", "panel", "ai_panel", failures, ref total);
            CheckCommand("左转30度", "", "turn", null, null, failures, ref total);
            CheckCommand("保存便签：银塔塔刹细节很精致", "", "save_note", "text", "银塔塔刹细节很精致", failures, ref total);
            CheckCommand("高亮羽人竞渡纹铜钺", "", "highlight_object", "target_id", "bronze_yue_rowing", failures, ref total);
            CheckCommand("高亮大厅", "", "highlight_object", "target_id", "hotspot_lobby", failures, ref total);
            CheckCommand("万工轿在哪里", "", "highlight_object", "target_id", "sedan_chair", failures, ref total);
            CheckLocalCommand("高亮不存在的东西", "highlight_unknown", failures, ref total);
            CheckLocalCommand("有哪些导览", "list_guides", failures, ref total);
            CheckLocalCommand("导览列表", "list_guides", failures, ref total);
            CheckLocalCommand("查看便签", "list_notes", failures, ref total);
            CheckLocalCommand("我的便签", "list_notes", failures, ref total);
            CheckLocalCommand("保存便签", "note_empty", failures, ref total);
            CheckLocalCommand("查看审计日志", "audit_summary", failures, ref total);
            CheckLocalCommand("查看操作记录", "audit_summary", failures, ref total);
            CheckLocalCommand("清理审计日志", "audit_clear", failures, ref total);
            CheckLocalCommand("清空操作记录", "audit_clear", failures, ref total);
            CheckLocalCommand("查看附近展品", "nearby_exhibits", failures, ref total);
            CheckLocalCommand("附近有什么展品", "nearby_exhibits", failures, ref total);
            CheckCommand("介绍羽人竞渡纹铜钺", "", "set_ui", "exhibit_id", "bronze_yue_rowing", failures, ref total);
            CheckCommand("查看银塔信息", "", "set_ui", "exhibit_id", "silver_pagoda", failures, ref total);
            CheckCommand("关闭信息面板", "", "set_ui", "panel", "info_panel", failures, ref total);
            CheckCommand("退出放大观察", "", "set_ui", "panel", "inspect", failures, ref total);
            CheckCommand("放大观察羽人竞渡纹铜钺", "", "set_ui", "panel", "inspect", failures, ref total);
            CheckCommand("进入放大观察银塔", "", "set_ui", "exhibit_id", "silver_pagoda", failures, ref total);

            AiCommandMatch m;
            bool ok = AiCommandMatcher.TryMatch("左转30度", "", out m);
            Check(ok && m != null && m.Args.ContainsKey("yaw_delta_deg") && Math.Abs(Convert.ToDouble(m.Args["yaw_delta_deg"]) + 30d) < 0.001d,
                "turn_left_30", failures, ref total);
            ok = AiCommandMatcher.TryMatch("确认", "", out m);
            Check(ok && m != null && m.LocalAction == "confirm", "local_confirm", failures, ref total);
            ok = AiCommandMatcher.TryMatch("取消", "", out m);
            Check(ok && m != null && m.LocalAction == "cancel", "local_cancel", failures, ref total);
            ok = AiCommandMatcher.TryMatch("播放旧版荷叶茶盏导览", "", out m);
            Check(ok && m != null && m.ToolName == "play_guide" && AiJson.GetString(m.Args, "exhibit_id", "") == "early_yue_lotus_cup",
                "command_ext_old_lotus", failures, ref total);
            ok = AiCommandMatcher.TryMatch("停止导览", "bronze_yue_rowing", out m);
            Check(ok && m != null && m.ToolName == "play_guide" && AiJson.GetString(m.Args, "action", "") == "stop", "guide_stop", failures, ref total);

            // 边界与回归：空白/标点归一化、未命中不拦截、参数完整、转向角度钳制
            Check(!AiCommandMatcher.TryMatch("", "", out m) && m == null, "empty_no_match", failures, ref total);
            Check(!AiCommandMatcher.TryMatch("   。 ", "", out m) && m == null, "blank_no_match", failures, ref total);
            Check(!AiCommandMatcher.TryMatch("介绍一下", "", out m), "generic_intro_not_cmd", failures, ref total);
            Check(!AiCommandMatcher.TryMatch("放大观察不存在展品", "", out m), "inspect_unknown_not_cmd", failures, ref total);
            ok = AiCommandMatcher.TryMatch("  放大观察羽人竞渡纹铜钺。 ", "", out m);
            Check(ok && m != null && m.ToolName == "set_ui" && AiJson.GetString(m.Args, "panel", "") == "inspect"
                && AiJson.GetString(m.Args, "action", "") == "open" && AiJson.GetString(m.Args, "exhibit_id", "") == "bronze_yue_rowing",
                "inspect_open_full_args", failures, ref total);
            ok = AiCommandMatcher.TryMatch("关闭信息面板！", "", out m);
            Check(ok && m != null && m.ToolName == "set_ui" && AiJson.GetString(m.Args, "panel", "") == "info_panel"
                && AiJson.GetString(m.Args, "action", "") == "close", "info_close_full_args", failures, ref total);
            CheckCommand("停止前进", "", "stop_move", null, null, failures, ref total);
            CheckCommand("停下脚步", "", "stop_move", null, null, failures, ref total);
            CheckCommand("回到大厅", "", "move_to", "target_id", "hotspot_lobby", failures, ref total);
            CheckCommand("返回入口广场", "", "move_to", "target_id", "hotspot_entrance", failures, ref total);
            CheckCommand("停止行走", "", "stop_move", null, null, failures, ref total);
            CheckCommand("取消导航", "", "stop_move", null, null, failures, ref total);
            CheckCommand("传送去大厅", "", "teleport_to", "target_id", "hotspot_lobby", failures, ref total);
            CheckCommand("瞬移到入口广场", "", "teleport_to", "target_id", "hotspot_entrance", failures, ref total);
            CheckCommand("关闭展品信息面板", "", "set_ui", "panel", "info_panel", failures, ref total);
            CheckCommand("退出观察", "", "set_ui", "panel", "inspect", failures, ref total);
            ok = AiCommandMatcher.TryMatch("右转999度", "", out m);
            Check(ok && m != null && m.ToolName == "turn" && m.Args.ContainsKey("yaw_delta_deg")
                && Math.Abs(Convert.ToDouble(m.Args["yaw_delta_deg"]) - 120d) < 0.001d, "turn_right_clamped_120", failures, ref total);

            // 语义/容错目标解析（2026-12-20 用户反馈“去二楼环听”）：口语楼层、ASR 同音、缺字、最长别名与歧义保护
            CheckCommand("去二楼环听。", "", "move_to", "target_id", "hotspot_ring_corridor", failures, ref total);
            CheckCommand("去二楼换厅。", "", "move_to", "target_id", "hotspot_ring_corridor", failures, ref total);
            CheckCommand("带我去二楼的环听吧", "", "move_to", "target_id", "hotspot_ring_corridor", failures, ref total);
            CheckCommand("传送到二楼环廊", "", "teleport_to", "target_id", "hotspot_ring_corridor", failures, ref total);
            CheckCommand("给我传送到二楼，不要去。", "", "teleport_to", "target_id", "hotspot_ring_corridor", failures, ref total);
            CheckLocalCommand("给我前面换一个模型。", "exhibit_swap", failures, ref total);
            CheckLocalCommand("给我面前换一个模型。", "exhibit_swap", failures, ref total);
            CheckLocalCommand("换个模型", "exhibit_swap", failures, ref total);
            Check(!RuntimeAiManager.LooksLikeVisionQuestion("给我面前换一个模型。"), "swap_not_vision", failures, ref total);
            Check(RuntimeAiManager.LooksLikeVisionQuestion("我面前是什么？"), "vision_question_kept", failures, ref total);
            CheckCommand("去二楼东听", "", "move_to", "target_id", "hotspot_east_hall", failures, ref total);
            CheckCommand("去二楼西廊", "", "move_to", "target_id", "hotspot_west_corridor", failures, ref total);
            CheckCommand("去北侧大厅", "", "move_to", "target_id", "hotspot_north_hall", failures, ref total);
            CheckCommand("去北听", "", "move_to", "target_id", "hotspot_north_hall", failures, ref total);
            CheckCommand("走到羽人竞渡铜钺", "", "move_to", "target_id", "bronze_yue_rowing", failures, ref total);
            Check(AiCommandMatcher.ResolveTargetName("二楼环听") == "hotspot_ring_corridor", "resolve_ring_asr", failures, ref total);
            Check(AiCommandMatcher.ResolveTargetName("羽人竞渡铜钺") == "bronze_yue_rowing", "resolve_yue_missing_char", failures, ref total);
            Check(string.IsNullOrEmpty(AiCommandMatcher.ResolveTargetName("世界尽头")), "resolve_unknown_rejected", failures, ref total);
            Check(!AiCommandMatcher.TryMatch("去二楼", "", out m), "ambiguous_floor_not_forced", failures, ref total);
            Check(!AiCommandMatcher.TryMatch("去一个不存在的地方", "", out m), "unknown_move_not_forced", failures, ref total);

            // 多展厅：明确点名 → switch_hall；模糊表达 → hall_intent；语义决策结合当前所在展厅
            CheckCommand("去青瓷厅", "", "switch_hall", "hall_id", "hall_celadon", failures, ref total);
            CheckCommand("切换到兽首展厅", "", "switch_hall", "hall_id", "hall_zodiac", failures, ref total);
            CheckCommand("带我去明清竹刻厅", "", "switch_hall", "hall_id", "hall_bamboo", failures, ref total);
            CheckLocalCommand("带我去有故事的地方", "hall_intent", failures, ref total);
            CheckLocalCommand("想看更古老的东西", "hall_intent", failures, ref total);
            CheckLocalCommand("换个展厅", "hall_intent", failures, ref total);
            List<HallDto> bh = HallCatalog.Builtin().halls;
            HallDecision hd = HallCatalog.Decide("带我去有故事的地方", bh, HallCatalog.Find(bh, "hall_hemudu_folk"), 0);
            Check(hd.Kind == "switch" && hd.Target != null && hd.Target.id == "hall_zodiac", "hall_story_semantic", failures, ref total);
            hd = HallCatalog.Decide("想看更古老的东西", bh, HallCatalog.Find(bh, "hall_celadon"), 1);
            Check(hd.Kind == "switch" && hd.Target != null && hd.Target.id == "hall_bronze_silver", "hall_older_from_celadon", failures, ref total);
            hd = HallCatalog.Decide("想看更古老的东西", bh, HallCatalog.Find(bh, "hall_hemudu_folk"), 0);
            Check(hd.Kind == "current" && hd.Reason == "already_oldest" && hd.Candidates.Count > 0, "hall_older_already_oldest", failures, ref total);
            hd = HallCatalog.Decide("带我去有故事的地方", bh, HallCatalog.Find(bh, "hall_zodiac"), 4);
            Check(hd.Kind == "current" && hd.Reason == "already_in_target", "hall_story_in_zodiac", failures, ref total);
            hd = HallCatalog.Decide("换个展厅", bh, HallCatalog.Find(bh, "hall_hemudu_folk"), 0);
            Check(hd.Kind == "list" && hd.Candidates.Count == 5, "hall_list_intent", failures, ref total);
            CheckLocalCommand("随便逛逛", "hall_intent", failures, ref total);
            CheckLocalCommand("我想看看古代的东西", "hall_intent", failures, ref total);
            hd = HallCatalog.Decide("我想看看古代的东西", bh, HallCatalog.Find(bh, "hall_celadon"), 1);
            Check(hd.Kind == "clarify" && hd.Candidates.Count >= 2 && hd.Candidates.Count <= 3, "hall_ambiguous_recommend", failures, ref total);
            hd = HallCatalog.Decide("我想看青铜和青瓷", bh, HallCatalog.Find(bh, "hall_hemudu_folk"), 0);
            Check(hd.Kind == "clarify" && hd.Reason == "ambiguous" && hd.Candidates.Count == 2, "hall_tie_clarify", failures, ref total);
            HallDto picked;
            Check(HallCatalog.TryResolveCandidateChoice("第二个", bh, out picked) && picked.id == "hall_celadon", "hall_choice_ordinal", failures, ref total);
            Check(HallCatalog.TryResolveCandidateChoice("就青铜吧", bh, out picked) && picked.id == "hall_bronze_silver", "hall_choice_loose_name", failures, ref total);
            Check(!HallCatalog.TryResolveCandidateChoice("随便聊聊", bh, out picked), "hall_choice_reject_other", failures, ref total);

            // F-3 默认配置：DeepSeek deepseek-flash 经后端代理，密钥不进入客户端；日志不上传
            AiProviderConfig cfg = new AiProviderConfig();
            Check(cfg != null && cfg.ProviderId == "deepseek" && cfg.CloudEnabled && !cfg.IsMockOnly, "provider_default_cloud", failures, ref total);
            Check(cfg != null && cfg.LlmModel == "deepseek-flash" && cfg.ProxyEndpoint == Nb9Backend.BaseUrl, "provider_endpoint_model", failures, ref total);
            Check(cfg != null && cfg.AllowAudioUpload && cfg.AllowVirtualCameraUpload && !cfg.AllowCloudLogUpload, "provider_privacy_confirmed", failures, ref total);
            IAiProvider prov = AiProviderFactory.Create(cfg);
            Check(prov != null && !prov.IsMock && prov.Name == "deepseek-proxy", "provider_factory_cloud", failures, ref total);
            Check(AiProviderFactory.Status(cfg) == "deepseek via proxy (ready)", "provider_status", failures, ref total);
            var offCfg = new AiProviderConfig { CloudEnabled = false };
            IAiProvider offProv = AiProviderFactory.Create(offCfg);
            Check(offProv != null && offProv.IsMock && offProv.Name == "mock-local", "provider_factory_mock_fallback", failures, ref total);

            summary = failures.Count == 0 ? ("PASS (" + total + " checks)") : ("FAIL: " + string.Join(", ", failures.ToArray()));
            return failures.Count == 0;
        }

        static void CheckCommand(string text, string activeGuide, string expectedTool, string expectedKey, string expectedValue,
            List<string> failures, ref int total)
        {
            AiCommandMatch m;
            bool ok = AiCommandMatcher.TryMatch(text, activeGuide, out m);
            bool pass = ok && m != null && m.ToolName == expectedTool;
            if (pass && expectedKey != null) pass = AiJson.GetString(m.Args, expectedKey, string.Empty) == expectedValue;
            if (pass && (m.ToolName == "query_task_state" || m.ToolName == "stop_move" || m.ToolName == "turn"))
                pass = m.Args != null && m.Args.Count > 0 || expectedTool == "stop_move";
            string validateMsg = string.Empty;
            if (pass)
            {
                string err = AiToolRegistry.Validate(m.ToolName, m.Args, out validateMsg);
                if (!string.IsNullOrEmpty(err)) pass = false;
            }
            Check(pass, "cmd:" + text + (pass ? "" : "(" + validateMsg + ")"), failures, ref total);
        }

        static void CheckLocalCommand(string text, string expectedAction, List<string> failures, ref int total)
        {
            AiCommandMatch m;
            bool ok = AiCommandMatcher.TryMatch(text, "", out m);
            bool pass = ok && m != null && string.IsNullOrEmpty(m.ToolName) && m.LocalAction == expectedAction;
            Check(pass, "local:" + text, failures, ref total);
        }
    }
}
#endif
