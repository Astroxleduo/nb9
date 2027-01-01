using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using NB9.Exhibits;
using NB9.Settings;
using UnityEngine;

namespace NB9.AI
{
    /// <summary>
    /// F-3/T28 云端多模态桥接：
    /// 1) 麦克风短句录音（16-bit PCM WAV，最长 12 秒）→ /ai/asr → SubmitText；
    /// 2) assistant 回复文本 → /ai/tts → AudioSource 播放，与 ExhibitAudioGuide 单音轨互斥（导览优先）；
    /// 3) 虚拟相机截图（≤512×512 JPEG，触发即上传识别，不再二次确认）→ /ai/vision，不落盘。
    /// 离线 Mock 或隐私开关关闭时全部降级为文字提示，不发送任何音频/图像。
    /// </summary>
    [DefaultExecutionOrder(-24)]
    public class AiVoiceController : MonoBehaviour
    {
        public const int MaxRecordSeconds = 12;
        public const int RecordSampleRate = 16000;
        const int VisionMaxSide = 512;

        RuntimeAiManager manager;
        AudioSource ttsSource;
        AudioClip pendingDestroyClip;
        Coroutine synthRoutine;
        bool initialized;
        // R86：AI 语音同样降低默认输出（1.0 → 0.7），与导览语音保持接近的响度。
        float ttsVolume = 0.7f;

        bool recording;
        float recordStartedAt;
        AudioClip recordClip;
        bool transcribing;
        bool synthesizing;
        bool visionBusy;
        bool warnedMicUnavailable;

        public bool IsRecording { get { return recording; } }
        public float RecordingSeconds { get { return recording ? Mathf.Max(0f, Time.unscaledTime - recordStartedAt) : 0f; } }
        public bool IsTranscribing { get { return transcribing; } }
        public bool IsSynthesizing { get { return synthesizing; } }
        public bool IsSpeakingTts { get { return ttsSource != null && ttsSource.isPlaying; } }
        /// <summary>兼容旧调用：截图上传已改为触发即上传，不再进入待确认状态。</summary>
        public bool HasPendingVision { get { return false; } }
        public float TtsVolume { get { return ttsVolume; } }
        public void SetTtsVolume(float value)
        {
            ttsVolume = Mathf.Clamp01(value);
            if (ttsSource != null) ttsSource.volume = ttsVolume;
        }
        /// <summary>兼容旧调用：截图上传已改为触发即上传，不保留待确认问题。</summary>
        public string PendingVisionQuestion { get { return string.Empty; } }

        public void Initialize(RuntimeAiManager mgr)
        {
            if (mgr != null) manager = mgr;
            EnsureAudioSource();
            initialized = manager != null;
        }

        void EnsureAudioSource()
        {
            if (ttsSource != null) return;
            ttsSource = gameObject.GetComponent<AudioSource>();
            if (ttsSource == null) ttsSource = gameObject.AddComponent<AudioSource>();
            ttsSource.playOnAwake = false;
            ttsSource.loop = false;
            ttsSource.spatialBlend = 0f;
            ttsSource.volume = ttsVolume;
        }

        AiCloudProvider Cloud { get { return manager != null ? manager.Provider as AiCloudProvider : null; } }

        bool CloudReady
        {
            get
            {
                return Cloud != null && manager.ProviderConfig != null && manager.ProviderConfig.IsCloudConfigured;
            }
        }

        void Update()
        {
            if (manager == null) manager = RuntimeAiManager.Instance;
            if (!initialized && manager != null) Initialize(manager);
            if (pendingDestroyClip != null)
            {
                Destroy(pendingDestroyClip);
                pendingDestroyClip = null;
            }

            if (recording && !GameSettingsController.IsFeatureEnabled("ai_voice"))
            {
                CancelRecording();
            }
            // R68：语音播报（TTS）独立开关，关闭后立即停止正在合成/播放的播报，但不影响麦克风录音。
            if (!GameSettingsController.IsFeatureEnabled("ai_tts") && (IsSpeakingTts || IsSynthesizing))
            {
                StopSpeaking("settings_tts_disabled");
            }
            if (recording && Time.unscaledTime - recordStartedAt >= MaxRecordSeconds)
            {
                StopRecordingAndTranscribe();
            }

            // 单音轨互斥：语音导览优先，导览开始播放/加载时立即让出音轨
            if (ttsSource != null && ttsSource.isPlaying && manager != null && manager.AudioGuide != null
                && (manager.AudioGuide.IsPlaying || manager.AudioGuide.IsLoading))
            {
                string reason = manager.AudioGuide.IsPlaying ? "guide_playing" : "guide_loading";
                StopPlaybackOnly(reason);
                AuditTts("stopped", "cloud_tts", reason);
            }
        }

