using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using Museum.Preview;

namespace NB9.Exhibits
{
    /// <summary>
    /// R92 远距文字注视放大：头显里远处的铭牌 / 展板 / 导览牌字号受视场与透镜分辨率限制，
    /// 走到几米外就难以辨认。这里不改原牌排版，只在视线稳定停在“已经偏小”的文字牌上约 0.26 s 时，
    /// 于视野下方弹出一张高对比度世界空间阅读卡（固定约 1.2 m，正文等效 30 mm 高），把该牌当前文字
    /// 放大显示；走近后原牌本身可读即自动还原，不遮挡原牌。菜单 / 信息卡 / 放大 / 拆解 / AI 面板 / 巡馆
    /// 打开时全部让位。
    /// </summary>
    public class DistantTextReader : MonoBehaviour
    {
        public static DistantTextReader Instance { get; private set; }

        // ---- 触发与显示参数
        const float ScanInterval = 1.2f;        // 刷新牌面 bounds / 行数
        const float MinDistance = 2.1f;         // 更近时直接看原牌
        const float MaxDistance = 24f;
        const float DwellSeconds = 0.26f;       // 注视停留多久弹出阅读卡
        const float ReleaseSeconds = 0.38f;     // 视线移开后延迟收起，避免抖动
        const float MinReadableAngleDeg = 1.28f; // 单行字高对应视角小于此值 => 认为远处偏小
        const float ReleaseAngleMult = 1.25f;   // 走近到视角达到 1.25 倍阈值时直接还原
        const float MinBoardLineHeight = 0.042f; // 太小的装饰性小字不单独触发
        const float HitPadding = 0.16f;         // 视线命中容差（牌面外扩）
        const int MaxContentChars = 300;

        // ---- 阅读卡布局（世界空间 1 px = 1.15 mm，位于视野下方偏上于准星提示条）
        const float CardScale = 0.00115f;
        const float CardWidth = 940f;
        const float CardHeight = 220f;
        const float CardDistance = 1.2f;
        const float CardLocalY = -0.30f;
        const float MaxBodyHeight = 170f;

        static readonly Color CardBack = new Color(0.030f, 0.042f, 0.052f, 0.94f);
        static readonly Color Amber = new Color(0.96f, 0.66f, 0.26f, 0.98f);
        static readonly Color TextMain = new Color(1f, 0.99f, 0.95f, 0.99f);

        class BoardGroup
        {
            public Transform root;
            public readonly List<TextMesh> texts = new List<TextMesh>();
            public Bounds bounds;
            public float lineHeight;
            public bool valid;
        }

        readonly Dictionary<Transform, BoardGroup> _groups = new Dictionary<Transform, BoardGroup>();
        readonly List<BoardGroup> _list = new List<BoardGroup>();
        readonly StringBuilder _sb = new StringBuilder(512);
        readonly List<TextMesh> _sortScratch = new List<TextMesh>();

        bool _dirty = true;
        float _nextScan;
        float _nextDiscovery;
        Camera _cam;
        Museum.Preview.PlayerInputRouter _router;

        GameObject _root;
        Canvas _canvas;
        RectTransform _canvasRT;
        RectTransform _backRT;
        RectTransform _bottomLineRT;
        RectTransform _accentRT;
        RectTransform _bodyRT;
        Text _header;
        Text _body;
        Material _overlayMat;
        bool _built;

        BoardGroup _candidate;
        BoardGroup _active;
        float _candidateSince;
        float _activeLastSeen;
        float _activeDist;
        string _lastHeader;
        bool _cardVisible;

        // 供 Editor Play 验证 / 测试桥读取的只读状态
        public bool IsCardVisible { get { return _cardVisible; } }
        public int GroupCount { get { return _list.Count; } }
        public string ActiveText { get { return _cardVisible && _body != null ? _body.text : string.Empty; } }
        public float ActiveDistance { get { return _activeDist; } }
        public int ScanCount { get; private set; }
        public float LastScanMs { get; private set; }

        void Awake()
        {
            Instance = this;
            ResolveRefs();
        }

        void Start()
        {
            ResolveRefs();
            DiscoverActiveTexts();
        }

        /// <summary>收集场景中已固化或由旧逻辑生成、未经过 ExhibitStyle.Attach 登记的激活文字（含按需激活的分区导视牌）。</summary>
        void DiscoverActiveTexts()
        {
            TextMesh[] all = FindObjectsOfType<TextMesh>();
            for (int i = 0; i < all.Length; i++) RegisterOne(all[i]);
        }

        void ResolveRefs()
        {
            if (_cam == null) _cam = Camera.main;
            if (_router == null) _router = FindObjectOfType<Museum.Preview.PlayerInputRouter>();
        }

