using NB9.Exhibits;
using UnityEngine;

namespace Museum.Preview
{
    /// <summary>
    /// 头显端「暂停 / 场景导览菜单」控制器（桌面端底部场景条 / 数字键 1-9 传送的 VR 等价物）。
    ///
    /// 打开：漫游中按手柄菜单键 ≡。菜单打开期间冻结移动、展品拾取与门禁拾取，相当于「暂停 + 传送」。
    /// 菜单打开后：左摇杆上下选择（首尾循环，长按可连续滚动），扳机 / A·X 确认传送，
    /// B/Y 或菜单键关闭，L3 定位到离当前所在位置最近的导览点。
    /// 漫游中（无界面时）右手 B = 统一返回（无历史传送点时无动作）；回正方式为「B 双击」时才以双击 B 回正；
    /// 左手 Y 短按 = 直接回正（R62 默认，单击即可）。右摇杆按下 R3 = 返回上一传送点（旧版保留）。
    ///
    /// 菜单界面本体在 ExhibitWorldUI 的 SceneMenuCanvas 中绘制（世界空间，跟随视线）。
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public class VrSceneMenu : MonoBehaviour
    {
        public PlayerInputRouter router;
        public FirstPersonController controller;
        public PanoramaHUD hud;
        public ExhibitInfoPanel panel;
        public ExhibitInspectController inspect;
        public ExhibitDisassemblyController disassembly;
        public ExhibitInteractor interactor;
        public DoorInteractor doorInteractor;
        public ExhibitWorldUI worldUI;

        /// <summary>场景导览菜单是否打开。</summary>
        public static bool IsOpen { get; private set; }

        static int closedFrame = -1;

        /// <summary>菜单打开期间（以及确认传送关闭菜单的同一帧）、左右转盘轮盘打开或 AI 面板/自动移动期间阻断漫游 / 拾取 / 门禁输入。</summary>
        public static bool BlocksInteraction
        {
            get { return IsOpen || VrRadialMenu.IsOpen || VrUtilityPanel.IsOpen || MuseumAutoTour.IsRunning || Time.frameCount == closedFrame || NB9.AI.RuntimeAiManager.BlocksVrInteraction; }
        }

        /// <summary>
        /// R75：世界空间 UI（轮盘 / 快捷面板）关闭的当帧抑制交互输入，
        /// 避免用于“确认/关闭”的同一次扳机按下在同帧又被展品拾取读成“打开信息卡”（click-through）。
        /// </summary>
        public static void SuppressInteractionThisFrame()
        {
            closedFrame = Time.frameCount;
        }

        /// <summary>玩家自身移动只被导览菜单、转盘轮盘与 AI 自动寻路阻断；AI 对话面板打开时仍可用 WASD 走动。</summary>
        public static bool BlocksPlayerMovement
        {
            get
            {
                if (IsOpen || VrRadialMenu.IsOpen || VrUtilityPanel.IsOpen || MuseumAutoTour.IsRunning || Time.frameCount == closedFrame) return true;
                return NB9.AI.RuntimeAiManager.Instance != null && NB9.AI.RuntimeAiManager.Instance.IsAiMoving;
            }
        }

        public bool IsMenuOpen { get { return IsOpen; } }
        public int SelectedIndex { get { return selected; } }

        /// <summary>漫游无界面时双击回正的最大间隔（秒）；键位设置可切回单击回正。</summary>
        public float recenterDoubleTapSeconds = 0.35f;

        int selected;
        bool navHeld;
        float navTimer;
        float lastBackTapTime = -1f;
        bool savedFpc, savedInteractor, savedDoor;
        bool hasSaved;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            IsOpen = false;
            closedFrame = -1;
        }

        void Awake()
        {
            ResolveRefs();
            if (GetComponent<VrRadialMenu>() == null) gameObject.AddComponent<VrRadialMenu>();
            if (GetComponent<VrUtilityPanel>() == null) gameObject.AddComponent<VrUtilityPanel>();
            if (GetComponent<MuseumAutoTour>() == null) gameObject.AddComponent<MuseumAutoTour>();
        }

        void Start()
        {
            ResolveRefs();
        }

        void OnDisable()
        {
            if (IsOpen) Close(false);
        }

