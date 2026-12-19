using System.Collections;
using System.Collections.Generic;
using Museum.Preview;
using NB9.Exhibits;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NB9.Stamps
{
    /// <summary>
    /// 桌面端数字印章 / 服务与临展占位面板（OnGUI + 系统字体，不依赖 UI 包/字体资源）：
    /// - J 打开/关闭，Esc 关闭；打开时若桌面鼠标被锁定则释放，便于点击；
    /// - 「数字印章」页展示本地后端的 31 件主展品印章目录与已收集状态（可点击「收集」调用 /ai/stamps/collect 演示）；
    /// - 「服务与临展」页展示 /service/info 占位模板，verified=false 时明确提示“未确认占位，以官方公告/现场服务台为准”；
    /// - 无网络时优先显示上次缓存，再退回内置占位；不采集/显示个人信息，不打印密钥；
    /// - 头显端 OnGUI 不可见，本组件预留 Open/Close/Toggle 与数据字段供后续 ExhibitWorldUI 世界空间面板接入。
    /// </summary>
    [DefaultExecutionOrder(-35)]
    public class StampServicePanel : MonoBehaviour
    {
        public string baseUrl = "http://127.0.0.1:8000";
        public string sessionId = "default";
        public float requestTimeoutSeconds = 4f;
        public bool autoLoadOnStart = true;
        public KeyCode toggleKey = KeyCode.J;

        public static bool IsOpen { get; private set; }
        public bool PanelOpen { get { return IsOpen; } }

        public StampListResponse Stamps { get; private set; }
        public ServiceInfoResponse ServiceInfo { get; private set; }
        public string StampsSource { get; private set; } = "none";
        public string ServiceSource { get; private set; } = "none";
        public string StampsMessage { get; private set; }
        public string ServiceMessage { get; private set; }
        public bool LoadingStamps { get; private set; }
        public bool LoadingService { get; private set; }

        int tab; // 0 stamps, 1 service
        Vector2 stampsScroll;
        Vector2 serviceScroll;
        string collectingId;
        string actionMessage;
        float actionMessageUntil;

        Font font;
        Texture2D white;
        GUIStyle titleStyle, subStyle, smallStyle, bodyStyle, btnStyle, tabStyle, tabActiveStyle, rowNameStyle, rowMetaStyle, badgeCollectedStyle, badgeOpenStyle, noticeStyle, bannerStyle;
        bool stylesReady;
        int cachedFontSizeKey = -1;

        FirstPersonController controller;
        PlayerInputRouter router;
        ExhibitInfoPanel infoPanel;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            IsOpen = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBootstrap()
        {
            if (SceneManager.GetActiveScene().name != "SampleScene") return;
            if (FindObjectOfType<StampServicePanel>() != null) return;
            GameObject go = new GameObject("_StampServiceUI");
            go.AddComponent<StampServicePanel>();
        }

        void Start()
        {
            ResolveRefs();
            if (autoLoadOnStart) RefreshAll();
        }

        void OnEnable()
        {
            if (!Application.isPlaying) return;
        }

        void OnDisable()
        {
            LoadingStamps = false;
            LoadingService = false;
            if (IsOpen) IsOpen = false;
        }

        void OnDestroy()
        {
            if (IsOpen) IsOpen = false;
            DestroySafe(font);
            DestroySafe(white);
        }

        void Update()
        {
            if (!Application.isPlaying) return;
            ResolveRefs();
            if (Input.GetKeyDown(toggleKey)) Toggle();
            if (IsOpen && Input.GetKeyDown(KeyCode.Escape)) Close();

            if (IsOpen && controller != null && router != null && router.mode == InputMode.Desktop && Cursor.lockState == CursorLockMode.Locked)
            {
                controller.SetCursorLocked(false);
            }
        }

        void ResolveRefs()
        {
            if (controller == null) controller = FindObjectOfType<FirstPersonController>();
            if (router == null) router = FindObjectOfType<PlayerInputRouter>();
            if (infoPanel == null) infoPanel = FindObjectOfType<ExhibitInfoPanel>();
        }

        // ---- 公开控制 API（桌面快捷键与后续 XR 世界空间 UI 共用） ----
        public void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        public void Open()
        {
            if (IsOpen) return;
            ResolveRefs();
            if (infoPanel != null && infoPanel.IsShown) return; // 不覆盖展品信息卡
            IsOpen = true;
            if (Stamps == null && !LoadingStamps) RefreshStamps();
            if (ServiceInfo == null && !LoadingService) RefreshService();
        }

        public void Close()
        {
            IsOpen = false;
        }

        public void RefreshAll()
        {
            RefreshStamps();
            RefreshService();
            actionMessage = null;
        }

        public void RefreshStamps()
        {
            if (LoadingStamps) return;
            LoadingStamps = true;
            StampsMessage = null;
            StartCoroutine(StampServiceClient.FetchStampsRoutine(baseUrl, sessionId, requestTimeoutSeconds, ApplyStamps));
        }

        public void RefreshService()
        {
            if (LoadingService) return;
            LoadingService = true;
            ServiceMessage = null;
            StartCoroutine(StampServiceClient.FetchServiceInfoRoutine(baseUrl, requestTimeoutSeconds, ApplyServiceInfo));
        }

        public void ApplyStamps(StampFetchResult result)
        {
            LoadingStamps = false;
            if (result == null) return;
            StampsSource = string.IsNullOrEmpty(result.source) ? "unknown" : result.source;
            StampsMessage = result.message;
            if (result.data != null) Stamps = result.data;
            else if (!result.ok) Stamps = null;
        }

        public void ApplyServiceInfo(ServiceFetchResult result)
        {
            LoadingService = false;
            if (result == null) return;
            ServiceSource = string.IsNullOrEmpty(result.source) ? "unknown" : result.source;
            ServiceMessage = result.message;
            ServiceInfo = result.data ?? StampServiceClient.BuildFallbackServiceInfo();
        }

        public void RequestCollect(string exhibitId)
        {
            if (string.IsNullOrEmpty(exhibitId) || collectingId != null) return;
            collectingId = exhibitId;
            actionMessage = "正在收集印章…";
            actionMessageUntil = float.MaxValue;
            StartCoroutine(CollectRoutine(exhibitId));
        }

        IEnumerator CollectRoutine(string exhibitId)
        {
            yield return StampServiceClient.CollectStampRoutine(baseUrl, sessionId, exhibitId, requestTimeoutSeconds, r =>
            {
                collectingId = null;
                if (r != null && r.ok && r.data != null)
                {
                    ApplyCollected(r.data);
                    actionMessage = r.data.first_time ? "首次收集成功" : "该印章已收集过";
                }
                else
                {
                    actionMessage = r != null ? r.message : "收集失败";
                }
                actionMessageUntil = Time.unscaledTime + 4f;
            });
        }

        void ApplyCollected(StampCollectResponse data)
        {
            if (Stamps == null || data == null) return;
            StampItemDto[] items = Stamps.items ?? new StampItemDto[0];
            int collected = 0;
            for (int i = 0; i < items.Length; i++)
            {
                StampItemDto it = items[i];
                if (it == null) continue;
                if (it.exhibit_id == data.exhibit_id)
                {
                    it.collected = true;
                    it.collected_at = data.collected_at;
                }
                if (it.collected) collected++;
            }
            Stamps.items = items;
            Stamps.collected_count = data.collected_count > 0 ? data.collected_count : collected;
            if (data.total > 0) Stamps.total = data.total;
            Stamps.completed = data.completed || (Stamps.total > 0 && Stamps.collected_count >= Stamps.total);
            try
            {
                PlayerPrefs.SetString(StampServiceClient.StampsCacheKey, JsonUtility.ToJson(Stamps));
                PlayerPrefs.Save();
            }
            catch { }
        }

        // ---- OnGUI ----
        void EnsureStyles(float s)
        {
            if (font == null)
            {
                font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "SimHei", "SimSun", "Arial" }, 16);
                if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            }
            if (white == null)
            {
                white = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                white.SetPixel(0, 0, Color.white);
                white.Apply();
                white.hideFlags = HideFlags.HideAndDontSave;
            }
            int key = Mathf.RoundToInt(s * 100f);
            if (stylesReady && key == cachedFontSizeKey) return;
            cachedFontSizeKey = key;

            titleStyle = new GUIStyle { font = font, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, fontSize = Mathf.RoundToInt(21f * s), wordWrap = false };
            titleStyle.normal.textColor = new Color(0.98f, 0.94f, 0.84f, 0.98f);
            subStyle = new GUIStyle { font = font, alignment = TextAnchor.MiddleLeft, fontSize = Mathf.RoundToInt(12f * s), wordWrap = false };
            subStyle.normal.textColor = new Color(0.78f, 0.82f, 0.84f, 0.92f);
            smallStyle = new GUIStyle { font = font, alignment = TextAnchor.MiddleLeft, fontSize = Mathf.RoundToInt(11.5f * s), wordWrap = false };
            smallStyle.normal.textColor = new Color(0.74f, 0.78f, 0.80f, 0.88f);
            bodyStyle = new GUIStyle { font = font, alignment = TextAnchor.UpperLeft, fontSize = Mathf.RoundToInt(12.5f * s), wordWrap = true };
            bodyStyle.normal.textColor = new Color(0.93f, 0.93f, 0.90f, 0.96f);
            noticeStyle = new GUIStyle { font = font, alignment = TextAnchor.UpperLeft, fontSize = Mathf.RoundToInt(12f * s), wordWrap = true };
            noticeStyle.normal.textColor = new Color(1f, 0.84f, 0.52f, 0.98f);
            rowNameStyle = new GUIStyle { font = font, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, fontSize = Mathf.RoundToInt(14.5f * s), wordWrap = false };
            rowNameStyle.normal.textColor = new Color(0.97f, 0.95f, 0.90f, 0.98f);
            rowMetaStyle = new GUIStyle { font = font, alignment = TextAnchor.MiddleLeft, fontSize = Mathf.RoundToInt(11f * s), wordWrap = false };
            rowMetaStyle.normal.textColor = new Color(0.66f, 0.72f, 0.75f, 0.9f);
            badgeCollectedStyle = new GUIStyle { font = font, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(11.5f * s) };
            badgeCollectedStyle.normal.textColor = new Color(0.45f, 0.90f, 0.66f, 0.98f);
            badgeOpenStyle = new GUIStyle { font = font, alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(11.5f * s) };
            badgeOpenStyle.normal.textColor = new Color(0.72f, 0.74f, 0.75f, 0.85f);
            bannerStyle = new GUIStyle { font = font, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, fontSize = Mathf.RoundToInt(13.5f * s), wordWrap = false };
            bannerStyle.normal.textColor = new Color(0.98f, 0.85f, 0.55f, 0.98f);

            btnStyle = new GUIStyle(GUI.skin.button)
            {
                font = font,
                fontSize = Mathf.RoundToInt(12.5f * s),
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false,
                padding = new RectOffset(Mathf.RoundToInt(8f * s), Mathf.RoundToInt(8f * s), Mathf.RoundToInt(4f * s), Mathf.RoundToInt(4f * s)),
            };
            btnStyle.normal.textColor = new Color(0.95f, 0.93f, 0.86f, 0.98f);
            btnStyle.hover.textColor = Color.white;
            tabStyle = new GUIStyle(btnStyle)
            {
                fontStyle = FontStyle.Normal,
                fontSize = Mathf.RoundToInt(13.5f * s),
            };
            tabActiveStyle = new GUIStyle(tabStyle)
            {
                fontStyle = FontStyle.Bold,
            };
            tabActiveStyle.normal.textColor = new Color(1f, 0.88f, 0.58f, 1f);
            stylesReady = true;
        }

        void OnGUI()
        {
            if (!Application.isPlaying) return;
            ResolveRefs();
            if (router != null && router.mode == InputMode.XR) return; // 头显端 OnGUI 不可见，后续走世界空间 UI
            if (!IsOpen) return;

            float s = Mathf.Clamp(Screen.height / 1080f, 0.72f, 1.25f);
            EnsureStyles(s);
            if (white == null || font == null) return;

            float w = Mathf.Min(Screen.width - 36f, 780f * s);
            float h = Mathf.Min(Screen.height - 36f, 660f * s);
            Rect card = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
            DrawRect(card, new Color(0.05f, 0.065f, 0.08f, 0.965f));
            DrawRect(new Rect(card.x, card.y, card.width, 3f * s), new Color(0.82f, 0.68f, 0.36f, 0.95f));
            DrawRect(new Rect(card.x, card.yMax - 1f * s, card.width, 1f * s), new Color(0.82f, 0.68f, 0.36f, 0.35f));

            float pad = 22f * s;
            float x = card.x + pad;
            float cw = card.width - pad * 2f;
            float y = card.y + 16f * s;

            // 标题行
            float headerH = 38f * s;
            GUI.Label(new Rect(x, y, cw - 88f * s, headerH), "数字印章 · 服务与临展", titleStyle);
            if (GUI.Button(new Rect(x + cw - 80f * s, y + 2f * s, 80f * s, 30f * s), "关闭 Esc", btnStyle)) Close();
            y += headerH;

            // 状态行
            string sourceLabel = SourceLabel(tab == 0 ? StampsSource : ServiceSource);
            string status = (tab == 0
                ? (LoadingStamps ? "正在加载印章目录…" : ("来源：" + sourceLabel + " · 会话 " + (string.IsNullOrEmpty(sessionId) ? "default" : sessionId)))
                : (LoadingService ? "正在加载服务/临展信息…" : ("来源：" + sourceLabel + " · 只读占位模板")));
            GUI.Label(new Rect(x, y, cw - 86f * s, 24f * s), status, subStyle);
            if (GUI.Button(new Rect(x + cw - 78f * s, y - 2f * s, 78f * s, 26f * s), "刷新", btnStyle)) RefreshAll();
            y += 30f * s;

            // 标签页
            float tabW = 164f * s;
            float tabH = 34f * s;
            string stampTab = "数字印章" + (Stamps != null ? "  " + Stamps.collected_count + "/" + Stamps.total : "");
            string serviceTab = "服务与临展" + (ServiceInfo != null ? "  " + ServiceItemCount(ServiceInfo) : "");
            if (GUI.Button(new Rect(x, y, tabW, tabH), stampTab, tab == 0 ? tabActiveStyle : tabStyle)) { tab = 0; stampsScroll = Vector2.zero; }
            if (GUI.Button(new Rect(x + tabW + 8f * s, y, tabW, tabH), serviceTab, tab == 0 ? tabStyle : tabActiveStyle)) { tab = 1; serviceScroll = Vector2.zero; }
            y += tabH + 8f * s;
            DrawRect(new Rect(x, y, cw, 1f * s), new Color(1f, 1f, 1f, 0.12f));
            y += 10f * s;

            float footerH = 26f * s;
            float contentBottom = card.yMax - pad - footerH;
            Rect content = new Rect(x, y, cw, Mathf.Max(120f * s, contentBottom - y));

            if (tab == 0) DrawStampsTab(content, s);
            else DrawServiceTab(content, s);

            // 底部提示
            string footer = !string.IsNullOrEmpty(actionMessage) && Time.unscaledTime < actionMessageUntil
                ? actionMessage
                : "J 开关 · Esc 关闭 · 印章为课程演示数据 · 服务/临展未确认信息请以馆方公告与现场服务台为准";
            GUI.Label(new Rect(x, card.yMax - pad - footerH + 4f * s, cw, footerH), footer, smallStyle);
        }

        void DrawStampsTab(Rect area, float s)
        {
            float y = area.y;
            if (Stamps != null)
            {
                float progress = Stamps.total > 0 ? Mathf.Clamp01((float)Stamps.collected_count / Stamps.total) : 0f;
                string summary = "已收集 " + Stamps.collected_count + " / " + Stamps.total + (Stamps.completed ? "  ·  已集齐全部印章" : "  ·  参观展台并收集数字印章");
                GUI.Label(new Rect(area.x, y, area.width, 26f * s), summary, bannerStyle);
                Rect barBg = new Rect(area.x, y + 28f * s, area.width, 6f * s);
                DrawRect(barBg, new Color(1f, 1f, 1f, 0.10f));
                DrawRect(new Rect(barBg.x, barBg.y, barBg.width * progress, barBg.height), new Color(0.86f, 0.70f, 0.36f, 0.95f));
                y += 42f * s;
            }

            if (!string.IsNullOrEmpty(StampsMessage) && StampsSource != "network")
            {
                float mh = Mathf.Max(22f * s, noticeStyle.CalcHeight(new GUIContent(StampsMessage), area.width));
                GUI.Label(new Rect(area.x, y, area.width, mh), StampsMessage, noticeStyle);
                y += mh + 4f * s;
            }

            if (Stamps == null || Stamps.items == null || Stamps.items.Length == 0)
            {
                string msg = LoadingStamps
                    ? "正在从本地后端加载数字印章目录…"
                    : "离线占位：暂未连接本地后端（" + baseUrl + "）。\n印章目录需后端 /ai/stamps 提供 31 件主展品与当前会话收集状态；请启动后端后点击“刷新”。";
                GUI.Label(new Rect(area.x, y + 8f * s, area.width, 80f * s), msg, bodyStyle);
                return;
            }

            float rowH = 48f * s;
            float gap = 6f * s;
            float listH = area.yMax - y;
            int count = Stamps.items.Length;
            float totalH = count * (rowH + gap) + 4f * s;
            stampsScroll = GUI.BeginScrollView(new Rect(area.x, y, area.width, listH), stampsScroll, new Rect(0f, 0f, area.width - 18f * s, totalH));
            float rowW = area.width - 24f * s;
            for (int i = 0; i < count; i++)
            {
                StampItemDto it = Stamps.items[i];
                if (it == null) continue;
                float ry = i * (rowH + gap);
                Rect row = new Rect(0f, ry, rowW, rowH);
                DrawRect(row, i % 2 == 0 ? new Color(1f, 1f, 1f, 0.055f) : new Color(1f, 1f, 1f, 0.03f));
                if (it.collected) DrawRect(new Rect(row.x, row.y, 3f * s, row.height), new Color(0.45f, 0.90f, 0.66f, 0.9f));

                Rect badge = new Rect(row.x + 12f * s, row.y + (rowH - 24f * s) * 0.5f, 66f * s, 24f * s);
                if (it.collected)
                {
                    DrawRect(badge, new Color(0.16f, 0.36f, 0.27f, 0.75f));
                    GUI.Label(badge, "✓ 已收集", badgeCollectedStyle);
                }
                else
                {
                    DrawRect(badge, new Color(1f, 1f, 1f, 0.07f));
                    GUI.Label(badge, "○ 未收集", badgeOpenStyle);
                }

                float textX = badge.xMax + 12f * s;
                float btnW = it.collected ? 0f : 70f * s;
                float textW = rowW - (textX - row.x) - btnW - 16f * s;
                if (string.IsNullOrEmpty(it.collected_at))
                    GUI.Label(new Rect(textX, row.y + 4f * s, textW, 22f * s), string.IsNullOrEmpty(it.name) ? it.exhibit_id : it.name, rowNameStyle);
                else
                    GUI.Label(new Rect(textX, row.y + 4f * s, textW, 22f * s), string.IsNullOrEmpty(it.name) ? it.exhibit_id : it.name, rowNameStyle);
                string meta = it.exhibit_id;
                if (!string.IsNullOrEmpty(it.era)) meta += " · " + it.era;
                if (!string.IsNullOrEmpty(it.category)) meta += " · " + it.category;
                GUI.Label(new Rect(textX, row.y + 25f * s, textW, 18f * s), meta, rowMetaStyle);

                if (!it.collected)
                {
                    bool busy = collectingId != null;
                    GUI.enabled = !busy;
                    if (GUI.Button(new Rect(row.xMax - btnW - 10f * s, row.y + (rowH - 28f * s) * 0.5f, btnW, 28f * s), collectingId == it.exhibit_id ? "…" : "收集", btnStyle))
                        RequestCollect(it.exhibit_id);
                    GUI.enabled = true;
                }
            }
            GUI.EndScrollView();
        }

        void DrawServiceTab(Rect area, float s)
        {
            float y = area.y;
            ServiceInfoResponse data = ServiceInfo;
            if (data == null)
            {
                string msg = LoadingService ? "正在从本地后端加载服务/临展信息…" : "服务/临展信息尚未加载，请点击“刷新”。";
                GUI.Label(new Rect(area.x, y + 8f * s, area.width, 60f * s), msg, bodyStyle);
                return;
            }

            string notice = data.notice;
            if (string.IsNullOrEmpty(notice)) notice = data.verified ? "信息已确认。" : "信息尚未确认，请以宁波博物馆官方公告与现场服务台为准。";
            string noticeText = (data.verified ? "已确认 · " : "未确认占位 · 以官方公告/现场服务台为准 · ") + notice;
            if (!string.IsNullOrEmpty(ServiceMessage) && ServiceSource != "network") noticeText = ServiceMessage + "\n" + noticeText;
            float noticeH = Mathf.Max(44f * s, noticeStyle.CalcHeight(new GUIContent(noticeText), area.width - 20f * s) + 14f * s);
            Rect noticeRect = new Rect(area.x, y, area.width, noticeH);
            DrawRect(noticeRect, new Color(0.36f, 0.26f, 0.10f, 0.45f));
            GUI.Label(new Rect(noticeRect.x + 10f * s, noticeRect.y + 6f * s, noticeRect.width - 20f * s, noticeRect.height - 10f * s), noticeText, noticeStyle);
            y += noticeH + 8f * s;

            ServiceInfoItemDto[] items = data.items ?? new ServiceInfoItemDto[0];
            if (items.Length == 0)
            {
                GUI.Label(new Rect(area.x, y + 8f * s, area.width, 50f * s), "暂无服务/临展条目。", bodyStyle);
                return;
            }

            float innerW = area.width - 24f * s;
            float cardGap = 8f * s;
            float totalH = 6f * s;
            float[] heights = new float[items.Length];
            for (int i = 0; i < items.Length; i++)
            {
                ServiceInfoItemDto it = items[i];
                string answer = it != null ? it.answer : string.Empty;
                float ah = Mathf.Max(20f * s, bodyStyle.CalcHeight(new GUIContent(answer), innerW - 92f * s));
                heights[i] = 14f * s + 22f * s + ah + 10f * s;
                totalH += heights[i] + cardGap;
            }

            float listH = area.yMax - y;
            serviceScroll = GUI.BeginScrollView(new Rect(area.x, y, area.width, listH), serviceScroll, new Rect(0f, 0f, innerW, totalH));
            float cy = 0f;
            for (int i = 0; i < items.Length; i++)
            {
                ServiceInfoItemDto it = items[i];
                if (it == null) continue;
                float ch = heights[i];
                Rect row = new Rect(0f, cy, innerW, ch);
                DrawRect(row, new Color(1f, 1f, 1f, i % 2 == 0 ? 0.055f : 0.035f));

                string category = string.IsNullOrEmpty(it.category) ? "服务" : it.category;
                Rect catRect = new Rect(row.x + 10f * s, row.y + 10f * s, 66f * s, 22f * s);
                DrawRect(catRect, new Color(0.82f, 0.68f, 0.36f, 0.22f));
                GUI.Label(catRect, category, badgeCollectedStyle);

                Rect verifiedRect = new Rect(row.xMax - 70f * s, row.y + 10f * s, 60f * s, 22f * s);
                if (it.verified) GUI.Label(verifiedRect, "已确认", badgeCollectedStyle);
                else GUI.Label(verifiedRect, "未确认", badgeOpenStyle);

                float tx = catRect.xMax + 10f * s;
                float tw = row.xMax - tx - 78f * s;
                GUI.Label(new Rect(tx, row.y + 8f * s, tw, 24f * s), it.question, rowNameStyle);
                GUI.Label(new Rect(tx, row.y + 34f * s, row.xMax - tx - 12f * s, ch - 38f * s), it.answer, bodyStyle);

                cy += ch + cardGap;
            }
            GUI.EndScrollView();
        }

        static int ServiceItemCount(ServiceInfoResponse data)
        {
            if (data == null) return 0;
            if (data.items != null) return data.items.Length;
            return Mathf.Max(0, data.count);
        }

        static string SourceLabel(string source)
        {
            if (source == "network") return "本地后端";
            if (source == "cache") return "上次缓存（后端不可用）";
            if (source == "fallback") return "离线占位（后端不可用）";
            if (source == "offline") return "离线占位（后端不可用）";
            return "未加载";
        }

        void DrawRect(Rect r, Color c)
        {
            if (white == null) return;
            Color prev = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, white);
            GUI.color = prev;
        }

        static void DestroySafe(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}