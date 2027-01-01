using NB9.Exhibits;
using UnityEngine;
using UnityEngine.UI;

namespace Museum.Preview
{
    /// <summary>
    /// PICO / VR 手柄左右转盘轮盘（世界空间 UI，跟随视线）。
    ///
    /// - 默认按住左侧轮盘触发键约 0.28 s（左摇杆按下 L3；键位设置可改为左手 Y 或两者均可）：
    ///   打开「场景导航轮盘」（8 扇区：入口/五厅/特别展区/返回上一处），推左摇杆指向扇区，松开触发键或按扳机确认。
    /// - 默认按住右侧轮盘触发键约 0.28 s（右摇杆按下 R3；键位设置可改为右手 B 或两者均可）：
    ///   打开「展品工具轮盘」（信息卡/语音导览/放大观察/结构拆解/换下一件/恢复原展品/停止语音/视角回正），
    ///   推右摇杆指向扇区，松开触发键或按扳机确认；B/Y 短按仍由 VrSceneMenu 处理为返回/视角回正。
    /// - 轮盘打开期间通过 VrSceneMenu.BlocksInteraction / BlocksPlayerMovement 冻结移动、展品拾取与门禁；
    ///   没有推摇杆直接松开则取消，不误触功能。
    /// </summary>
    [DefaultExecutionOrder(-35)]
    public class VrRadialMenu : MonoBehaviour
    {
        public PlayerInputRouter router;
        public FirstPersonController controller;
        public PanoramaHUD hud;
        public ExhibitInfoPanel panel;
        public ExhibitInspectController inspect;
        public ExhibitDisassemblyController disassembly;
        public ExhibitInteractor interactor;
        public ExhibitAudioGuide audioGuide;
        public ExhibitSwapController swap;
        public ExhibitWorldUI worldUI;

        [Header("轮盘手感")]
        [Tooltip("轮盘触发键按住多久打开轮盘（秒）；默认由左/右摇杆按下 L3/R3 触发")]
        public float openHoldSeconds = VrKeyBindingProfile.RadialHoldSeconds;
        [Tooltip("摇杆进入扇区选择的阈值（R58 从 0.45 降至 0.35，按住摇杆时更易选到）")]
        public float stickDeadzone = 0.35f;
        [Tooltip("摇杆回到中心附近（低于该值）保持一小段时间可取消已选扇区，避免松手回中误选")]
        public float stickReleaseDeadzone = 0.18f;
        [Tooltip("回中保持多久才取消已选扇区（秒）；短于抬拇指松键的时间，避免正常确认被误取消")]
        public float centerCancelSeconds = 0.18f;
        [Tooltip("世界空间画布缩放（640 px * 0.001 = 0.64 m）")]
        public float uiScale = 0.0010f;
        public Vector3 localOffset = new Vector3(0f, -0.02f, 1.05f);

        public static bool IsOpen { get; private set; }
        /// <summary>0=关闭，1=左手场景导航轮盘，2=右手展品工具轮盘。</summary>
        public static int ActiveSide { get; private set; }
        public int SelectedIndex { get; private set; } = -1;
        public bool HasSelection { get; private set; }
        public bool IsBuilt { get { return built; } }
        public bool IsVisible { get { return root != null && root.gameObject.activeSelf; } }

        public static readonly string[] LeftLabels =
        {
            "入口大厅", "河姆渡民俗", "越窑青瓷", "青铜银器",
            "明清竹刻", "圆明园兽首", "特别展区", "返回上一处"
        };
        public static readonly string[] RightLabels =
        {
            "信息卡", "语音导览", "放大观察", "结构拆解",
            "换下一件", "恢复原展品", "停止语音", "视角回正"
        };