        void ResolveRefs()
        {
            if (router == null) router = GetComponent<PlayerInputRouter>();
            if (controller == null) controller = GetComponent<FirstPersonController>();
            if (hud == null) hud = GetComponent<PanoramaHUD>();
            if (panel == null) panel = FindObjectOfType<ExhibitInfoPanel>();
            if (inspect == null) inspect = FindObjectOfType<ExhibitInspectController>();
            if (disassembly == null) disassembly = FindObjectOfType<ExhibitDisassemblyController>();
            if (interactor == null) interactor = GetComponent<ExhibitInteractor>();
            if (doorInteractor == null) doorInteractor = GetComponent<DoorInteractor>();
            if (worldUI == null) worldUI = FindObjectOfType<ExhibitWorldUI>();
        }

        void Update()
        {
            if (!Application.isPlaying) return;
            // R69：动态厅目录同步后把动态厅追加到场景导览热点（每个 XR 帧调用，内部比对签名无变化即返回）
            if (hud != null) hud.RefreshDynamicHotspots();
            if (NB9.AI.RuntimeAiManager.BlocksVrInteraction)
            {
                if (IsOpen) Close(false);
                return;
            }
            if (MuseumAutoTour.IsRunning)
            {
                if (IsOpen) Close(false);
                return;
            }

            bool xr = router != null && router.mode == InputMode.XR;
            if (!xr)
            {
                if (IsOpen) Close(false);
                return;
            }
            // 快捷功能面板打开期间由 VrUtilityPanel 独占输入（功能面板里再开场景菜单会叠两层世界 UI）
            if (VrUtilityPanel.IsOpen)
            {
                if (IsOpen) Close(false);
                return;
            }
            if (inspect != null && inspect.IsInspecting)
            {
                if (IsOpen) Close(false);
                return;
            }
            // T12 实时拆解期间由 ExhibitDisassemblyController 处理 R3/A/B，这里不抢输入（避免 B 被当成视角回正）
            if (disassembly != null && disassembly.IsEngaged)
            {
                if (IsOpen) Close(false);
                return;
            }

            var input = router.Active;
            if (input == null) return;

            // 左右转盘轮盘打开期间由 VrRadialMenu 独占输入，这里不抢菜单/回正/返回
            if (VrRadialMenu.IsOpen) return;

            if (IsOpen)
            {
                // 菜单模态：B/Y、菜单键关闭；L3 定位到最近导览点；扳机 / A·X 确认传送
                lastBackTapTime = -1f;
                if (input.MenuDown || input.BackDown)
                {
                    Close(true);
                    return;
                }
                if (input.LeftStickClickDown)
                {
                    SetSelection(hud != null ? hud.NearestHotspotIndex() : 0);
                    navHeld = false;
                    navTimer = 0f;
                }
                Navigate(input.Move.y);
                if (input.InteractDown || input.JumpDown)
                {
                    ConfirmSelected();
                }
                return;
            }

            // 菜单关闭状态：信息卡打开时由 ExhibitInfoPanel 处理 B 键，这里不抢
            if (panel != null && panel.IsShown)
            {
                lastBackTapTime = -1f;
                return;
            }

            // 漫游中菜单键 ≡：打开「暂停 / 场景导览菜单」
            if (input.MenuDown)
            {
                lastBackTapTime = -1f;
                Open();
                return;
            }
            // 漫游中左手 Y 短按（R62 默认）：直接回正视角（单击即可，不再依赖双击）
            if (input.RecenterDown)
            {
                lastBackTapTime = -1f;
                RecenterAndToast();
                return;
            }
            // 漫游中右手 B（无界面时）：若回正方式设为「B 双击」则等待双击回正；否则 B 作为统一返回键
            // 返回上一传送点（不再负责回正），与 docs/vr-controller-layout.html R62 一致。
            if (input.BackDown)
            {
                if (VrKeyBindingProfile.RecenterUsesDoubleTapB)
                {
                    float now = Time.unscaledTime;
                    if (lastBackTapTime >= 0f && now - lastBackTapTime <= recenterDoubleTapSeconds)
                    {
                        lastBackTapTime = -1f;
                        RecenterAndToast();
                    }
                    else
                    {
                        lastBackTapTime = now;
                        if (worldUI != null) worldUI.ShowToast("再按一次 " + VrKeyBindingProfile.BackShortKeyLabel + " 视角回正");
                    }
                    return;
                }
                lastBackTapTime = -1f;
                if (hud != null)
                {
                    string target = hud.ReturnToPrevious();
                    if (!string.IsNullOrEmpty(target)) ExhibitWorldUI.Toast("已返回 · " + target);
                }
                return;
            }
            // 漫游中右摇杆按下 R3（旧版或保留）：返回上一传送点
            if (input.RightStickClickDown && hud != null)
            {
                string target = hud.ReturnToPrevious();
                if (!string.IsNullOrEmpty(target)) ExhibitWorldUI.Toast("已返回 · " + target);
            }
        }