        /// <summary>由 ExhibitStyle.Attach 在运行时调用：登记所有新生成的世界空间文字（铭牌 / 展板 / 导览牌）。</summary>
        public static void Register(TextMesh tm)
        {
            if (!Application.isPlaying || tm == null) return;
            if (Instance == null)
            {
                GameObject go = new GameObject("_DistantTextReader");
                go.AddComponent<DistantTextReader>();
            }
            if (Instance != null) Instance.RegisterOne(tm);
        }

        void RegisterOne(TextMesh tm)
        {
            if (tm == null) return;
            Transform parent = tm.transform.parent;
            if (parent == null) return;
            BoardGroup g;
            if (!_groups.TryGetValue(parent, out g))
            {
                g = new BoardGroup { root = parent };
                _groups[parent] = g;
                _list.Add(g);
            }
            if (!g.texts.Contains(tm)) g.texts.Add(tm);
            _dirty = true;
        }

        void LateUpdate()
        {
            if (!Application.isPlaying) return;
            if (_cam == null || _router == null) ResolveRefs();
            bool xr = _router != null && _router.mode == Museum.Preview.InputMode.XR;
            if (!xr || _cam == null)
            {
                HideCard();
                _candidate = null;
                return;
            }
            if (IsBlocked())
            {
                HideCard();
                _candidate = null;
                return;
            }

            float now = Time.unscaledTime;
            if (_dirty || now >= _nextScan)
            {
                RefreshGroups();
                _nextScan = now + ScanInterval;
            }

            Vector3 eye = _cam.transform.position;
            Vector3 fwd = _cam.transform.forward;
            Ray ray = new Ray(eye, fwd);

            BoardGroup best = null;
            float bestScore = float.MaxValue;
            float bestDist = 0f;

            for (int i = 0; i < _list.Count; i++)
            {
                BoardGroup g = _list[i];
                if (g == null || !g.valid || g.lineHeight < MinBoardLineHeight) continue;

                Bounds b = g.bounds;
                b.Expand(HitPadding);
                float hitDist;
                if (!b.IntersectRay(ray, out hitDist)) continue;

                Vector3 cp = g.bounds.ClosestPoint(eye);
                float dist = Mathf.Max(0.01f, Vector3.Distance(eye, cp));
                if (dist < MinDistance || dist > MaxDistance) continue;

                float ang = Mathf.Atan2(g.lineHeight, dist) * Mathf.Rad2Deg;
                bool isActive = g == _active;
                if (!isActive && ang > MinReadableAngleDeg) continue;
                if (isActive && ang > MinReadableAngleDeg * ReleaseAngleMult) continue;

                Vector3 toCenter = g.bounds.center - eye;
                float off = Vector3.Angle(fwd, toCenter);
                float score = off + hitDist * 0.015f;
                if (isActive) score -= 0.8f; // 已弹出时优先保持，避免两块牌之间来回跳
                if (score < bestScore)
                {
                    bestScore = score;
                    best = g;
                    bestDist = dist;
                }
            }

            if (best != _candidate)
            {
                _candidate = best;
                _candidateSince = now;
            }

            if (best != null)
            {
                if (best == _active)
                {
                    _activeLastSeen = now;
                    _activeDist = bestDist;
                    UpdateHeader(bestDist);
                }
                else if (now - _candidateSince >= DwellSeconds)
                {
                    Activate(best, bestDist, now);
                }
            }
            else if (_active != null && now - _activeLastSeen > ReleaseSeconds)
            {
                HideCard();
            }
        }