        static readonly Color LeftColor = new Color(0.42f, 0.80f, 0.94f, 1f);
        static readonly Color RightColor = new Color(0.98f, 0.68f, 0.26f, 1f);
        static readonly Color TextNormal = new Color(0.96f, 0.97f, 0.98f, 0.96f);
        static readonly Color TextDim = new Color(0.86f, 0.88f, 0.90f, 0.75f);

        Camera view;
        Material overlayMat;
        Canvas canvas;
        RectTransform root;
        Image backPlate, ringBase, highlight, centerDisc;
        Text titleText, badgeText, selectedText, hintText;
        readonly Text[] labels = new Text[8];
        Sprite baseSprite, highlightSprite, circleSprite;
        Texture2D baseTex, highlightTex, circleTex;
        bool built;

        float holdLeft, holdRight;
        float centerTimer;
        bool suppressLeft, suppressRight;
        // R75：右手展品工具轮盘打开瞬间缓存的注视目标（PICO 真机上轮盘打开期间拾取被冻结，
        // 若不缓存，确认时几乎必然拿不到展品而提示“请先注视一件展品”）。
        ExhibitInfo cachedTarget;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            IsOpen = false;
            ActiveSide = 0;
        }

        void Awake()
        {
            ResolveRefs();
        }

        void Start()
        {
            ResolveRefs();
        }

        void OnDisable()
        {
            if (IsOpen) Close();
        }

        void OnDestroy()
        {
            if (overlayMat != null) Destroy(overlayMat);
            if (baseSprite != null) Destroy(baseSprite);
            if (highlightSprite != null) Destroy(highlightSprite);
            if (circleSprite != null) Destroy(circleSprite);
            if (baseTex != null) Destroy(baseTex);
            if (highlightTex != null) Destroy(highlightTex);
            if (circleTex != null) Destroy(circleTex);
        }

        void ResolveRefs()
        {
            if (router == null) router = GetComponent<PlayerInputRouter>();
            if (controller == null) controller = GetComponent<FirstPersonController>();
            if (hud == null) hud = GetComponent<PanoramaHUD>();
            if (worldUI == null) worldUI = FindObjectOfType<ExhibitWorldUI>();
            if (panel == null) panel = FindObjectOfType<ExhibitInfoPanel>();
            if (inspect == null) inspect = FindObjectOfType<ExhibitInspectController>();
            if (disassembly == null) disassembly = FindObjectOfType<ExhibitDisassemblyController>();
            if (interactor == null) interactor = GetComponent<ExhibitInteractor>();
            if (interactor == null) interactor = FindObjectOfType<ExhibitInteractor>();
            if (audioGuide == null) audioGuide = FindObjectOfType<ExhibitAudioGuide>();
            if (swap == null) swap = FindObjectOfType<ExhibitSwapController>();
        }

        bool IsXrMode { get { return router != null && router.mode == InputMode.XR; } }

        void Update()
        {
            if (!Application.isPlaying) return;
            if (router == null) ResolveRefs();
            if (!IsXrMode)
            {
                if (IsOpen) Close();
                holdLeft = holdRight = 0f;
                return;
            }
            var input = router.Active;
            if (input == null)
            {
                if (IsOpen) Close();
                return;
            }

            if (VrUtilityPanel.IsOpen)
            {
                holdLeft = holdRight = 0f;
                if (IsOpen) Close();
                return;
            }

            if (IsOpen)
            {
                UpdateOpen(input);
                return;
            }

            if (!CanOpen())
            {
                holdLeft = holdRight = 0f;
                return;
            }

            float dt = Time.unscaledDeltaTime;
            if (input.LeftRadialHeld)
            {
                if (suppressLeft) { holdLeft = 0f; }
                else
                {
                    holdLeft += dt;
                    if (holdLeft >= openHoldSeconds) Open(1);
                }
            }
            else { holdLeft = 0f; suppressLeft = false; }

            if (IsOpen) return;

            if (input.RightRadialHeld)
            {
                if (suppressRight) { holdRight = 0f; }
                else
                {
                    holdRight += dt;
                    if (holdRight >= openHoldSeconds) Open(2);
                }
            }
            else { holdRight = 0f; suppressRight = false; }
        }

