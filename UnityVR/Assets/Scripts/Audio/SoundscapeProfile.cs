using System;

namespace NB9.Audio
{
    [Serializable]
    public class SoundscapeProfile
    {
        public string id;
        public string displayName;
        public string summary;
        public string note;
        public string zoneTitle;
        public int noiseSeed;
        public float noiseHz;
        public float toneHz;
        public float pulseHz;
        public float noiseMix;
        public float toneMix;
        public float pulseMix;
        public float amplitude;
        public float baseVolume;
        public float maxVolume;
        public float fadeSeconds;
        public float triggerCooldownSeconds;
        public float[] anchor = new float[3];
    }

    /// <summary>
    /// 空间音效/声景配置与命令解析（纯模型，不依赖场景/网络/外部音频）。
    /// 全部声景为程序化合成音示意（非馆方实录），仅用于营造通用展区氛围。
    /// </summary>
    public static class SoundscapeCatalog
    {
        public static readonly string[] SoundscapeIds =
        {
            "mingzhou_port", "celadon_kiln", "tianyi_pavilion",
            "red_bridal", "wapan_wall", "roof_garden"
        };

        const string SynthNote = "合成音景示意：程序化生成，非馆方实录。";

        static SoundscapeProfile P(string id, string name, string summary, string zoneTitle,
            int seed, float noiseHz, float toneHz, float pulseHz, float noiseMix, float toneMix, float pulseMix,
            float amplitude, float baseVolume, float maxVolume, float fade, float cooldown, float ax, float ay, float az)
        {
            return new SoundscapeProfile
            {
                id = id,
                displayName = name,
                summary = summary,
                note = SynthNote,
                zoneTitle = zoneTitle,
                noiseSeed = seed,
                noiseHz = noiseHz,
                toneHz = toneHz,
                pulseHz = pulseHz,
                noiseMix = noiseMix,
                toneMix = toneMix,
                pulseMix = pulseMix,
                amplitude = amplitude,
                baseVolume = baseVolume,
                maxVolume = maxVolume,
                fadeSeconds = fade,
                triggerCooldownSeconds = cooldown,
                anchor = new[] { ax, ay, az }
            };
        }

        public static SoundscapeProfile[] BuildDefault()
        {
            return new[]
            {
                P("mingzhou_port", "明州港海浪", "海风、低频海浪与远处木船摇曳的合成声景，适合入口与港口主题区。", "入口广场",
                    11, 140f, 110f, 0.16f, 0.72f, 0.22f, 0.18f, 0.42f, 0.22f, 0.34f, 0.8f, 2f, 8f, 2f, -68f),
                P("celadon_kiln", "越窑窑火", "窑火噼啪、轻微转轮与瓷片轻响的合成声景，适合青瓷展区。", "中庭连廊",
                    23, 320f, 220f, 0.9f, 0.5f, 0.3f, 0.35f, 0.36f, 0.18f, 0.30f, 0.8f, 2f, 5f, 2f, 12f),
                P("tianyi_pavilion", "天一阁翻书", "翻书沙沙、木地板轻响与雨打瓦片的合成声景，适合藏书文化区。", "北观景台",
                    37, 260f, 165f, 0.35f, 0.58f, 0.27f, 0.2f, 0.34f, 0.17f, 0.28f, 0.8f, 2f, -20f, 2f, 84f),
                P("red_bridal", "十里红妆远鼓", "远处轻锣鼓与柔和人群底噪的合成声景，喜庆但保持低打扰。", "入口广场",
                    41, 180f, 196f, 1.1f, 0.45f, 0.25f, 0.4f, 0.32f, 0.16f, 0.27f, 0.8f, 2f, 2f, 2f, -55f),
                P("wapan_wall", "瓦爿墙风雨", "风声、雨滴与城市远景低噪的合成声景，适合建筑外观与瓦爿墙主题。", "入口广场",
                    53, 210f, 130f, 0.22f, 0.68f, 0.2f, 0.15f, 0.38f, 0.20f, 0.32f, 0.8f, 2f, 12f, 2f, -60f),
                P("roof_garden", "屋顶花园鸟鸣", "轻鸟鸣、风声与安静休憩氛围的合成声景，适合屋顶花园与庭院。", "北观景台",
                    67, 160f, 440f, 0.42f, 0.42f, 0.34f, 0.3f, 0.34f, 0.18f, 0.30f, 0.8f, 2f, -20f, 2f, 86f)
            };
        }