        // ------------------------------------------------------------------ 录音 → ASR
        public bool ToggleRecording()
        {
            if (recording)
            {
                StopRecordingAndTranscribe();
                return false;
            }
            return StartRecording();
        }

        public bool StartRecording()
        {
            if (manager == null) manager = RuntimeAiManager.Instance;
            if (manager == null) return false;
            if (!GameSettingsController.IsFeatureEnabled("ai_voice"))
            {
                Notify("语音输入已在设置中关闭（F3 设置面板可重新开启；语音播报为独立开关）。");
                return false;
            }
            EnsureAudioSource();
            if (transcribing)
            {
                Notify("正在转写语音，请稍候。");
                return false;
            }
            if (!CloudReady)
            {
                Notify("当前为离线 Mock 或未配置云代理，语音上传不可用；请使用文字或本地命令词。");
                return false;
            }
            if (manager.ProviderConfig == null || !manager.ProviderConfig.AllowAudioUpload)
            {
                Notify("未允许上传语音片段（隐私开关关闭），请使用文字指令。");
                return false;
            }
            if (Microphone.devices == null || Microphone.devices.Length == 0)
            {
                if (!warnedMicUnavailable)
                {
                    warnedMicUnavailable = true;
                    Notify("未检测到麦克风设备，仍可使用文字输入。");
                }
                return false;
            }

            StopSpeaking("record_start");
            AudioClip clip = null;
            try
            {
                clip = Microphone.Start(null, false, MaxRecordSeconds, RecordSampleRate);
            }
            catch (Exception ex)
            {
                clip = null;
                if (manager != null) manager.RecordError("AI_MIC_START", ex.Message);
            }
            if (clip == null)
            {
                Notify("麦克风启动失败（请检查系统麦克风权限），请使用文字输入。");
                return false;
            }
            recordClip = clip;
            recording = true;
            recordStartedAt = Time.unscaledTime;
            if (manager != null)
            {
                manager.RecordEvent("asr", "开始录音（上限 " + MaxRecordSeconds + " 秒）");
                string keyHint = manager != null ? manager.PushToTalkKeyLabel : "F5";
                if (manager.Ui != null) manager.Ui.AddMessage("system", "开始录音（最长 " + MaxRecordSeconds + " 秒）：松开 " + keyHint + " 或再次点击按钮结束并发送，Esc 取消。");
            }
            AuditAsr("recording", "max_sec=" + MaxRecordSeconds);
            return true;
        }

        public void CancelRecording()
        {
            if (!recording) return;
            recording = false;
            try { Microphone.End(null); } catch (Exception) { }
            if (recordClip != null)
            {
                Destroy(recordClip);
                recordClip = null;
            }
            AuditAsr("cancelled", "user_or_panel_close");
        }

        public void StopRecordingAndTranscribe()
        {
            if (!recording) return;
            if (!GameSettingsController.IsFeatureEnabled("ai_voice"))
            {
                CancelRecording();
                return;
            }
            recording = false;
            float duration = Mathf.Clamp(Time.unscaledTime - recordStartedAt, 0.3f, MaxRecordSeconds);
            AudioClip clip = recordClip;
            recordClip = null;
            try { Microphone.End(null); } catch (Exception) { }
            if (clip == null)
            {
                Notify("录音失败：未获取到音频。");
                return;
            }
            byte[] wav = null;
            try { wav = EncodeWav(clip, duration); }
            catch (Exception ex)
            {
                if (manager != null) manager.RecordError("AI_MIC_ENCODE", ex.Message);
                Notify("录音编码失败，请重试或使用文字输入。");
            }
            Destroy(clip);
            if (wav == null || wav.Length <= 44)
            {
                Notify("录音内容为空或编码失败，请重试。");
                return;
            }
            transcribing = true;
            AuditAsr("uploading", "duration=" + duration.ToString("0.0", CultureInfo.InvariantCulture) + "s,bytes=" + wav.Length);
            if (manager != null) manager.RecordEvent("asr", "上传语音片段转写（" + duration.ToString("0.0", CultureInfo.InvariantCulture) + " 秒）");
            StartCoroutine(TranscribeRoutine(wav, duration));
        }