        bool CanOpen()
        {
            if (NB9.AI.RuntimeAiManager.BlocksVrInteraction) return false;
            if (VrSceneMenu.IsOpen) return false;
            if (VrUtilityPanel.IsOpen) return false;
            if (panel != null && panel.IsShown) return false;
            if (inspect != null && inspect.IsInspecting) return false;
            if (disassembly != null && disassembly.IsEngaged) return false;
            if (ExhibitSwapController.IsOpen) return false;
            return true;
        }

        void UpdateOpen(IPlayerInput input)
        {
            int side = ActiveSide;
            if (side == 1)
            {
                if (!input.LeftRadialHeld)
                {
                    ConfirmOrCancel();
                    return;
                }
            }
            else
            {
                if (!input.RightRadialHeld)
                {
                    ConfirmOrCancel();
                    return;
                }
            }

            // 标准手柄习惯：B/Y 短按也取消轮盘（由摇杆触发打开时不会与松开确认冲突：
            // 若轮盘本身由 Y/B 触发，松开 Y/B 会先在上面的 !Held 分支确认并返回，BackDown 不会在这里抢先取消）
            if (input.BackDown)
            {
                if (side == 1) suppressLeft = true; else suppressRight = true;
                Close();
                ExhibitWorldUI.Toast("已取消");
                return;
            }

            if (input.MenuDown)
            {
                // 取消后直到触发键松开都不再累计，避免仍按住 L3/R3/Y/B 时立刻重新弹出
                if (side == 1) suppressLeft = true; else suppressRight = true;
                Close();
                ExhibitWorldUI.Toast("已取消");
                return;
            }

            Vector2 stick = side == 1 ? input.Move : input.Look;
            float mag = stick.magnitude;
            if (mag >= stickDeadzone)
            {
                centerTimer = 0f;
                float ang = Mathf.Atan2(stick.x, stick.y) * Mathf.Rad2Deg;
                if (ang < 0f) ang += 360f;
                int idx = Mathf.RoundToInt(ang / 45f) % 8;
                if (!HasSelection || idx != SelectedIndex)
                {
                    SelectedIndex = idx;
                    HasSelection = true;
                    UpdateVisuals();
                    if (side == 1) XrHaptics.Left(0.10f, 0.02f); else XrHaptics.Right(0.10f, 0.02f);
                }
            }
            else if (HasSelection && mag <= stickReleaseDeadzone)
            {
                // 回中保持 0.18s 才清空选择：主动回中取消可以生效，但抬拇指松开 L3/R3 的瞬间不会误取消
                centerTimer += Time.unscaledDeltaTime;
                if (centerTimer >= centerCancelSeconds)
                {
                    centerTimer = 0f;
                    SelectedIndex = -1;
                    HasSelection = false;
                    UpdateVisuals();
                    if (side == 1) XrHaptics.Left(0.06f, 0.015f); else XrHaptics.Right(0.06f, 0.015f);
                }
            }
            else
            {
                centerTimer = 0f;
            }

            if (input.InteractDown)
            {
                if (side == 1) suppressLeft = true; else suppressRight = true;
                ConfirmOrCancel();
            }
        }

        void ConfirmOrCancel()
        {
            int side = ActiveSide;
            int idx = SelectedIndex;
            bool ok = HasSelection && idx >= 0 && idx < 8;
            Close();
            XrHaptics.Both(ok ? 0.26f : 0.12f, ok ? 0.05f : 0.03f);
            if (!ok)
            {
                ExhibitWorldUI.Toast("已取消 · 未选择");
                return;
            }
            if (side == 1) ExecuteLeft(idx); else ExecuteRight(idx);
        }

        public void OpenLeft() { Open(1); }
        public void OpenRight() { Open(2); }