        public static string NormalizeId(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return string.Empty;
            string t = raw.Trim().ToLowerInvariant().Replace(" ", string.Empty);
            if (t.Length == 0) return string.Empty;
            if (t == "mingzhou_port" || t == "mingzhou" || t == "明州港" || t == "海上丝路" || t == "海港" || t == "海浪" || t == "明州港声景") return "mingzhou_port";
            if (t == "celadon_kiln" || t == "kiln" || t == "celadon" || t == "越窑青瓷" || t == "越窑" || t == "青瓷" || t == "窑火" || t == "窑火声景") return "celadon_kiln";
            if (t == "tianyi_pavilion" || t == "tianyi" || t == "天一阁" || t == "藏书" || t == "翻书" || t == "翻书声") return "tianyi_pavilion";
            if (t == "red_bridal" || t == "bridal" || t == "十里红妆" || t == "红妆" || t == "民俗" || t == "锣鼓") return "red_bridal";
            if (t == "wapan_wall" || t == "wapan" || t == "瓦爿墙" || t == "瓦片墙" || t == "瓦爿" || t == "风雨瓦爿") return "wapan_wall";
            if (t == "roof_garden" || t == "roof" || t == "屋顶花园" || t == "花园" || t == "鸟鸣" || t == "屋顶庭院") return "roof_garden";
            // 仅容忍带“声景/声音”后缀的明确表达，避免劫持“去屋顶花园/看屋顶花园”等命令
            if (t.Contains("声景") || t.Contains("声音"))
            {
                if (t.Contains("明州") || t.Contains("海")) return "mingzhou_port";
                if (t.Contains("青瓷") || t.Contains("越窑") || t.Contains("窑")) return "celadon_kiln";
                if (t.Contains("天一阁") || t.Contains("藏书")) return "tianyi_pavilion";
                if (t.Contains("红妆") || t.Contains("民俗")) return "red_bridal";
                if (t.Contains("瓦爿") || t.Contains("瓦片")) return "wapan_wall";
                if (t.Contains("屋顶") || t.Contains("花园")) return "roof_garden";
            }
            return string.Empty;
        }