        IEnumerator TranscribeRoutine(byte[] wav, float duration)
        {
            AiCloudProvider cloud = Cloud;
            if (cloud == null)
            {
                transcribing = false;
                Notify("云端 ASR 不可用，请使用文字输入。");
                AuditAsr("error", "provider_unavailable");
                yield break;
            }
            string text = null;
            string err = null;
            yield return StartCoroutine(cloud.Transcribe(wav, "wav", duration, delegate(string t, string e)
            {
                text = t;
                err = e;
            }));
            transcribing = false;
            if (!string.IsNullOrEmpty(err))
            {
                if (manager != null) manager.RecordError("AI_ASR_FAILED", err);
                AuditAsr("error", err);
                Notify("语音识别不可用（需连接后端）；离线可用：左摇杆←→ 选快捷提问 + A 发送，或长按 Y 后直接按 A 发送预设问题。");
                yield break;
            }
            text = (text ?? string.Empty).Trim();
            AuditAsr("ok", "chars=" + text.Length);
            if (text.Length == 0)
            {
                Notify("未识别到有效语音，请重试或输入文字。");
                yield break;
            }
            if (manager != null)
            {
                manager.RecordEvent("asr", "转写成功（" + text.Length + " 字）");
                manager.SubmitText(text);
            }
        }

        void AuditAsr(string state, string detail)
        {
            if (manager == null || manager.Audit == null) return;
            manager.Audit.LogEvent("asr_state", new Dictionary<string, object>
            {
                { "state", state },
                { "detail", AiLogSanitizer.Sanitize(detail ?? string.Empty, 80) }
            });
        }

        // ------------------------------------------------------------------ TTS 播放
        public void Speak(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            if (!GameSettingsController.IsFeatureEnabled("ai_tts"))
            {
                AuditTts("skipped_disabled", "none", "settings_ai_tts_off");
                return;
            }
            if (manager == null) manager = RuntimeAiManager.Instance;
            text = text.Trim();
            if (text.Length == 0) return;
            if (text.Length > 1000) text = text.Substring(0, 1000);

            if (!CloudReady)
            {
                AuditTts("mock_text_only", "none", "cloud_unavailable");
                return;
            }
            if (manager != null && manager.AudioGuide != null && (manager.AudioGuide.IsPlaying || manager.AudioGuide.IsLoading))
            {
                AuditTts("skipped_due_to_guide", "none", "");
                return;
            }
            StopSpeaking("replace");
            synthRoutine = StartCoroutine(SpeakRoutine(text));
        }

        IEnumerator SpeakRoutine(string text)
        {
            synthesizing = true;
            AiCloudProvider cloud = Cloud;
            byte[] audio = null;
            string err = null;
            if (cloud != null)
            {
                yield return StartCoroutine(cloud.Synthesize(text, "stella", "wav", delegate(byte[] data, string e)
                {
                    audio = data;
                    err = e;
                }));
            }
            else
            {
                err = "cloud_unavailable";
            }
            synthesizing = false;
            synthRoutine = null;
            if (!string.IsNullOrEmpty(err))
            {
                if (manager != null) manager.RecordError("AI_TTS_FAILED", err);
                AuditTts("error", "none", err);
                yield break;
            }
            if (manager != null && manager.AudioGuide != null && (manager.AudioGuide.IsPlaying || manager.AudioGuide.IsLoading))
            {
                AuditTts("skipped_due_to_guide", "none", "");
                yield break;
            }
            AudioClip clip = null;
            try { clip = DecodeWav(audio); }
            catch (Exception ex)
            {
                if (manager != null) manager.RecordError("AI_TTS_DECODE", ex.Message);
                AuditTts("decode_error", "none", ex.Message);
                yield break;
            }
            if (clip == null)
            {
                AuditTts("decode_error", "none", "invalid_wav");
                yield break;
            }
            EnsureAudioSource();
            StopPlaybackOnly("replace_before_play");
            ttsSource.clip = clip;
            ttsSource.Play();
            AuditTts("playing", "cloud_tts", "stella/wav");
            if (manager != null) manager.RecordEvent("tts_state", "云端 TTS 播放中");
        }