        void Open(int side)
        {
            if (IsOpen) return;
            EnsureBuilt();
            if (root == null) return;
            ActiveSide = side;
            IsOpen = true;
            SelectedIndex = -1;
            HasSelection = false;
            holdLeft = holdRight = 0f;
            centerTimer = 0f;
            cachedTarget = null;
            if (side == 2)
            {
                if (panel != null && panel.IsShown) cachedTarget = panel.CurrentInfo;
                if (cachedTarget == null && interactor != null) cachedTarget = interactor.Current;
                if (cachedTarget != null) Nb9Log.V("[XR] 右手轮盘缓存目标 " + cachedTarget.exhibitId);
                else Nb9Log.V("[XR] 右手轮盘打开时未注视展品");
            }
            root.gameObject.SetActive(true);
            UpdateVisuals();
            if (side == 1) XrHaptics.Left(0.18f, 0.05f); else XrHaptics.Right(0.18f, 0.05f);
            Nb9Log.V("[XR] 打开" + (side == 1 ? "左手场景导航轮盘" : "右手展品工具轮盘"));
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            ActiveSide = 0;
            SelectedIndex = -1;
            HasSelection = false;
            centerTimer = 0f;
            // R75：关闭当帧抑制拾取，避免扳机确认穿透成“又打开了信息卡”
            VrSceneMenu.SuppressInteractionThisFrame();
            if (root != null) root.gameObject.SetActive(false);
        }

        /// <summary>测试/脚本直接选择扇区（0-7）。</summary>
        public void SelectSector(int index)
        {
            if (!IsOpen) return;
            if (index < 0 || index >= 8) return;
            SelectedIndex = index;
            HasSelection = true;
            UpdateVisuals();
        }

        /// <summary>测试/脚本直接确认当前扇区。</summary>
        public void ConfirmSelection()
        {
            if (!IsOpen) return;
            ConfirmOrCancel();
        }

        public void ExecuteLeft(int index)
        {
            if (index >= 0 && index <= 4)
            {
                if (hud == null || index >= hud.HotspotCount) { ExhibitWorldUI.Toast("导览点不可用"); return; }
                string title = hud.HotspotTitle(index);
                hud.TeleportTo(index);
                ExhibitWorldUI.Toast("已传送 · " + title);
                return;
            }
            if (index == 5)
            {
                if (hud == null || hud.HotspotCount <= 8) { ExhibitWorldUI.Toast("兽首厅导览点不可用"); return; }
                string title = hud.HotspotTitle(8);
                hud.TeleportTo(8);
                ExhibitWorldUI.Toast("已传送 · " + title);
                return;
            }
            if (index == 6)
            {
                if (controller == null) controller = GetComponent<FirstPersonController>();
                if (controller != null)
                {
                    controller.Teleport(new Vector3(-36.5f, -0.55f, -30.75f));
                    controller.SetLook(0f, 0f);
                }
                ExhibitWorldUI.Toast("已传送 · 特别展区");
                return;
            }
            if (index == 7)
            {
                if (hud == null) return;
                string target = hud.ReturnToPrevious();
                ExhibitWorldUI.Toast(string.IsNullOrEmpty(target) ? "无返回记录" : "已返回 · " + target);
            }
        }