        public static bool TryGet(string id, out SoundscapeProfile profile)
        {
            profile = null;
            string norm = NormalizeId(id);
            if (string.IsNullOrEmpty(norm)) return false;
            SoundscapeProfile[] all = BuildDefault();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].id == norm) { profile = all[i]; return true; }
            }
            return false;
        }

        public static bool TryParse(string raw, out SoundscapeProfile profile)
        {
            profile = null;
            string norm = NormalizeId(raw);
            return !string.IsNullOrEmpty(norm) && TryGet(norm, out profile);
        }

        public static SoundscapeProfile GetDefaultProfile()
        {
            SoundscapeProfile p;
            return TryGet(SoundscapeIds[0], out p) ? p : null;
        }

        public static bool Validate(SoundscapeProfile p, out string error)
        {
            error = null;
            if (p == null) { error = "profile_null"; return false; }
            if (string.IsNullOrEmpty(p.id)) { error = "missing_id"; return false; }
            if (string.IsNullOrEmpty(p.displayName)) { error = "missing_name"; return false; }
            if (string.IsNullOrEmpty(p.summary)) { error = "missing_summary"; return false; }
            if (string.IsNullOrEmpty(p.note)) { error = "missing_note"; return false; }
            if (string.IsNullOrEmpty(p.zoneTitle)) { error = "missing_zone"; return false; }
            if (!Finite(p.baseVolume) || p.baseVolume < 0.02f || p.baseVolume > 0.35f) { error = "base_volume_out_of_range"; return false; }
            if (!Finite(p.maxVolume) || p.maxVolume < p.baseVolume || p.maxVolume > 0.40f) { error = "max_volume_out_of_range"; return false; }
            if (!Finite(p.fadeSeconds) || p.fadeSeconds < 0.1f || p.fadeSeconds > 3f) { error = "fade_out_of_range"; return false; }
            if (!Finite(p.triggerCooldownSeconds) || p.triggerCooldownSeconds < 0.5f || p.triggerCooldownSeconds > 15f) { error = "cooldown_out_of_range"; return false; }
            if (!Finite(p.noiseHz) || p.noiseHz < 40f || p.noiseHz > 4000f) { error = "noise_hz_out_of_range"; return false; }
            if (!Finite(p.toneHz) || p.toneHz < 0f || p.toneHz > 2000f) { error = "tone_hz_out_of_range"; return false; }
            if (!Finite(p.pulseHz) || p.pulseHz < 0f || p.pulseHz > 20f) { error = "pulse_hz_out_of_range"; return false; }
            if (!Finite(p.noiseMix) || p.noiseMix < 0f || p.noiseMix > 1f) { error = "noise_mix_out_of_range"; return false; }
            if (!Finite(p.toneMix) || p.toneMix < 0f || p.toneMix > 1f) { error = "tone_mix_out_of_range"; return false; }
            if (!Finite(p.pulseMix) || p.pulseMix < 0f || p.pulseMix > 1f) { error = "pulse_mix_out_of_range"; return false; }
            if (!Finite(p.amplitude) || p.amplitude < 0.05f || p.amplitude > 0.8f) { error = "amplitude_out_of_range"; return false; }
            if (p.anchor == null || p.anchor.Length != 3 || !Finite(p.anchor[0]) || !Finite(p.anchor[1]) || !Finite(p.anchor[2]))
            {
                error = "anchor_invalid";
                return false;
            }
            return true;
        }

        public static bool ValidateAll(out string error)
        {
            error = null;
            SoundscapeProfile[] all = BuildDefault();
            if (all.Length != SoundscapeIds.Length) { error = "soundscape_count_mismatch"; return false; }
            for (int i = 0; i < all.Length; i++)
            {
                string e;
                if (!Validate(all[i], out e)) { error = (all[i] != null ? all[i].id : "null") + ":" + e; return false; }
                if (all[i].id != SoundscapeIds[i]) { error = "soundscape_order_mismatch"; return false; }
                if (!all[i].note.Contains("示意")) { error = "note_must_mark_schematic:" + all[i].id; return false; }
            }
            return true;
        }

        static bool Finite(float v)
        {
            return !float.IsNaN(v) && !float.IsInfinity(v);
        }

        public static float Clamp01(float v)
        {
            if (float.IsNaN(v) || v < 0f) return 0f;
            if (v > 1f) return 1f;
            return v;
        }

        /// <summary>
        /// 计算环境音最终输出音量：始终低于 TTS/讲解，支持手动 ducking、静音与氛围缩放。
        /// 任何 NaN/超限输入都会安全收敛到 0 或上限。
        /// </summary>
        public static float ComputeOutputVolume(SoundscapeProfile p, float masterVolume, float ambientVolume,
            bool ducking, bool muted, float ttsVolume, float atmosphereScale)
        {
            if (p == null || muted) return 0f;
            float master = Clamp01(masterVolume);
            float ambient = Clamp01(ambientVolume);
            if (master <= 0.0001f || ambient <= 0.0001f) return 0f;
            if (float.IsNaN(ttsVolume) || ttsVolume <= 0.01f) return 0f;
            float atm = float.IsNaN(atmosphereScale) ? 0f : Math.Max(0f, Math.Min(1f, atmosphereScale));
            if (atm <= 0.0001f) return 0f;
            float v = p.baseVolume * master * ambient * atm;
            if (ducking) v *= 0.30f;
            float cap = Math.Min(p.maxVolume, 0.40f);
            if (v > cap) v = cap;
            if (v < 0f || float.IsNaN(v)) v = 0f;
            return v;
        }

        public static string MatchZone(string zoneTitleOrAlias)
        {
            if (string.IsNullOrEmpty(zoneTitleOrAlias)) return string.Empty;
            string t = zoneTitleOrAlias.Trim().ToLowerInvariant().Replace(" ", string.Empty);
            if (t.Length == 0) return string.Empty;
            if (t.Contains("屋顶") || t.Contains("花园") || t.Contains("北观景")) return "roof_garden";
            if (t.Contains("瓦爿") || t.Contains("瓦片墙")) return "wapan_wall";
            if (t.Contains("青瓷") || t.Contains("越窑") || t.Contains("窑")) return "celadon_kiln";
            if (t.Contains("天一阁") || t.Contains("藏书")) return "tianyi_pavilion";
            if (t.Contains("红妆") || t.Contains("民俗")) return "red_bridal";
            if (t.Contains("入口") || t.Contains("大厅") || t.Contains("明州") || t.Contains("港口")) return "mingzhou_port";
            if (t.Contains("中庭") || t.Contains("连廊")) return "celadon_kiln";
            return string.Empty;
        }

        /// <summary>
        /// 识别空间音效语音/文本命令：open/close/next/play/mute/unmute/lecture_only/volume_up/volume_down/status/reset。
        /// 不匹配“安静一点/安静模式/讲解模式”等氛围命令，也不劫持“去屋顶花园/看屋顶花园/展示瓦爿墙结构”等命令。
        /// </summary>
        public static bool MatchCommand(string rawText, out string action, out string soundscapeId, out float step)
        {
            action = string.Empty;
            soundscapeId = string.Empty;
            step = 0f;
            if (string.IsNullOrEmpty(rawText)) return false;
            string t = rawText.Trim().Trim('。', '！', '!', '?', '？', '，', ',').ToLowerInvariant().Replace(" ", string.Empty);
            if (t.Length == 0) return false;

            if (t == "只听讲解" || t == "只保留讲解" || t == "只要讲解" || t == "只听导览")
            {
                action = "lecture_only";
                return true;
            }
            if (t == "恢复环境音" || t == "恢复声景" || t == "取消静音环境音" || t == "打开环境音" || t == "开启环境音" ||
                t == "打开声景" || t == "开启声景")
            {
                action = "open";
                return true;
            }
            if (t == "关闭环境音" || t == "关闭声景" || t == "停止声景" || t == "停止环境音" || t == "关掉环境音" || t == "关掉声景")
            {
                action = "close";
                return true;
            }
            if (t == "环境音静音" || t == "静音环境音" || t == "静音声景" || t == "关闭声音")
            {
                action = "mute";
                return true;
            }
            if (t == "环境音小一点" || t == "声景小一点" || t == "声音小一点" || t == "小声一点" || t == "音量小一点" || t == "音量低一点" || t == "调低环境音" || t == "降低环境音")
            {
                action = "volume_down";
                step = -0.12f;
                return true;
            }
            if (t == "环境音大一点" || t == "声景大一点" || t == "声音大一点" || t == "大声一点" || t == "音量大一点" || t == "音量高一点" || t == "调高环境音" || t == "增大环境音")
            {
                action = "volume_up";
                step = 0.12f;
                return true;
            }
            if (t == "换一个声景" || t == "切换声景" || t == "下一个声景" || t == "换个声景" || t == "下一个环境音")
            {
                action = "next";
                return true;
            }
            if (t == "声景状态" || t == "环境音状态" || t == "当前声景" || t == "声音状态")
            {
                action = "status";
                return true;
            }
            if (t == "复位声景" || t == "重置声景" || t == "声景复位" || t == "重置环境音")
            {
                action = "reset";
                return true;
            }
            if (t.Contains("播放") || t.Contains("切到") || t.Contains("切换到") || t.Contains("来点") || t.Contains("听") || t.Contains("声景"))
            {
                string id = NormalizeId(t);
                if (!string.IsNullOrEmpty(id))
                {
                    action = "play";
                    soundscapeId = id;
                    return true;
                }
            }
            return false;
        }
    }

    /// <summary>确定性声景自动切换冷却状态（可由探针直接驱动）。</summary>
    [Serializable]
    public class SoundscapeCooldownState
    {
        public float lastSwitchTime = -999f;

        public bool CanSwitch(float now, float cooldownSeconds)
        {
            if (cooldownSeconds <= 0f) return false;
            if (float.IsNaN(now) || float.IsInfinity(now)) return false;
            if (now < lastSwitchTime) return false;
            return (now - lastSwitchTime) >= cooldownSeconds;
        }

        public void Mark(float now)
        {
            lastSwitchTime = now;
        }

        public void Reset()
        {
            lastSwitchTime = -999f;
        }
    }
}