        void RecenterAndToast()
        {
            if (controller != null) controller.RecenterView();
            if (worldUI != null) worldUI.ShowToast("视角已回正");
            Nb9Log.V("[XR] 重置视角 yaw=" + (controller != null ? controller.CurrentYaw.ToString("F1") : "-") +
                      " home=" + (controller != null ? controller.HomeYaw.ToString("F1") : "-"));
        }

        void Navigate(float y)
        {
            const float pressThreshold = 0.55f;
            const float releaseThreshold = 0.30f;
            if (Mathf.Abs(y) < releaseThreshold)
            {
                navHeld = false;
                navTimer = 0f;
                return;
            }
            if (!navHeld)
            {
                if (Mathf.Abs(y) >= pressThreshold)
                {
                    MoveSelectionBy(y > 0f ? -1 : 1);
                    navHeld = true;
                    navTimer = 0.35f;
                }
                return;
            }
            navTimer -= Time.unscaledDeltaTime;
            if (navTimer <= 0f)
            {
                MoveSelectionBy(y > 0f ? -1 : 1);
                navTimer = 0.16f;
            }
        }

        public void Open()
        {
            if (IsOpen || hud == null || hud.HotspotCount == 0) return;
            ResolveRefs();
            selected = hud.NearestHotspotIndex();
            IsOpen = true;
            navHeld = false;
            navTimer = 0f;

            // 冻结漫游、展品拾取与门禁拾取，并清掉残留高亮 / 提示
            hasSaved = true;
            if (controller != null)
            {
                savedFpc = controller.enabled;
                controller.enabled = false;
            }
            if (interactor != null)
            {
                savedInteractor = interactor.enabled;
                interactor.enabled = false;
            }
            if (doorInteractor != null)
            {
                savedDoor = doorInteractor.enabled;
                doorInteractor.enabled = false;
            }
            if (IsOpen && worldUI != null) worldUI.ShowMenu(selected);
            XrHaptics.Left(0.18f, 0.05f);
            Nb9Log.V("[XR] 打开暂停 / 场景导览菜单 selected=" + selected + "（" + hud.HotspotTitle(selected) + "）");
        }

        /// <summary>
        /// 关闭菜单并解除对漫游 / 拾取 / 门禁的冻结。
        /// restore 参数仅为兼容旧调用保留：无论从哪条路径关闭（确认传送、B 键、切回桌面模式、
        /// 组件被禁用 / 销毁），都必须恢复 saved* 记录的启用状态，否则切回桌面后角色会一直无法移动和交互。
        /// </summary>
        public void Close(bool restore = true)
        {
            if (!IsOpen) return;
            IsOpen = false;
            closedFrame = Time.frameCount;
            if (worldUI != null) worldUI.HideMenu();
            if (hasSaved)
            {
                if (controller != null) controller.enabled = savedFpc;
                if (interactor != null) interactor.enabled = savedInteractor;
                if (doorInteractor != null) doorInteractor.enabled = savedDoor;
            }
            hasSaved = false;
            Nb9Log.V("[XR] 关闭暂停 / 场景导览菜单");
        }

        public void MoveSelectionBy(int delta)
        {
            if (hud == null || hud.HotspotCount == 0) return;
            int n = hud.HotspotCount;
            int next = ((selected + delta) % n + n) % n;
            SetSelection(next);
        }

        public void SetSelection(int index)
        {
            if (hud == null || hud.HotspotCount == 0) return;
            int clamped = Mathf.Clamp(index, 0, hud.HotspotCount - 1);
            if (clamped == selected) return;
            selected = clamped;
            XrHaptics.Left(0.10f, 0.02f);
            if (worldUI != null) worldUI.SetMenuSelection(selected);
        }

        /// <summary>确认当前选中的导览点：关闭菜单并传送，给出 toast 反馈。</summary>
        public void ConfirmSelected()
        {
            if (hud == null || hud.HotspotCount == 0)
            {
                Close(true);
                return;
            }
            int idx = Mathf.Clamp(selected, 0, hud.HotspotCount - 1);
            string title = hud.HotspotTitle(idx);
            Close(true);
            XrHaptics.Both(0.32f, 0.06f);
            hud.TeleportTo(idx);
            if (worldUI != null) worldUI.ShowToast("已传送 · " + title);
            Nb9Log.V("[XR] 菜单传送 " + idx + "（" + title + "）");
        }
    }
}