        public void ExecuteRight(int index)
        {
            ResolveRefs();
            if (index == 7)
            {
                if (panel != null && panel.IsShown)
                {
                    panel.Hide();
                    ExhibitWorldUI.Toast("已关闭信息卡");
                }
                else
                {
                    if (controller != null) controller.RecenterView();
                    ExhibitWorldUI.Toast("视角已回正");
                }
                return;
            }
            if (index == 6)
            {
                if (audioGuide != null) audioGuide.StopPlaybackForSettings();
                ExhibitWorldUI.Toast("已停止语音");
                return;
            }
            if (index == 4)
            {
                if (swap == null) swap = ExhibitSwapController.Instance;
                if (swap == null) { ExhibitWorldUI.Toast("自由换展不可用"); return; }
                string msg = swap.HandleAiCommand("给我面前换一个模型");
                ExhibitWorldUI.Toast(string.IsNullOrEmpty(msg) ? "已换下一件" : TrimToast(msg));
                return;
            }
            if (index == 5)
            {
                if (swap == null) swap = ExhibitSwapController.Instance;
                if (swap == null) { ExhibitWorldUI.Toast("自由换展不可用"); return; }
                string msg = swap.HandleAiCommand("恢复原展品");
                ExhibitWorldUI.Toast(string.IsNullOrEmpty(msg) ? "已恢复原展品" : TrimToast(msg));
                return;
            }

            ExhibitInfo info = null;
            if (panel != null && panel.IsShown) info = panel.CurrentInfo;
            if (info == null) info = cachedTarget;
            if (info == null && interactor != null) info = interactor.Current;
            cachedTarget = null;
            if (info == null)
            {
                ExhibitWorldUI.Toast("请先注视一件展品");
                return;
            }

            if (index == 0)
            {
                if (interactor == null) interactor = FindObjectOfType<ExhibitInteractor>();
                if (interactor != null) interactor.Select(info); else if (panel != null) panel.Show(info);
                ExhibitWorldUI.Toast("信息卡 · " + info.displayName);
                return;
            }
            if (index == 1)
            {
                if (panel != null && !panel.IsShown)
                {
                    if (interactor != null) interactor.Select(info); else panel.Show(info);
                }
                if (audioGuide == null) audioGuide = FindObjectOfType<ExhibitAudioGuide>();
                if (audioGuide == null) { ExhibitWorldUI.Toast("语音导览不可用"); return; }
                audioGuide.TogglePlay();
                ExhibitWorldUI.Toast(audioGuide.IsPlaying ? "语音导览 · 播放" : "语音导览 · 暂停");
                return;
            }
            if (index == 2)
            {
                if (inspect == null) inspect = FindObjectOfType<ExhibitInspectController>();
                if (inspect == null) { ExhibitWorldUI.Toast("放大观察不可用"); return; }
                inspect.Begin(info);
                ExhibitWorldUI.Toast("放大观察 · " + info.displayName);
                return;
            }
            if (index == 3)
            {
                if (disassembly == null) disassembly = FindObjectOfType<ExhibitDisassemblyController>();
                if (disassembly == null || !disassembly.CanDisassemble(info.exhibitId))
                {
                    ExhibitWorldUI.Toast("该展品暂无实时拆解");
                    return;
                }
                string label = disassembly.GetEntryButtonLabel(info.exhibitId);
                disassembly.Begin(info);
                ExhibitWorldUI.Toast(string.IsNullOrEmpty(label) ? "结构拆解" : label);
            }
        }

        static string TrimToast(string msg)
        {
            msg = msg.Replace("\n", " ").Trim();
            return msg.Length > 30 ? msg.Substring(0, 30) + "…" : msg;
        }

        // ------------------------------------------------------------------ 世界空间轮盘 UI