        public void StopSpeaking(string reason)
        {
            if (synthRoutine != null)
            {
                StopCoroutine(synthRoutine);
                synthRoutine = null;
            }
            bool wasSynthesizing = synthesizing;
            synthesizing = false;
            bool wasPlaying = ttsSource != null && ttsSource.isPlaying;
            StopPlaybackOnly(reason);
            if (wasPlaying) AuditTts("stopped", "cloud_tts", reason);
            else if (wasSynthesizing) AuditTts("cancelled_synthesis", "cloud_tts", reason);
        }

        void StopPlaybackOnly(string reason)
        {
            if (ttsSource == null) return;
            AudioClip oldClip = ttsSource.clip;
            ttsSource.Stop();
            ttsSource.clip = null;
            // 延迟到下一帧销毁旧 AudioClip，避免在播放/导览切换调用栈内直接 Destroy 造成音频线程重入
            if (oldClip != null)
            {
                if (pendingDestroyClip != null) Destroy(pendingDestroyClip);
                pendingDestroyClip = oldClip;
            }
        }

        void AuditTts(string state, string audioSource, string detail)
        {
            if (manager == null || manager.Audit == null) return;
            manager.Audit.LogEvent("tts_state", new Dictionary<string, object>
            {
                { "state", state },
                { "audio_source", audioSource ?? "none" },
                { "detail", AiLogSanitizer.Sanitize(detail ?? string.Empty, 80) }
            });
        }

        // ------------------------------------------------------------------ 虚拟相机截图 → Vision
        public bool RequestVision(string question)
        {
            if (manager == null) manager = RuntimeAiManager.Instance;
            if (manager == null) return false;
            if (!GameSettingsController.IsFeatureEnabled("ai_voice"))
            {
                Notify("语音输入与多模态能力已在设置中关闭（F3 可重新开启）。");
                return false;
            }
            if (!CloudReady)
            {
                Notify("当前为离线 Mock 或未配置云代理，图像理解不可用。");
                return false;
            }
            if (manager.ProviderConfig == null || !manager.ProviderConfig.AllowVirtualCameraUpload)
            {
                Notify("未允许上传虚拟相机截图（隐私开关关闭）。");
                return false;
            }
            if (visionBusy)
            {
                Notify("正在识别画面，请稍候。");
                return false;
            }
            string q = string.IsNullOrEmpty(question) ? "请描述我面前看到的展品。" : question.Trim();
            if (q.Length > 500) q = q.Substring(0, 500);
            // 触发即截图上传识别，不走「确认执行/取消」二次确认。
            AuditVision("direct_request", 0, 0, "question_chars=" + q.Length);
            manager.RecordEvent("vision", "直接截图上传识别（≤512×512，不落盘）");
            StartCoroutine(VisionRoutine(q));
            return true;
        }

        /// <summary>兼容旧接口：截图上传已改为触发即上传，无待确认截图可确认/取消。</summary>
        public void ConfirmVision(bool accept)
        {
        }

        IEnumerator VisionRoutine(string question)
        {
            visionBusy = true;
            Camera cam = Camera.main;
            if (cam == null)
            {
                Camera[] cams = UnityEngine.Object.FindObjectsOfType<Camera>();
                for (int i = 0; i < cams.Length; i++)
                {
                    if (cams[i] != null && cams[i].isActiveAndEnabled) { cam = cams[i]; break; }
                }
            }
            if (cam == null)
            {
                visionBusy = false;
                Notify("未找到虚拟相机，无法截图。");
                AuditVision("error", 0, 0, "no_camera");
                yield break;
            }
            yield return new WaitForEndOfFrame();
            byte[] jpg = null;
            int w = 0;
            int h = 0;
            try { jpg = CaptureCameraJpeg(cam, out w, out h); }
            catch (Exception ex)
            {
                if (manager != null) manager.RecordError("AI_VISION_CAPTURE", ex.Message);
                AuditVision("capture_error", 0, 0, ex.Message);
            }
            if (jpg == null || jpg.Length == 0)
            {
                visionBusy = false;
                Notify("虚拟相机截图失败，可继续使用文字助手。");
                yield break;
            }
            AuditVision("uploading", w, h, "bytes=" + jpg.Length);
            if (manager != null) manager.RecordEvent("vision", "上传虚拟相机截图 " + w + "x" + h + "（≤512×512，不落盘）");
            AiCloudProvider cloud = Cloud;
            string answer = null;
            string err = null;
            if (cloud != null)
            {
                string snapshotJson = manager != null ? manager.GetStateSnapshotJson() : null;
                yield return StartCoroutine(cloud.DescribeImage(jpg, w, h, question, true, delegate(string t, string e)
                {
                    answer = t;
                    err = e;
                }, snapshotJson));
            }
            else
            {
                err = "cloud_unavailable";
            }
            visionBusy = false;
            if (!string.IsNullOrEmpty(err))
            {
                if (manager != null)
                {
                    manager.RecordError("AI_VISION_FAILED", err);
                    if (manager.Ui != null) manager.Ui.AddMessage("system", "图像识别失败：" + err + "（可继续文字对话）");
                }
                AuditVision("error", w, h, err);
                yield break;
            }
            answer = (answer ?? string.Empty).Trim();
            AuditVision("ok", w, h, "chars=" + answer.Length);
            if (manager != null)
            {
                if (answer.Length > 0)
                {
                    if (manager.Ui != null) manager.Ui.AddMessage("assistant", "【画面】" + answer);
                    manager.RecordEvent("llm_text", "画面识别：" + (answer.Length > 80 ? answer.Substring(0, 80) : answer));
                    Speak(answer);
                }
                else
                {
                    if (manager.Ui != null) manager.Ui.AddMessage("system", "图像识别未返回内容。");
                }
            }
        }