        void RefreshGroups()
        {
            _dirty = false;
            ScanCount++;
            float t0 = Time.realtimeSinceStartup;
            // 常设厅分区按距离激活，未激活时 TextMesh 不在场景查询结果里；每 ~4.8 s 补扫一次新激活的分区文字
            float now = Time.unscaledTime;
            if (now >= _nextDiscovery)
            {
                _nextDiscovery = now + ScanInterval * 4f;
                DiscoverActiveTexts();
            }
            for (int i = _list.Count - 1; i >= 0; i--)
            {
                BoardGroup g = _list[i];
                if (g == null || g.root == null)
                {
                    _list.RemoveAt(i);
                    continue;
                }
                g.valid = false;
                g.lineHeight = 0f;
                g.bounds = new Bounds(g.root.position, Vector3.zero);
                bool hasBounds = false;
                for (int t = g.texts.Count - 1; t >= 0; t--)
                {
                    TextMesh tm = g.texts[t];
                    if (tm == null)
                    {
                        g.texts.RemoveAt(t);
                        continue;
                    }
                    if (!tm.gameObject.activeInHierarchy || string.IsNullOrEmpty(tm.text)) continue;
                    MeshRenderer mr = tm.GetComponent<MeshRenderer>();
                    if (mr == null || !mr.enabled) continue;
                    Bounds rb = mr.bounds;
                    if (rb.size.sqrMagnitude < 1e-8f) continue;
                    if (!hasBounds) { g.bounds = rb; hasBounds = true; }
                    else g.bounds.Encapsulate(rb);

                    string s = tm.text;
                    int lines = 1;
                    for (int c = 0; c < s.Length; c++) if (s[c] == '\n') lines++;
                    // 用世界 AABB 投影到文字自身的 Up 轴求字高：TextMesh 没有 MeshFilter，不能直接取局部网格；
                    // 平放在展台上的铭牌旋转后世界 Y 尺寸接近 0（R92 实测木屐铭牌），必须按文字平面法向换算。
                    Vector3 up = tm.transform.up;
                    float upLen = up.magnitude;
                    if (upLen > 1e-5f) up /= upLen;
                    Vector3 e = rb.extents;
                    float worldH = 2f * (Mathf.Abs(up.x) * e.x + Mathf.Abs(up.y) * e.y + Mathf.Abs(up.z) * e.z);
                    MeshFilter mf = tm.GetComponent<MeshFilter>();
                    if (mf != null && mf.sharedMesh != null)
                        worldH = mf.sharedMesh.bounds.size.y * Mathf.Abs(tm.transform.lossyScale.y);
                    float lineH = worldH / Mathf.Max(1, lines);
                    if (lineH > g.lineHeight) g.lineHeight = lineH;
                }
                g.valid = hasBounds;
            }
            LastScanMs = (Time.realtimeSinceStartup - t0) * 1000f;
        }

        string BuildContent(BoardGroup g)
        {
            _sortScratch.Clear();
            for (int i = 0; i < g.texts.Count; i++)
            {
                TextMesh tm = g.texts[i];
                if (tm == null || !tm.gameObject.activeInHierarchy || string.IsNullOrEmpty(tm.text)) continue;
                MeshRenderer mr = tm.GetComponent<MeshRenderer>();
                if (mr == null || !mr.enabled) continue;
                _sortScratch.Add(tm);
            }
            Transform root = g.root;
            _sortScratch.Sort((a, b) =>
            {
                Vector3 pa = root.InverseTransformPoint(a.transform.position);
                Vector3 pb = root.InverseTransformPoint(b.transform.position);
                int cy = pb.y.CompareTo(pa.y);
                if (cy != 0) return cy;
                return pa.x.CompareTo(pb.x);
            });

            _sb.Length = 0;
            for (int i = 0; i < _sortScratch.Count; i++)
            {
                string line = (_sortScratch[i].text ?? string.Empty).Trim();
                if (line.Length == 0) continue;
                if (_sb.Length > 0) _sb.Append('\n');
                int remain = MaxContentChars - _sb.Length;
                if (remain <= 0) break;
                if (line.Length > remain)
                {
                    _sb.Append(line, 0, Mathf.Max(0, remain - 1));
                    _sb.Append('…');
                    break;
                }
                _sb.Append(line);
            }
            return _sb.ToString();
        }

        void Activate(BoardGroup g, float dist, float now)
        {
            string content = BuildContent(g);
            if (string.IsNullOrEmpty(content)) return;
            EnsureBuilt();
            if (_canvas == null || _body == null) return;
            _active = g;
            _activeLastSeen = now;
            _activeDist = dist;
            _body.text = content;
            _lastHeader = null;
            UpdateHeader(dist);
            ResizeCardForBody();
            if (!_canvas.gameObject.activeSelf) _canvas.gameObject.SetActive(true);
            _cardVisible = true;
        }

        /// <summary>按当前牌面文字行数收紧卡片高度（1~2 行时不留大片空白）。</summary>
        void ResizeCardForBody()
        {
            if (_canvasRT == null || _body == null) return;
            float bodyH = MaxBodyHeight;
            float pref = _body.preferredHeight;
            if (pref > 1f) bodyH = Mathf.Clamp(pref + 2f, 38f, MaxBodyHeight);
            float h = 52f + bodyH + 14f;
            if (h < 104f) h = 104f;
            _canvasRT.sizeDelta = new Vector2(CardWidth, h);
            if (_backRT != null) _backRT.sizeDelta = new Vector2(CardWidth, h);
            if (_bottomLineRT != null) _bottomLineRT.anchoredPosition = new Vector2(0f, -(h - 2f));
            if (_accentRT != null) _accentRT.sizeDelta = new Vector2(8f, h);
            if (_bodyRT != null) _bodyRT.sizeDelta = new Vector2(CardWidth - 68f, bodyH);
        }

        void UpdateHeader(float dist)
        {
            if (_header == null) return;
            string h = "远距阅读  ·  " + dist.ToString("0.0") + " m  ·  走近后自动还原原牌";
            if (h == _lastHeader) return;
            _lastHeader = h;
            _header.text = h;
        }