        void EnsureBuilt()
        {
            if (built) return;
            if (view == null)
            {
                if (worldUI != null) view = worldUI.view;
                if (view == null) view = Camera.main;
                if (view == null && controller != null) view = controller.GetComponentInChildren<Camera>(true);
            }
            if (view == null) return;
            built = true;

            Shader shader = Resources.Load<Shader>("Shaders/ExhibitOverlayUI");
            if (shader == null) shader = Shader.Find("NB9/OverlayUI");
            if (shader != null)
            {
                overlayMat = new Material(shader);
                overlayMat.hideFlags = HideFlags.HideAndDontSave;
            }

            baseSprite = BuildRingSprite(false, out baseTex);
            highlightSprite = BuildRingSprite(true, out highlightTex);
            circleSprite = BuildCircleSprite(out circleTex);

            GameObject go = new GameObject("_VrRadialMenuUI", typeof(RectTransform));
            go.transform.SetParent(view.transform, false);
            root = go.GetComponent<RectTransform>();
            root.anchorMin = new Vector2(0.5f, 0.5f);
            root.anchorMax = new Vector2(0.5f, 0.5f);
            root.pivot = new Vector2(0.5f, 0.5f);
            root.sizeDelta = new Vector2(640f, 640f);
            root.localPosition = localOffset;
            root.localRotation = Quaternion.identity;
            root.localScale = Vector3.one * uiScale;
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = view;
            canvas.sortingOrder = 85;
            root.SetAsLastSibling();

            backPlate = AddImage(root, "BackPlate", 0f, 0f, 612f, 612f, circleSprite, new Color(0.028f, 0.038f, 0.048f, 0.88f));
            ringBase = AddImage(root, "RingBase", 0f, 0f, 570f, 570f, baseSprite, new Color(0.86f, 0.90f, 0.95f, 1f));
            highlight = AddImage(root, "RingHighlight", 0f, 0f, 570f, 570f, highlightSprite, RightColor);
            centerDisc = AddImage(root, "CenterDisc", 0f, 0f, 164f, 164f, circleSprite, new Color(0.035f, 0.045f, 0.055f, 0.97f));

            titleText = AddLabel(root, "Title", 0f, 286f, 520f, 44f, 26, TextNormal, TextAnchor.MiddleCenter, false);
            badgeText = AddLabel(root, "Badge", 0f, 24f, 140f, 34f, 22, RightColor, TextAnchor.MiddleCenter, false);
            selectedText = AddLabel(root, "Selected", 0f, -16f, 150f, 58f, 22, TextDim, TextAnchor.MiddleCenter, true);
            hintText = AddLabel(root, "Hint", 0f, -286f, 600f, 38f, 18, TextDim, TextAnchor.MiddleCenter, false);

            float radius = 198f;
            for (int i = 0; i < 8; i++)
            {
                float ang = i * 45f * Mathf.Deg2Rad;
                float x = Mathf.Sin(ang) * radius;
                float y = Mathf.Cos(ang) * radius;
                labels[i] = AddLabel(root, "Sector" + i, x, y, 150f, 70f, 23, TextNormal, TextAnchor.MiddleCenter, true);
            }

            go.SetActive(false);
            Nb9Log.V("[XR] 左右转盘轮盘世界空间 UI 已创建");
        }

        void UpdateVisuals()
        {
            if (!built || root == null) return;
            bool left = ActiveSide == 1;
            Color accent = left ? LeftColor : RightColor;
            string[] textArr = left ? LeftLabels : RightLabels;
            ringBase.color = left ? new Color(0.80f, 0.92f, 0.98f, 1f) : new Color(0.99f, 0.92f, 0.80f, 1f);
            highlight.color = accent;
            highlight.rectTransform.localEulerAngles = new Vector3(0f, 0f, -Mathf.Max(0, SelectedIndex) * 45f);
            titleText.text = left ? "左手 · 场景导航轮盘" : "右手 · 展品工具轮盘";
            titleText.color = accent;
            badgeText.text = left ? "导航" : "展品";
            badgeText.color = accent;
            if (HasSelection && SelectedIndex >= 0 && SelectedIndex < 8)
            {
                selectedText.text = textArr[SelectedIndex];
                selectedText.color = accent;
            }
            else
            {
                selectedText.text = "推动摇杆选择";
                selectedText.color = TextDim;
            }
            hintText.text = left
                ? "推左摇杆选择 · 松开" + VrKeyBindingProfile.LeftRadialShortLabel + "确认 · 扳机也可确认"
                : "推右摇杆选择 · 松开" + VrKeyBindingProfile.RightRadialShortLabel + "确认 · 扳机也可确认";
            for (int i = 0; i < 8; i++)
            {
                if (labels[i] == null) continue;
                labels[i].text = textArr[i];
                labels[i].color = (HasSelection && i == SelectedIndex) ? accent : TextNormal;
            }
        }