        static byte[] CaptureCameraJpeg(Camera cam, out int outW, out int outH)
        {
            int sw = cam.pixelWidth > 0 ? cam.pixelWidth : Screen.width;
            int sh = cam.pixelHeight > 0 ? cam.pixelHeight : Screen.height;
            if (sw <= 0) sw = 1280;
            if (sh <= 0) sh = 720;
            float scale = Mathf.Min(1f, (float)VisionMaxSide / Mathf.Max(sw, sh));
            outW = Mathf.Max(1, Mathf.RoundToInt(sw * scale));
            outH = Mathf.Max(1, Mathf.RoundToInt(sh * scale));

            RenderTexture rt = RenderTexture.GetTemporary(outW, outH, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
            RenderTexture prevTarget = cam.targetTexture;
            RenderTexture prevActive = RenderTexture.active;
            Texture2D tex = null;
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                tex = new Texture2D(outW, outH, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, outW, outH), 0, 0, false);
                tex.Apply(false, false);
                return tex.EncodeToJPG(80);
            }
            finally
            {
                cam.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                RenderTexture.ReleaseTemporary(rt);
                if (tex != null) Destroy(tex);
            }
        }

        void AuditVision(string state, int width, int height, string detail)
        {
            if (manager == null || manager.Audit == null) return;
            manager.Audit.LogEvent("vision_state", new Dictionary<string, object>
            {
                { "state", state },
                { "width", width },
                { "height", height },
                { "detail", AiLogSanitizer.Sanitize(detail ?? string.Empty, 80) }
            });
        }

        // ------------------------------------------------------------------ WAV 编解码
        static byte[] EncodeWav(AudioClip clip, float durationSec)
        {
            if (clip == null) return null;
            int freq = clip.frequency > 0 ? clip.frequency : RecordSampleRate;
            int ch = Mathf.Max(1, clip.channels);
            int total = clip.samples * ch;
            if (total <= 0) return null;
            float[] data = new float[total];
            if (!clip.GetData(data, 0)) return null;
            int frames = Mathf.Clamp(Mathf.RoundToInt(durationSec * freq), 1, clip.samples);
            int pcmBytes = frames * 2;
            byte[] wav = new byte[44 + pcmBytes];
            WriteAscii(wav, 0, "RIFF");
            WriteInt(wav, 4, 36 + pcmBytes);
            WriteAscii(wav, 8, "WAVE");
            WriteAscii(wav, 12, "fmt ");
            WriteInt(wav, 16, 16);
            WriteShort(wav, 20, 1);
            WriteShort(wav, 22, 1);
            WriteInt(wav, 24, freq);
            WriteInt(wav, 28, freq * 2);
            WriteShort(wav, 32, 2);
            WriteShort(wav, 34, 16);
            WriteAscii(wav, 36, "data");
            WriteInt(wav, 40, pcmBytes);
            int offset = 44;
            for (int i = 0; i < frames; i++)
            {
                float sum = 0f;
                for (int c = 0; c < ch; c++) sum += data[i * ch + c];
                float sample = Mathf.Clamp(sum / ch, -1f, 1f);
                short s = (short)Mathf.RoundToInt(sample * 32767f);
                wav[offset++] = (byte)(s & 0xFF);
                wav[offset++] = (byte)((s >> 8) & 0xFF);
            }
            return wav;
        }