        void HideCard()
        {
            _active = null;
            _cardVisible = false;
            _lastHeader = null;
            if (_canvas != null && _canvas.gameObject.activeSelf) _canvas.gameObject.SetActive(false);
        }

        static bool IsBlocked()
        {
            if (VrUtilityPanel.IsOpen || VrRadialMenu.IsOpen || VrSceneMenu.IsOpen) return true;
            if (NB9.AI.RuntimeAiManager.BlocksVrInteraction) return true;
            if (MuseumAutoTour.IsRunning) return true;
            if (ExhibitSwapController.IsOpen) return true;
            ExhibitWorldUI ui = ExhibitWorldUI.Instance;
            if (ui != null && ui.HasActiveOverlay) return true;
            return false;
        }

        void EnsureBuilt()
        {
            if (_built) return;
            if (_cam == null) _cam = Camera.main;
            if (_cam == null) return;
            _built = true;

            Shader overlayShader = Resources.Load<Shader>("Shaders/ExhibitOverlayUI");
            if (overlayShader == null) overlayShader = Shader.Find("NB9/OverlayUI");
            if (overlayShader != null)
            {
                _overlayMat = new Material(overlayShader);
                _overlayMat.hideFlags = HideFlags.HideAndDontSave;
            }

            _root = new GameObject("_DistantTextReaderUI");
            _root.transform.SetParent(_cam.transform, false);
            _root.transform.localPosition = Vector3.zero;
            _root.transform.localRotation = Quaternion.identity;
            _root.transform.localScale = Vector3.one;

            GameObject go = new GameObject("DistantReadCanvas", typeof(RectTransform));
            go.transform.SetParent(_root.transform, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            _canvasRT = rt;
            rt.sizeDelta = new Vector2(CardWidth, CardHeight);
            rt.localPosition = new Vector3(0f, CardLocalY, CardDistance);
            rt.localRotation = Quaternion.identity;
            rt.localScale = Vector3.one * CardScale;
            _canvas = go.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.WorldSpace;
            _canvas.worldCamera = _cam;
            _canvas.sortingOrder = 35;

            Image back = AddImage(go.transform, "Back", 0f, 0f, CardWidth, CardHeight, CardBack);
            _backRT = back.rectTransform;
            AddImage(go.transform, "TopLine", 0f, 0f, CardWidth, 2f, new Color(1f, 0.90f, 0.72f, 0.26f));
            Image bottomLine = AddImage(go.transform, "BottomLine", 0f, CardHeight - 2f, CardWidth, 2f, new Color(1f, 0.90f, 0.72f, 0.16f));
            _bottomLineRT = bottomLine.rectTransform;
            Image accent = AddImage(go.transform, "AccentBar", 0f, 0f, 8f, CardHeight, Amber);
            _accentRT = accent.rectTransform;

            _header = AddText(go.transform, "Header", 34f, 10f, CardWidth - 68f, 30f,
                20, Amber, TextAnchor.MiddleLeft);

            AddImage(go.transform, "Divider", 34f, 44f, CardWidth - 68f, 1.5f, new Color(1f, 1f, 1f, 0.12f));

            // 必须 UpperLeft：MiddleLeft + BestFit 会在 5~6 行时把首行顶到标题上（R92 实测）
            _body = AddText(go.transform, "Body", 34f, 52f, CardWidth - 68f, MaxBodyHeight,
                26, TextMain, TextAnchor.UpperLeft, true, 18, 26);
            // BestFit 只有在纵向限制为 Truncate 时才会真正按高度缩字号；Overflow 会忽略高度、溢出卡片
            _body.verticalOverflow = VerticalWrapMode.Truncate;
            _bodyRT = _body.rectTransform;
            _body.lineSpacing = 1.14f;

            go.SetActive(false);
            _cardVisible = false;
        }

        static Image AddImage(Transform parent, string name, float x, float y, float width, float height, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(width, height);
            rt.localScale = Vector3.one;
            Image img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            Material m = Instance != null ? Instance._overlayMat : null;
            if (m != null) img.material = m;
            return img;
        }

        Text AddText(Transform parent, string name, float x, float y, float width, float height,
            int fontSize, Color color, TextAnchor alignment, bool bestFit = false, int minSize = 14, int maxSize = 40)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(width, height);
            rt.localScale = Vector3.one;
            Text text = go.AddComponent<Text>();
            text.font = ExhibitStyle.Typeface;
            if (_overlayMat != null) text.material = _overlayMat;
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.supportRichText = false;
            text.raycastTarget = false;
            text.lineSpacing = 1.12f;
            if (bestFit)
            {
                text.resizeTextForBestFit = true;
                text.resizeTextMinSize = minSize;
                text.resizeTextMaxSize = maxSize;
            }
            return text;
        }
    }
}