        RectTransform AddCenterRect(Transform parent, string name, float x, float y, float width, float height)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(width, height);
            rt.localRotation = Quaternion.identity;
            rt.localScale = Vector3.one;
            return rt;
        }

        Image AddImage(Transform parent, string name, float x, float y, float width, float height, Sprite sprite, Color color)
        {
            RectTransform rt = AddCenterRect(parent, name, x, y, width, height);
            Image img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.type = Image.Type.Simple;
            img.preserveAspect = true;
            img.color = color;
            img.raycastTarget = false;
            if (overlayMat != null) img.material = overlayMat;
            return img;
        }

        Text AddLabel(Transform parent, string name, float x, float y, float width, float height,
            int fontSize, Color color, TextAnchor alignment, bool bestFit)
        {
            RectTransform rt = AddCenterRect(parent, name, x, y, width, height);
            Text text = rt.gameObject.AddComponent<Text>();
            text.font = ExhibitStyle.Typeface;
            if (overlayMat != null) text.material = overlayMat;
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.supportRichText = false;
            text.raycastTarget = false;
            text.lineSpacing = 1.05f;
            if (bestFit)
            {
                text.resizeTextForBestFit = true;
                text.resizeTextMinSize = 14;
                text.resizeTextMaxSize = fontSize;
            }
            return text;
        }

        static Sprite BuildRingSprite(bool highlight, out Texture2D tex)
        {
            const int n = 256;
            tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            tex.name = highlight ? "VrRadialHighlight" : "VrRadialRing";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.hideFlags = HideFlags.HideAndDontSave;
            Color32[] px = new Color32[n * n];
            float c = (n - 1) * 0.5f;
            const float inner = 0.45f;
            const float outer = 0.98f;
            const float gapDeg = 2.2f;
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f - c) / (n * 0.5f);
                    float dy = (y + 0.5f - c) / (n * 0.5f);
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = 0f;
                    if (r > inner - 0.03f && r < outer + 0.02f)
                    {
                        float aaOuter = Mathf.Clamp01((outer - r) / 0.015f);
                        float aaInner = Mathf.Clamp01((r - inner) / 0.015f);
                        float ang = Mathf.Atan2(dx, dy) * Mathf.Rad2Deg;
                        if (ang < 0f) ang += 360f;
                        float pos = (ang + 22.5f) % 45f;
                        int sector = Mathf.FloorToInt(((ang + 22.5f) % 360f) / 45f);
                        float edge = Mathf.Min(pos - gapDeg, 45f - gapDeg - pos);
                        float aaGap = Mathf.Clamp01(edge / 1.1f);
                        a = Mathf.Min(aaOuter, Mathf.Min(aaInner, aaGap));
                        if (highlight)
                        {
                            if (sector != 0) a = 0f;
                            else a *= 0.90f;
                        }
                        else
                        {
                            float rim = Mathf.Max(
                                Mathf.Clamp01((r - (outer - 0.035f)) / 0.035f),
                                Mathf.Clamp01(((inner + 0.035f) - r) / 0.035f));
                            a *= (0.22f + 0.38f * rim);
                        }
                    }
                    byte alpha = (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f);
                    px[y * n + x] = new Color32(255, 255, 255, alpha);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        }

        static Sprite BuildCircleSprite(out Texture2D tex)
        {
            const int n = 128;
            tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            tex.name = "VrRadialCenter";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.hideFlags = HideFlags.HideAndDontSave;
            Color32[] px = new Color32[n * n];
            float c = (n - 1) * 0.5f;
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f - c) / (n * 0.5f);
                    float dy = (y + 0.5f - c) / (n * 0.5f);
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01((0.98f - r) / 0.05f);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