        static AudioClip DecodeWav(byte[] wav)
        {
            if (wav == null || wav.Length < 44) return null;
            if (wav[0] != 'R' || wav[1] != 'I' || wav[2] != 'F' || wav[3] != 'F') return null;
            int pos = 12;
            int format = 0;
            int channels = 0;
            int rate = 0;
            int bits = 0;
            int dataPos = -1;
            int dataLen = 0;
            while (pos + 8 <= wav.Length)
            {
                string id = Encoding.ASCII.GetString(wav, pos, 4);
                int size = ReadInt(wav, pos + 4);
                pos += 8;
                if (id == "fmt " && pos + 16 <= wav.Length)
                {
                    format = ReadShort(wav, pos);
                    channels = ReadShort(wav, pos + 2);
                    rate = ReadInt(wav, pos + 4);
                    bits = ReadShort(wav, pos + 14);
                }
                else if (id == "data")
                {
                    // 流式 TTS 可能返回 0xFFFFFFFF 占位长度（RIFF/data size 未回填），按实际剩余字节解析
                    dataPos = pos;
                    int remain = wav.Length - pos;
                    dataLen = (size <= 0 || size > remain) ? remain : size;
                    break;
                }
                if (size < 0) break;
                pos += size + (size & 1);
            }
            if (dataPos < 0 || format != 1 || channels < 1 || rate <= 0) return null;
            if (bits != 8 && bits != 16 && bits != 24 && bits != 32) return null;
            int bytesPerSample = bits / 8;
            int frameSize = bytesPerSample * channels;
            int frames = dataLen / frameSize;
            if (frames <= 0) return null;
            float[] data = new float[frames * channels];
            for (int i = 0; i < data.Length; i++)
            {
                int p = dataPos + i * bytesPerSample;
                float v;
                if (bits == 16) v = (short)(wav[p] | (wav[p + 1] << 8)) / 32768f;
                else if (bits == 8) v = (wav[p] - 128) / 128f;
                else if (bits == 24)
                {
                    int x = wav[p] | (wav[p + 1] << 8) | (wav[p + 2] << 16);
                    if ((x & 0x800000) != 0) x |= ~0xFFFFFF;
                    v = x / 8388608f;
                }
                else
                {
                    int x = wav[p] | (wav[p + 1] << 8) | (wav[p + 2] << 16) | (wav[p + 3] << 24);
                    v = x / 2147483648f;
                }
                data[i] = Mathf.Clamp(v, -1f, 1f);
            }
            AudioClip clip = AudioClip.Create("ai_tts", frames, channels, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static void WriteAscii(byte[] buffer, int offset, string text)
        {
            if (buffer == null || offset < 0 || offset + text.Length > buffer.Length) return;
            for (int i = 0; i < text.Length; i++) buffer[offset + i] = (byte)text[i];
        }

        static void WriteShort(byte[] buffer, int offset, int value)
        {
            buffer[offset] = (byte)(value & 0xFF);
            buffer[offset + 1] = (byte)((value >> 8) & 0xFF);
        }

        static void WriteInt(byte[] buffer, int offset, int value)
        {
            buffer[offset] = (byte)(value & 0xFF);
            buffer[offset + 1] = (byte)((value >> 8) & 0xFF);
            buffer[offset + 2] = (byte)((value >> 16) & 0xFF);
            buffer[offset + 3] = (byte)((value >> 24) & 0xFF);
        }

        static int ReadShort(byte[] buffer, int offset)
        {
            return buffer[offset] | (buffer[offset + 1] << 8);
        }

        static int ReadInt(byte[] buffer, int offset)
        {
            return buffer[offset] | (buffer[offset + 1] << 8) | (buffer[offset + 2] << 16) | (buffer[offset + 3] << 24);
        }

        void Notify(string text)
        {
            if (manager != null) manager.Toast(text);
        }

        public void Shutdown()
        {
            CancelRecording();
            StopSpeaking("destroy");
            if (pendingDestroyClip != null)
            {
                Destroy(pendingDestroyClip);
                pendingDestroyClip = null;
            }
            if (manager != null && manager.Ui != null) manager.Ui.SetPending(string.Empty, false);
        }
    }
}