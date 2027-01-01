using UnityEngine;
using NB9.AI;
using NB9.Exhibits;

namespace Museum.Preview
{
    /// <summary>
    /// R91 自动巡馆（玩家可用，不再只存在于测试桥）：
    /// - 入口：头显快捷功能面板（X 键）第 14 项「自动巡馆」，或调用 StartTour()；
    /// - 从入口门厅开始依次传送至 PanoramaHUD 的全部导览点（15 个静态点 + 6 个动态厅），每站停留 dwellSeconds 秒后自动前进；
    /// - 巡馆期间：B 退出、R3 下一站、L3 暂停/继续；阻断漫游移动、展品交互、场景菜单、轮盘与 AI 面板。
    /// </summary>
    public class MuseumAutoTour : MonoBehaviour
    {
        public static MuseumAutoTour Instance { get; private set; }
        public static bool IsRunning { get { return Instance != null && Instance.running; } }

        public float dwellSeconds = 8f;

        PanoramaHUD hud;
        FirstPersonController controller;
        PlayerInputRouter router;
        bool running;
        bool paused;
        int index;
        float timer;

        public bool Running { get { return running; } }
        public bool Paused { get { return paused; } }
        public int CurrentIndex { get { return index; } }
        public int Total { get { return hud != null ? hud.HotspotCount : 0; } }
        public float RemainingSeconds
        {
            get
            {
                if (!running || paused) return 0f;
                return Mathf.Max(0f, dwellSeconds - timer);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (FindObjectOfType<PanoramaHUD>() != null) EnsureInstance();
        }

        public static MuseumAutoTour EnsureInstance()
        {
            if (Instance != null) return Instance;
            GameObject player = GameObject.Find("_VR_Player");
            if (player == null)
            {
                PanoramaHUD found = FindObjectOfType<PanoramaHUD>();
                if (found != null) player = found.gameObject;
            }
            if (player == null) return null;
            MuseumAutoTour tour = player.GetComponent<MuseumAutoTour>();
            if (tour == null) tour = player.AddComponent<MuseumAutoTour>();
            return tour;
        }

        /// <summary>从第 startIndex 站开始自动巡馆（默认从入口门厅开始）。</summary>
        public static bool StartTour(int startIndex = 0)
        {
            MuseumAutoTour tour = EnsureInstance();
            return tour != null && tour.Begin(startIndex);
        }

        public static void StopTour()
        {
            if (Instance != null) Instance.StopInternal("已退出自动巡馆");
        }

        void Awake()
        {
            Instance = this;
            ResolveRefs();
        }

        void OnEnable()
        {
            Instance = this;
            ResolveRefs();
        }

        void OnDisable()
        {
            if (running)
            {
                running = false;
                paused = false;
            }
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void ResolveRefs()
        {
            if (hud == null) hud = GetComponent<PanoramaHUD>();
            if (hud == null) hud = FindObjectOfType<PanoramaHUD>();
            if (controller == null) controller = GetComponent<FirstPersonController>();
            if (controller == null) controller = FindObjectOfType<FirstPersonController>();
            if (router == null) router = GetComponent<PlayerInputRouter>();
            if (router == null) router = FindObjectOfType<PlayerInputRouter>();
        }

        public bool Begin(int startIndex)
        {
            ResolveRefs();
            if (hud == null)
            {
                ExhibitWorldUI.Toast("自动巡馆不可用：未找到导览点", 2.2f);
                return false;
            }
            RuntimeAiManager ai = RuntimeAiManager.Instance;
            if (ai != null && ai.IsPanelOpen) ai.ClosePanel();
            PanoramaHUD.Suppressed = false;
            hud.RefreshDynamicHotspots();
            int count = hud.HotspotCount;
            if (count <= 0)
            {
                ExhibitWorldUI.Toast("自动巡馆不可用：导览点为空", 2.2f);
                return false;
            }
            running = true;
            paused = false;
            timer = 0f;
            index = Mathf.Clamp(startIndex, 0, count - 1);
            GoTo(index);
            return true;
        }

        void GoTo(int next)
        {
            index = Mathf.Clamp(next, 0, Mathf.Max(0, hud.HotspotCount - 1));
            timer = 0f;
            paused = false;
            hud.TeleportTo(index);
            ShowStationToast();
        }

        void ShowStationToast()
        {
            string title = hud != null ? hud.HotspotTitle(index) : string.Empty;
            int total = hud != null ? hud.HotspotCount : 0;
            ExhibitWorldUI.Toast("自动巡馆 " + (index + 1) + "/" + total + " · " + title + " · R3 下一站 · L3 暂停 · B 退出", 4.5f);
        }

        public void Next()
        {
            if (!running || hud == null) return;
            if (index + 1 >= hud.HotspotCount)
            {
                Finish();
                return;
            }
            GoTo(index + 1);
        }

        public void TogglePause()
        {
            if (!running) return;
            paused = !paused;
            if (paused)
                ExhibitWorldUI.Toast("自动巡馆已暂停 · L3 继续 · R3 下一站 · B 退出", 3f);
            else
                ShowStationToast();
        }

        public void StopInternal(string message)
        {
            if (!running) return;
            running = false;
            paused = false;
            if (!string.IsNullOrEmpty(message)) ExhibitWorldUI.Toast(message, 2.2f);
        }

        void Finish()
        {
            int total = hud != null ? hud.HotspotCount : 0;
            running = false;
            paused = false;
            ExhibitWorldUI.Toast("自动巡馆完成 · 共巡游 " + total + " 站", 3.5f);
        }

        void Update()
        {
            if (!running) return;
            if (router == null) ResolveRefs();
            IPlayerInput input = router != null ? router.Active : null;
            if (input != null && router.mode == InputMode.XR)
            {
                if (input.BackDown)
                {
                    StopInternal("已退出自动巡馆");
                    return;
                }
                if (input.RightStickClickDown)
                {
                    Next();
                    return;
                }
                if (input.LeftStickClickDown)
                {
                    TogglePause();
                    return;
                }
            }
            else if (input != null)
            {
                // 桌面调试：Esc 退出，N 下一站，空格暂停/继续
                if (Input.GetKeyDown(KeyCode.Escape)) { StopInternal("已退出自动巡馆"); return; }
                if (Input.GetKeyDown(KeyCode.N)) { Next(); return; }
                if (Input.GetKeyDown(KeyCode.Space)) { TogglePause(); return; }
            }
            if (paused) return;
            timer += Time.unscaledDeltaTime;
            if (timer >= Mathf.Max(1.5f, dwellSeconds))
            {
                if (hud != null && index + 1 < hud.HotspotCount) GoTo(index + 1);
                else Finish();
            }
        }
    }
}
