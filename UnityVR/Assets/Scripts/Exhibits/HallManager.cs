using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using NB9.AI;
using Museum.Preview;
using UnityEngine;
using UnityEngine.Networking;

namespace NB9.Exhibits
{
    /// <summary>
    /// 两展厅管理器（运行时自动挂到 _HallManager，不改场景文件）：
    ///   1) 启动即用内置展厅目录（离线可用）确定当前展厅与当前分组，并让 ExhibitManager 只加载该厅该组的展品；
    ///   2) 随后拉取后端 GET /halls 刷新目录（主题/故事线/外观/入口/分组/展品清单）；
    ///   3) 观众走进另一个展厅边界 → 自动切换：卸载旧厅展品、只加载新厅展品，应用主题装饰与故事线；
    ///   4) 第一展厅（hall_treasure，数字 2）：5 件镇馆之宝，无分组，支持语音导览 + 动画拆解；
    ///      第二展厅（hall_thematic，数字 8）：3 组 × 5 件主题轮展（青瓷 / 兽首 / 匠作），无拆解；
    ///   5) 分组切换（后端控制）：客户端定时轻量轮询 GET /halls/{hall_id}/group，后端 active_group 变化时
    ///      只切换该组 5 件展品 + 该组静态场景（色调、陈设、灯光、展板），不移动观众；
    ///      本地触发（AI 工具 switch_hall_group / 语音“下一组”“换到兽首组”）则先本地切换并 POST 同步到后端；
    ///   6) AI 工具 switch_hall 或语音/文字模糊指令 → 语义判断后切换展厅，并自动传送到目标展厅入口；
    ///   7) 切换时关闭检视/信息面板、停止 AI 移动，切换到目标厅后 Toast + 语音播报该厅/该组介绍。
    /// </summary>
    public class HallManager : MonoBehaviour
    {
        [Header("后端接口")]
        public string baseUrl = Nb9Backend.BaseUrl;
        public string hallsPath = "/halls";
        public float requestTimeoutSeconds = 8f;

        [Header("行为")]
        public bool loadOnStart = true;
        [Tooltip("观众步行进入另一个展厅边界时自动切换并加载该厅展品")]
        public bool autoSwitchOnWalk = true;
        [Tooltip("检测观众所在展厅的间隔（秒）")]
        public float walkDetectInterval = 0.3f;
        [Tooltip("切换后等待新展厅展品首批加载完成的最长时间（秒）")]
        public float switchWaitSeconds = 25f;

        [Header("分组（第二展厅 · 后端控制）")]
        [Tooltip("轮询后端当前展出分组（GET /halls/{hall_id}/group），后端切换后客户端同步更换展品与场景")]
        public bool pollGroupFromBackend = true;
        [Tooltip("分组轮询间隔（秒）")]
        public float groupPollInterval = 1.5f;

        public const string HallManagerObjectName = "_HallManager";
        /// <summary>场景里静态展厅的根节点名（其下 Hall_&lt;id&gt; 挂 HallStaticMarker，第二展厅的 Group_&lt;gid&gt; 也挂 HallStaticMarker 并带 groupId）。</summary>
        public const string HallStaticRootName = "_Halls";

        public static HallManager Instance { get; private set; }

        public List<HallDto> Halls { get; private set; } = new List<HallDto>();
        public HallDto Current { get; private set; }
        public int CurrentIndex { get; private set; } = -1;
        /// <summary>当前展厅当前展出的分组（第二展厅）；第一展厅或旧版后端下为 null。</summary>
        public HallGroupDto CurrentGroup { get; private set; }
        public bool IsSwitching { get; private set; }
        public bool IsReady { get { return Halls != null && Halls.Count > 0; } }
        public int HallCount { get { return Halls != null ? Halls.Count : 0; } }
        /// <summary>目录来源：builtin（内置离线）/ network（后端 GET /halls）。</summary>
        public string CatalogSource { get; private set; } = "builtin";
        /// <summary>展厅外观是否来自场景里的静态资源（_Halls）；false 表示场景未固化，运行时临时生成。</summary>
        public bool UsesStaticSceneHalls { get; private set; }
        public string Status { get; private set; } = "未初始化";

        public string CurrentGroupId { get { return CurrentGroup != null ? CurrentGroup.id : null; } }
        public bool CurrentHasGroups { get { return Current != null && Current.HasGroups(); } }

        /// <summary>展厅切换完成（previous, current）。</summary>
        public event Action<HallDto, HallDto> OnHallChanged;
        /// <summary>同一展厅内分组切换完成（hall, previousGroup, currentGroup）。</summary>
        public event Action<HallDto, HallGroupDto, HallGroupDto> OnGroupChanged;

        Transform _stageRoot;
        Transform _staticRoot;
        readonly Dictionary<string, GameObject> _staticHalls = new Dictionary<string, GameObject>();
        bool _staticResolved;
        bool _staticTextStyled;
        float _nextWalkCheck;
        bool _initialized;
        // 多轮澄清上下文：上一轮“澄清/推荐候选”给出的候选厅，用户在 3 分钟内回“第二个/就第二展厅吧”可直接选中
        readonly List<HallDto> _pendingHalls = new List<HallDto>();
        float _pendingUntil;
        const float PendingChoiceSeconds = 180f;

        // 分组同步状态
        float _nextGroupPoll;
        int _groupRevision;
        bool _groupSyncing;
        int _switchEpoch;

        void Awake()
        {
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_stageRoot != null) Destroy(_stageRoot.gameObject);
        }

        void Start()
        {
            if (loadOnStart) Initialize();
        }

        /// <summary>与 ExhibitManager 相同的自动创建机制（若 ExhibitManager 已提前创建则不会重复）。</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBootstrap()
        {
            UnityEngine.SceneManagement.Scene scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.name != "SampleScene") return;
            if (FindObjectOfType<HallManager>() != null) return;
            GameObject go = new GameObject(HallManagerObjectName);
            HallManager hm = go.AddComponent<HallManager>();
            hm.baseUrl = Nb9Backend.BaseUrl;
            hm.loadOnStart = true;
            Nb9Log.V("[Hall] 自动创建 " + HallManagerObjectName + "（场景 " + scene.name + "）");
        }

        // ------------------------------------------------------------------ 初始化
        public void Initialize()
        {
            if (_initialized) return;
            _initialized = true;
            HallCatalogResponse builtin = HallCatalog.Builtin();
            ApplyCatalog(builtin.halls, true);
            HallDto start = ResolveStartHall(builtin.default_hall);
            if (start != null)
            {
                Current = start;
                CurrentIndex = IndexOf(start.id);
                HallGroupDto group = ResolveActiveGroup(start, null);
                SetCurrentGroup(start, group);
                ApplyExhibits(start, group);
                BuildStage(start, group);
                ApplyEnvironment(start, group);
                Status = "已在「" + start.name + "」" + GroupSuffix(group) + "（内置目录）";
                Nb9Log.V("[Hall] 初始化：默认展厅=" + start.name + "（" + start.id + "）分组=" + (group != null ? group.id : "-") +
                          " 展品=" + (group != null ? group.ExhibitCount() : start.ExhibitCount()) + " 来源=builtin");
            }
            StartCoroutine(FetchCatalogRoutine());
        }

        static string GroupSuffix(HallGroupDto group)
        {
            return group != null ? " · " + group.name : string.Empty;
        }

        IEnumerator FetchCatalogRoutine()
        {
            string url = (baseUrl ?? string.Empty).TrimEnd('/') + hallsPath;
            string json = null;
            using (UnityWebRequest req = UnityWebRequest.Get(url))
            {
                req.timeout = Mathf.Max(3, Mathf.RoundToInt(requestTimeoutSeconds));
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success && req.responseCode == 200) json = req.downloadHandler.text;
                else Debug.LogWarning("[Hall] 拉取展厅目录失败（" + req.error + "，HTTP " + req.responseCode + "），继续使用内置目录");
            }
            if (string.IsNullOrEmpty(json)) { Status = "离线：使用内置展厅目录"; yield break; }

            HallCatalogResponse resp = null;
            try { resp = JsonUtility.FromJson<HallCatalogResponse>(json); }
            catch (Exception ex) { Debug.LogWarning("[Hall] 展厅目录 JSON 解析失败：" + ex.Message); }
            if (resp == null || resp.halls == null || resp.halls.Count == 0)
            {
                Debug.LogWarning("[Hall] 展厅目录为空，继续使用内置目录");
                yield break;
            }

            // 拉取期间用户/轮询已经发起了新的切换 → 本次结果只刷新目录，不覆盖正在进行的切换
            int epochBefore = _switchEpoch;
            bool busyBefore = IsSwitching;
            string prevId = Current != null ? Current.id : null;
            string prevGroupId = CurrentGroup != null ? CurrentGroup.id : null;
            string prevSignature = Current != null ? ExhibitSignature(Current, CurrentGroup) : string.Empty;

            ApplyCatalog(resp.halls, false);
            CatalogSource = "network";
            _groupRevision = resp.hall_group_revision;
            if (string.IsNullOrEmpty(resp.default_hall)) resp.default_hall = resp.halls[0].id;
            Nb9Log.V("[Hall] 展厅目录已刷新：version=" + resp.version + " 共 " + resp.halls.Count + " 厅 来源=network 分组版本=" + resp.hall_group_revision);

            if (busyBefore || IsSwitching || epochBefore != _switchEpoch)
            {
                Status = "展厅目录已更新";
                yield break;
            }

            HallDto next = FindById(prevId);
            bool hallChanged = next == null;
            if (next == null) next = ResolveStartHall(resp.default_hall);
            if (next == null) yield break;

            Current = next;
            CurrentIndex = IndexOf(next.id);
            // 目录里的 active_group 由后端持久化状态决定；本地 POST 同步在途时保留本地分组，避免被旧值覆盖
            string preferGroup = (!hallChanged && _groupSyncing) ? prevGroupId : null;
            HallGroupDto group = ResolveActiveGroup(next, preferGroup);
            bool groupChanged = (group != null ? group.id : null) != prevGroupId;
            bool exhibitsChanged = hallChanged || groupChanged || ExhibitSignature(next, group) != prevSignature;
            SetCurrentGroup(next, group);
            if (exhibitsChanged)
            {
                Nb9Log.V("[Hall] 目录刷新后展品清单变化 → 重新应用「" + next.name + "」" + GroupSuffix(group));
                ApplyExhibits(next, group);
            }
            BuildStage(next, group);
            ApplyEnvironment(next, group);
            Status = "已在「" + next.name + "」" + GroupSuffix(group);
        }

        void ApplyCatalog(List<HallDto> halls, bool fromBuiltin)
        {
            if (halls == null || halls.Count == 0) return;
            Halls = new List<HallDto>(halls);
            HallCatalog.SetActive(Halls);
            if (fromBuiltin) CatalogSource = "builtin";
        }

        static string ExhibitSignature(HallDto hall, HallGroupDto group)
        {
            if (hall == null) return string.Empty;
            if (group != null && group.exhibit_ids != null) return hall.id + ":" + group.id + ":" + string.Join(",", group.exhibit_ids);
            if (hall.exhibit_ids == null) return hall.id + ":";
            return hall.id + ":" + string.Join(",", hall.exhibit_ids);
        }

        HallDto ResolveStartHall(string defaultHallId)
        {
            Vector3 p = PlayerPosition();
            HallDto inside = FindHallAt(p.x, p.z);
            if (inside != null) return inside;
            HallDto def = FindById(defaultHallId);
            if (def != null) return def;
            return IsReady ? Halls[0] : null;
        }

        /// <summary>某展厅应使用的分组：优先指定组，其次 hall.active_group，再回退默认组；无分组返回 null。</summary>
        HallGroupDto ResolveActiveGroup(HallDto hall, string preferredGroupId)
        {
            if (hall == null || !hall.HasGroups()) return null;
            HallGroupDto g = hall.FindGroup(preferredGroupId);
            if (g == null) g = hall.FindGroup(hall.active_group);
            if (g == null) g = hall.DefaultGroup();
            if (g == null) g = hall.GroupAt(0);
            return g;
        }

        void SetCurrentGroup(HallDto hall, HallGroupDto group)
        {
            CurrentGroup = group;
            if (hall != null && hall.HasGroups()) hall.active_group = group != null ? group.id : null;
        }

        public HallDto FindById(string hallId)
        {
            return HallCatalog.Find(Halls, hallId);
        }

        public bool TryGetHall(string hallId, out HallDto hall)
        {
            hall = FindById(hallId);
            return hall != null;
        }

        /// <summary>按绑定数字热点（1-9）查找展厅；没有绑定返回 null。</summary>
        public HallDto FindBySceneNumber(int sceneNumber)
        {
            return HallCatalog.FindBySceneNumber(Halls, sceneNumber);
        }

        int IndexOf(string hallId)
        {
            if (Halls == null || string.IsNullOrEmpty(hallId)) return -1;
            for (int i = 0; i < Halls.Count; i++)
            {
                if (Halls[i] != null && Halls[i].id == hallId) return i;
            }
            return -1;
        }

        /// <summary>坐标落在哪个展厅边界内（多厅重叠时取中心最近的）。</summary>
        public HallDto FindHallAt(float x, float z)
        {
            if (Halls == null) return null;
            HallDto best = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < Halls.Count; i++)
            {
                HallDto h = Halls[i];
                if (h == null || h.bounds == null || !h.bounds.Contains(x, z)) continue;
                Vector3 c = h.bounds.Center();
                float dx = x - c.x, dz = z - c.z;
                float d = dx * dx + dz * dz;
                if (d < bestDist) { bestDist = d; best = h; }
            }
            return best;
        }

        Vector3 PlayerPosition()
        {
            FirstPersonController controller = FindController();
            if (controller != null) return controller.transform.position;
            GameObject player = GameObject.Find("_VR_Player");
            if (player != null) return player.transform.position;
            return Vector3.zero;
        }

        static FirstPersonController FindController()
        {
            if (RuntimeAiManager.Instance != null && RuntimeAiManager.Instance.Controller != null) return RuntimeAiManager.Instance.Controller;
            return FindObjectOfType<FirstPersonController>();
        }

        // ------------------------------------------------------------------ 每帧：分组轮询 + 步行探测
        void Update()
        {
            if (!IsReady) return;

            // 分组轮询：当前展厅有分组时，轻量 GET 后端当前展出组（后端控制分组切换）
            if (pollGroupFromBackend && !IsSwitching && Current != null && Current.HasGroups() && Time.unscaledTime >= _nextGroupPoll)
            {
                _nextGroupPoll = Time.unscaledTime + Mathf.Max(0.5f, groupPollInterval);
                StartCoroutine(PollGroupRoutine(Current.id));
            }

            if (IsSwitching || !autoSwitchOnWalk) return;
            if (Time.unscaledTime < _nextWalkCheck) return;
            _nextWalkCheck = Time.unscaledTime + Mathf.Max(0.1f, walkDetectInterval);
            if (Current == null) return;
            Vector3 p = PlayerPosition();
            HallDto inside = FindHallAt(p.x, p.z);
            if (inside == null || inside.id == Current.id) return;
            string intro = string.IsNullOrEmpty(inside.intro) ? inside.theme : inside.intro;
            Nb9Log.V("[Hall] 观众走进「" + inside.name + "」边界 → 自动切换并按需加载");
            StartCoroutine(SwitchRoutine(inside, null, false, true, "进入「" + inside.name + "」：" + intro, "walk", false));
        }

        // ------------------------------------------------------------------ 切换展厅（AI 工具 / 模糊指令 / 数字热点）
        /// <summary>
        /// 切换到指定展厅：卸载旧厅展品、只加载目标厅（当前分组）展品、应用主题装饰与故事线，teleport=true 时把玩家定位到该厅入口。
        /// 返回 false 时 errorCode 为 HALL_UNAVAILABLE / HALL_NOT_FOUND / HALL_SWITCH_BUSY。
        /// </summary>
        public bool SwitchHall(string hallId, bool teleport, out HallDto hall, out string errorCode, out string errorMessage)
        {
            hall = null; errorCode = null; errorMessage = null;
            if (!IsReady) { errorCode = "HALL_UNAVAILABLE"; errorMessage = "展厅目录尚未就绪"; return false; }
            HallDto target = FindById(hallId);
            if (target == null) { errorCode = "HALL_NOT_FOUND"; errorMessage = "展厅不在目录中：" + hallId; return false; }
            if (IsSwitching) { errorCode = "HALL_SWITCH_BUSY"; errorMessage = "正在切换展厅，请稍候"; return false; }
            hall = target;
            HallGroupDto group = ResolveActiveGroup(target, null);
            string reply = "好的，带您去「" + target.name + "」" + (group != null ? "（当前展出「" + group.name + "」组）" : "") + "：" +
                           (string.IsNullOrEmpty(target.intro) ? target.theme : target.intro);
            StartCoroutine(SwitchRoutine(target, group != null ? group.id : null, teleport, true, reply, "tool", false));
            return true;
        }

        // ------------------------------------------------------------------ 切换分组（第二展厅）
        /// <summary>
        /// 切换某展厅的展品组：group_id 指定分组，或 action = next / prev 顺序切换；hallId 为空时取当前展厅。
        /// 只更换该组 5 件展品与该组静态场景（色调/陈设/灯光/展板），不移动观众位置（跨展厅时自动传送到目标厅入口）；
        /// 同时 POST /halls/{hall_id}/group 把选择同步到后端（离线时仅本地生效）。
        /// 返回 false 时 errorCode 为 HALL_UNAVAILABLE / HALL_NOT_FOUND / HALL_NO_GROUPS / GROUP_NOT_FOUND / HALL_SWITCH_BUSY。
        /// </summary>
        public bool SwitchGroup(string hallId, string groupId, string action, bool teleport, out HallDto hall, out HallGroupDto group, out string errorCode, out string errorMessage)
        {
            hall = null; group = null; errorCode = null; errorMessage = null;
            if (!IsReady) { errorCode = "HALL_UNAVAILABLE"; errorMessage = "展厅目录尚未就绪"; return false; }
            HallDto target = string.IsNullOrEmpty(hallId) ? Current : FindById(hallId);
            if (target == null) { errorCode = "HALL_NOT_FOUND"; errorMessage = "展厅不在目录中：" + hallId; return false; }
            hall = target;
            if (!target.HasGroups()) { errorCode = "HALL_NO_GROUPS"; errorMessage = "「" + target.name + "」没有分组"; return false; }

            HallGroupDto g = null;
            if (!string.IsNullOrEmpty(groupId))
            {
                g = target.FindGroup(groupId);
                if (g == null) { errorCode = "GROUP_NOT_FOUND"; errorMessage = "分组不在「" + target.name + "」中：" + groupId; return false; }
            }
            else if (action == "next" || action == "prev")
            {
                HallGroupDto baseline = (target == Current && CurrentGroup != null) ? CurrentGroup : ResolveActiveGroup(target, null);
                g = target.NeighborGroup(baseline != null ? baseline.id : null, action == "next" ? 1 : -1);
                if (g == null) { errorCode = "GROUP_NOT_FOUND"; errorMessage = "未找到相邻分组"; return false; }
            }
            else
            {
                errorCode = "GROUP_NOT_FOUND"; errorMessage = "缺少 group_id 或 action（next / prev）";
                return false;
            }
            if (IsSwitching) { errorCode = "HALL_SWITCH_BUSY"; errorMessage = "正在切换展厅，请稍候"; return false; }

            group = g;
            bool crossHall = Current == null || Current.id != target.id;
            string reply = GroupReply(target, g);
            StartCoroutine(SwitchRoutine(target, g.id, teleport || crossHall, true, reply, "group", true));
            return true;
        }

        /// <summary>分组切换的语音/文字播报稿。</summary>
        public static string GroupReply(HallDto hall, HallGroupDto group)
        {
            if (hall == null || group == null) return string.Empty;
            int idx = hall.IndexOfGroup(group.id);
            string lead = idx >= 0 ? "已切换到第 " + (idx + 1) + " 组「" + group.name + "」" : "已切换到「" + group.name + "」";
            string intro = !string.IsNullOrEmpty(group.intro) ? group.intro : group.theme;
            return lead + "：" + intro;
        }

        // ------------------------------------------------------------------ 统一切换协程（展厅 / 分组）
        IEnumerator SwitchRoutine(HallDto target, string preferredGroupId, bool teleport, bool announce, string reply, string source, bool syncBackend)
        {
            if (target == null) yield break;
            IsSwitching = true;
            _switchEpoch++;
            ClearPendingChoices();

            HallDto previous = Current;
            HallGroupDto previousGroup = CurrentGroup;
            string prevHallId = previous != null ? previous.id : null;
            string prevGroupId = previousGroup != null ? previousGroup.id : null;
            bool hallChanged = prevHallId != target.id;
            PrepareForSwitch();

            Current = target;
            CurrentIndex = IndexOf(target.id);
            HallGroupDto group = ResolveActiveGroup(target, preferredGroupId);
            bool groupChanged = (group != null ? group.id : null) != prevGroupId;
            bool contentChanged = hallChanged || groupChanged;
            SetCurrentGroup(target, group);

            // 展厅或分组真正变化时才重新拉取/加载展品（避免重复点击同一展厅造成无谓重载卡顿）
            if (contentChanged) ApplyExhibits(target, group);
            BuildStage(target, group);
            bool teleported = teleport && TeleportToEntry(target);
            ApplyEnvironment(target, group);

            string where = "「" + target.name + "」" + (group != null ? " · " + group.name : "");
            Status = "正在进入" + where + "…";
            ExhibitWorldUI.Toast(target.name + (group != null ? " · " + group.name : " · " + target.theme), 2.6f);

            if (announce && !string.IsNullOrEmpty(reply))
            {
                bool addUi = source == "walk" || source == "intent" || source == "backend";
                PresentReply(reply, true, addUi);
            }
            if (hallChanged)
            {
                try { if (OnHallChanged != null) OnHallChanged(previous, target); }
                catch (Exception ex) { Debug.LogWarning("[Hall] OnHallChanged 回调异常：" + ex.Message); }
            }
            else if (groupChanged)
            {
                try { if (OnGroupChanged != null) OnGroupChanged(target, previousGroup, group); }
                catch (Exception ex) { Debug.LogWarning("[Hall] OnGroupChanged 回调异常：" + ex.Message); }
            }

            // 本地触发（工具 / 语义指令）：把分组选择同步到后端（后端持久化 active_group，供其他端与轮询读取）
            if (syncBackend && target.HasGroups() && group != null)
            {
                StartCoroutine(PostGroupRoutine(target.id, group.id));
            }

            Nb9Log.V("[Hall] 切换 " + (prevHallId ?? "(none)") + "/" + (prevGroupId ?? "-") + " → " + target.id + "/" +
                      (group != null ? group.id : "-") + " 展品=" + (group != null ? group.ExhibitCount() : target.ExhibitCount()) +
                      " 内容变化=" + contentChanged + " teleport=" + teleported + " source=" + source);

            ExhibitManager em = ExhibitManager.Instance != null ? ExhibitManager.Instance : FindObjectOfType<ExhibitManager>();
            float t0 = Time.realtimeSinceStartup;
            float limit = Mathf.Max(3f, switchWaitSeconds);
            // 等新展厅/新分组首批展品加载完成（ExhibitManager 会先结束旧的一轮加载再按新过滤重新加载）
            yield return null;
            while (contentChanged && em != null && em.IsRunning && Time.realtimeSinceStartup - t0 < limit) yield return null;
            yield return null;

            ApplyEnvironment(target, group);
            Status = "已在" + where;
            IsSwitching = false;
            _nextWalkCheck = Time.unscaledTime + 0.4f;
            _nextGroupPoll = Time.unscaledTime + Mathf.Max(0.8f, groupPollInterval);
            Nb9Log.V("[Hall] 已进入" + where + " 展品加载=" + (em != null ? em.LoadedCount + "/" + em.TotalCount : "n/a") +
                      " 耗时=" + (Time.realtimeSinceStartup - t0).ToString("F1") + "s");
        }

        void PrepareForSwitch()
        {
            try
            {
                RuntimeAiManager ai = RuntimeAiManager.Instance != null ? RuntimeAiManager.Instance : FindObjectOfType<RuntimeAiManager>();
                if (ai != null && ai.IsAiMoving) ai.StopAiMove("switch_hall");
                ExhibitInfoPanel panel = FindObjectOfType<ExhibitInfoPanel>();
                if (panel != null && panel.IsShown) panel.Hide(false);
                ExhibitInspectController inspect = FindObjectOfType<ExhibitInspectController>();
                if (inspect != null && inspect.IsInspecting) inspect.End();
                ExhibitDisassemblyController dis = FindObjectOfType<ExhibitDisassemblyController>();
                if (dis != null && dis.IsEngaged) dis.End();
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[Hall] 切换前收尾异常（不影响切换）：" + ex.Message);
            }
        }

        // ------------------------------------------------------------------ 分组与后端同步（轮询 / 上报）
        string GroupEndpoint(string hallId)
        {
            string root = (baseUrl ?? string.Empty).TrimEnd('/') + hallsPath.TrimEnd('/') + "/" + UnityWebRequest.EscapeURL(hallId ?? string.Empty);
            return root + "/group";
        }

        /// <summary>轻量轮询后端当前展出分组：revision / active_group 变化时同步切换展品与场景（后端控制）。</summary>
        IEnumerator PollGroupRoutine(string hallId)
        {
            if (string.IsNullOrEmpty(hallId)) yield break;
            int epochBefore = _switchEpoch;
            if (_groupSyncing) yield break;
            string url = GroupEndpoint(hallId);
            string json = null;
            using (UnityWebRequest req = UnityWebRequest.Get(url))
            {
                req.timeout = Mathf.Max(1, Mathf.RoundToInt(Mathf.Min(requestTimeoutSeconds, 2.5f)));
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success && req.responseCode == 200) json = req.downloadHandler.text;
                else
                {
                    // 后端不可达：放慢重试，不刷日志
                    _nextGroupPoll = Time.unscaledTime + Mathf.Max(groupPollInterval * 4f, 6f);
                    yield break;
                }
            }
            HallGroupStateResponse resp = null;
            try { resp = JsonUtility.FromJson<HallGroupStateResponse>(json); }
            catch (Exception ex) { Debug.LogWarning("[Hall] 分组状态 JSON 解析失败：" + ex.Message); }
            if (resp == null || string.IsNullOrEmpty(resp.active_group)) yield break;
            _groupRevision = resp.revision;
            if (IsSwitching || epochBefore != _switchEpoch || Current == null || Current.id != hallId) yield break;
            if (resp.active_group == CurrentGroupId) yield break;
            HallGroupDto g = Current.FindGroup(resp.active_group);
            if (g == null)
            {
                Debug.LogWarning("[Hall] 后端分组不在目录中：" + resp.active_group + "（" + hallId + "）");
                yield break;
            }
            string reply = "后端已切换分组 · " + GroupReply(Current, g);
            Nb9Log.V("[Hall] 轮询到后端分组变化 " + (CurrentGroupId ?? "-") + " → " + g.id + "（revision=" + resp.revision + "）");
            StartCoroutine(SwitchRoutine(Current, g.id, false, true, reply, "backend", false));
        }

        /// <summary>把本地分组切换上报后端（POST /halls/{hall_id}/group），成功后记录 revision；失败仅本地生效。</summary>
        IEnumerator PostGroupRoutine(string hallId, string groupId)
        {
            if (string.IsNullOrEmpty(hallId) || string.IsNullOrEmpty(groupId)) yield break;
            _groupSyncing = true;
            int epochBefore = _switchEpoch;
            string url = GroupEndpoint(hallId);
            byte[] body = Encoding.UTF8.GetBytes("{\"group_id\":\"" + groupId + "\"}");
            string json = null;
            long code = 0;
            string failure = null;
            using (UnityWebRequest req = new UnityWebRequest(url, "POST"))
            {
                req.uploadHandler = new UploadHandlerRaw(body);
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                req.timeout = Mathf.Max(2, Mathf.RoundToInt(Mathf.Min(requestTimeoutSeconds, 4f)));
                yield return req.SendWebRequest();
                code = req.responseCode;
                if (req.result == UnityWebRequest.Result.Success && req.responseCode == 200) json = req.downloadHandler.text;
                else failure = "HTTP " + req.responseCode + " " + req.error;
            }
            _groupSyncing = false;
            if (string.IsNullOrEmpty(json))
            {
                Debug.LogWarning("[Hall] 分组同步到后端失败（已本地切换）：" + failure);
                if (Current != null && Current.id == hallId && CurrentGroupId == groupId)
                    ExhibitWorldUI.Toast("后端分组同步失败（已本地切换）", 2.2f);
                yield break;
            }
            HallGroupStateResponse resp = null;
            try { resp = JsonUtility.FromJson<HallGroupStateResponse>(json); } catch { }
            if (resp != null)
            {
                _groupRevision = resp.revision;
                Nb9Log.V("[Hall] 分组已同步到后端：" + hallId + " → " + resp.active_group + "（revision=" + resp.revision + " changed=" + resp.changed + "）");
            }
            // 若 POST 在途期间本地又切换了别的分组，让下一次轮询把后端最新值拉回来
            if (epochBefore != _switchEpoch) _nextGroupPoll = 0f;
        }

        // ------------------------------------------------------------------ 展品 / 场景 / 环境应用
        void ApplyExhibits(HallDto hall, HallGroupDto group)
        {
            ExhibitManager em = ExhibitManager.Instance != null ? ExhibitManager.Instance : FindObjectOfType<ExhibitManager>();
            if (em == null || hall == null) return;
            string[] ids = (group != null && group.exhibit_ids != null && group.exhibit_ids.Length > 0) ? group.exhibit_ids : hall.exhibit_ids;
            string filterId = group != null ? hall.id + "/" + group.id : hall.id;
            em.SetHallFilter(filterId, ids, true);
        }

        void BuildStage(HallDto hall, HallGroupDto group)
        {
            if (hall == null) return;
            // 优先使用场景里预先生成并保存的静态展厅（_Halls）：只切换激活状态，运行时不再创建装饰
            Transform staticRoot = ResolveStaticRoot();
            if (staticRoot != null && ActivateStaticHall(staticRoot, hall.id, group))
            {
                UsesStaticSceneHalls = true;
                if (_stageRoot != null) { Destroy(_stageRoot.gameObject); _stageRoot = null; }
                Nb9Log.V("[Hall] 静态展厅已切换：" + hall.name + "（" + hall.id + (group != null ? " / " + group.id : "") + "）");
                return;
            }

            // 兼容回退：场景尚未固化该展厅时，才在运行时临时生成外观
            UsesStaticSceneHalls = false;
            if (staticRoot != null)
            {
                foreach (KeyValuePair<string, GameObject> kv in _staticHalls)
                {
                    if (kv.Value != null && kv.Value.activeSelf) kv.Value.SetActive(false);
                }
            }
            if (_stageRoot != null) { Destroy(_stageRoot.gameObject); _stageRoot = null; }
            try
            {
                _stageRoot = HallSignage.Build(transform, hall, Mathf.Max(0, CurrentIndex), Mathf.Max(1, HallCount));
                if (_stageRoot != null && group != null) HallSignage.SetActiveGroup(_stageRoot, group.id);
            }
            catch (Exception ex) { Debug.LogWarning("[Hall] 生成展厅外观失败（不影响展品）：" + ex.Message); }
        }

        /// <summary>在场景根节点里查找静态展厅根 _Halls（含未激活子节点），按 HallStaticMarker.hallId 建立映射。</summary>
        Transform ResolveStaticRoot()
        {
            if (_staticResolved) return _staticRoot;
            _staticResolved = true;
            _staticRoot = null;
            _staticHalls.Clear();
            UnityEngine.SceneManagement.Scene scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (!scene.IsValid()) return null;
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i] != null && roots[i].name == HallStaticRootName) { _staticRoot = roots[i].transform; break; }
            }
            if (_staticRoot == null) return null;

            HallStaticMarker[] markers = _staticRoot.GetComponentsInChildren<HallStaticMarker>(true);
            for (int i = 0; i < markers.Length; i++)
            {
                HallStaticMarker m = markers[i];
                if (m == null || string.IsNullOrEmpty(m.hallId) || m.gameObject == _staticRoot.gameObject) continue;
                // 只登记展厅根节点（分组节点带 groupId，由 HallSignage.SetActiveGroup 处理）
                if (!string.IsNullOrEmpty(m.groupId)) continue;
                if (!_staticHalls.ContainsKey(m.hallId)) _staticHalls[m.hallId] = m.gameObject;
            }
            if (_staticHalls.Count == 0)
            {
                // 兜底：按 Hall_<id> 命名识别
                for (int i = 0; i < _staticRoot.childCount; i++)
                {
                    Transform c = _staticRoot.GetChild(i);
                    if (c != null && c.name.StartsWith("Hall_"))
                    {
                        string id = c.name.Substring(5);
                        if (!string.IsNullOrEmpty(id) && !_staticHalls.ContainsKey(id)) _staticHalls[id] = c.gameObject;
                    }
                }
            }
            Nb9Log.V("[Hall] 检测到场景静态展厅根 " + HallStaticRootName + "，共 " + _staticHalls.Count + " 个展厅");
            return _staticRoot;
        }

        bool ActivateStaticHall(Transform staticRoot, string hallId, HallGroupDto group)
        {
            if (staticRoot == null || string.IsNullOrEmpty(hallId)) return false;
            GameObject target;
            if (!_staticHalls.TryGetValue(hallId, out target) || target == null) return false;
            foreach (KeyValuePair<string, GameObject> kv in _staticHalls)
            {
                if (kv.Value == null) continue;
                bool on = kv.Key == hallId;
                if (kv.Value.activeSelf != on) kv.Value.SetActive(on);
            }
            // 第二展厅：只激活当前分组的 Group_<gid> 子节点（场景陈设随分组同步更换）
            if (group != null) HallSignage.SetActiveGroup(target.transform, group.id);
            EnsureStaticTextStyle(staticRoot);
            return true;
        }

        /// <summary>静态展厅文字引用持久化字体资源；运行时统一换成 NB9/Text3D 立体安全材质并绑定 NB9Sans。</summary>
        void EnsureStaticTextStyle(Transform staticRoot)
        {
            if (_staticTextStyled || staticRoot == null) return;
            _staticTextStyled = true;
            try
            {
                Font font = ExhibitStyle.Typeface;
                if (font == null) return;
                TextMesh[] texts = staticRoot.GetComponentsInChildren<TextMesh>(true);
                for (int i = 0; i < texts.Length; i++)
                {
                    TextMesh tm = texts[i];
                    if (tm == null) continue;
                    if (tm.font != font) tm.font = font;
                    MeshRenderer mr = tm.GetComponent<MeshRenderer>();
                    if (mr != null && font.material != null && mr.sharedMaterial != font.material) mr.sharedMaterial = font.material;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[Hall] 静态展厅文字样式修正失败（不影响显示）：" + ex.Message);
            }
        }

        void ApplyEnvironment(HallDto hall, HallGroupDto group)
        {
            if (hall == null) return;
            string ambientHex = group != null && !string.IsNullOrEmpty(group.ambient) ? group.ambient : hall.ambient;
            string fogHex = group != null && !string.IsNullOrEmpty(group.fog) ? group.fog : hall.fog;
            Color ambient = HallCatalog.ParseHex(ambientHex, RenderSettings.ambientLight);
            Color fog = HallCatalog.ParseHex(fogHex, new Color(0.12f, 0.12f, 0.14f, 1f));
            // 环境光实际由 ExhibitLighting 统一管理（氛围/亮度叠加层会乘在其上），直接写 RenderSettings 会被它覆盖回去
            ExhibitLighting lighting = ExhibitLighting.Instance != null ? ExhibitLighting.Instance : FindObjectOfType<ExhibitLighting>();
            if (lighting != null)
            {
                lighting.SetHallAmbient(ambient, 1.0f);
            }
            else
            {
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight = ambient;
                RenderSettings.ambientIntensity = 1.0f;
            }
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = fog;
            RenderSettings.fogStartDistance = 22f;
            RenderSettings.fogEndDistance = 85f;
        }

        bool TeleportToEntry(HallDto hall)
        {
            if (hall == null || hall.entry == null) return false;
            FirstPersonController controller = FindController();
            if (controller == null)
            {
                Debug.LogWarning("[Hall] 未找到玩家控制器，无法定位到展厅入口");
                return false;
            }
            Vector3 dest = new Vector3(hall.entry.x, hall.entry.y + 0.06f, hall.entry.z);
            controller.Teleport(dest);
            controller.SetLook(hall.entry.yaw, 0f);
            return true;
        }

        // ------------------------------------------------------------------ 多轮澄清上下文
        public bool HasPendingChoices
        {
            get { return _pendingHalls.Count > 0 && Time.unscaledTime <= _pendingUntil; }
        }

        void RememberChoices(List<HallDto> candidates)
        {
            _pendingHalls.Clear();
            if (candidates == null) return;
            for (int i = 0; i < candidates.Count && _pendingHalls.Count < 5; i++)
            {
                HallDto h = candidates[i];
                if (h != null && !_pendingHalls.Contains(h)) _pendingHalls.Add(h);
            }
            _pendingUntil = Time.unscaledTime + PendingChoiceSeconds;
        }

        void ClearPendingChoices()
        {
            _pendingHalls.Clear();
            _pendingUntil = 0f;
        }

        /// <summary>解析用户对上一轮候选展厅的简短选择（“第二个”“就第二展厅吧”）。</summary>
        public bool TryResolvePendingChoice(string text, out HallDto hall)
        {
            hall = null;
            if (IsSwitching || _pendingHalls.Count == 0) return false;
            if (Time.unscaledTime > _pendingUntil) { _pendingHalls.Clear(); return false; }
            HallDto chosen;
            if (!HallCatalog.TryResolveCandidateChoice(text, _pendingHalls, out chosen) || chosen == null) return false;
            ClearPendingChoices();
            hall = chosen;
            return true;
        }

        // ------------------------------------------------------------------ 语音/文字模糊指令（本地语义判断）
        static bool LooksLikeNextGroup(string t)
        {
            return t.Contains("下一组") || t.Contains("下一批") || t.Contains("换一组") || t.Contains("换一批") || t.Contains("下一个组");
        }

        static bool LooksLikePrevGroup(string t)
        {
            return t.Contains("上一组") || t.Contains("上一批") || t.Contains("前一组");
        }

        /// <summary>处理“下一组”“换到兽首组”“去第二展厅”“想看更古老的东西”等表达；返回给用户的回复。</summary>
        public string HandleHallIntent(string rawText)
        {
            if (!IsReady)
            {
                string notReady = "展厅目录尚未就绪，请稍后再试。";
                PresentReply(notReady, true, true);
                return notReady;
            }
            string text = (rawText ?? string.Empty).Trim();

            // 1) “下一组 / 上一组 / 换一组”：在分组厅内顺序轮换
            bool nextGroup = LooksLikeNextGroup(text);
            bool prevGroup = LooksLikePrevGroup(text);
            if (nextGroup || prevGroup)
            {
                string action = (prevGroup && !nextGroup) ? "prev" : "next";
                if (Current != null && Current.HasGroups())
                {
                    HallDto h; HallGroupDto g; string ec, em;
                    if (IsSwitching)
                    {
                        string busy = "正在切换，请稍候再试。";
                        PresentReply(busy, false, true);
                        return busy;
                    }
                    if (SwitchGroup(Current.id, null, action, false, out h, out g, out ec, out em))
                    {
                        string reply = GroupReply(Current, g);
                        return reply;
                    }
                    string fail = string.IsNullOrEmpty(em) ? "分组切换失败，请稍后再试。" : em;
                    PresentReply(fail, false, true);
                    return fail;
                }
                string noGroup = "第一展厅不分组，陈列 5 件镇馆之宝；第二展厅有三组主题轮展（青瓷、兽首、匠作），说“去第二展厅”或“换到兽首组”即可。";
                PresentReply(noGroup, true, true);
                return noGroup;
            }

            // 2) 明确点名某个分组（“换到兽首组”“看青瓷那组”“第二组”）：可跨展厅直接带组进入
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < Halls.Count; i++)
                {
                    HallDto h = Halls[i];
                    if (h == null || !h.HasGroups()) continue;
                    bool isCurrent = Current != null && Current.id == h.id;
                    if ((pass == 0) != isCurrent) continue;
                    HallGroupDto g;
                    if (!HallCatalog.TryResolveGroup(text, h, out g) || g == null) continue;
                    if (isCurrent && CurrentGroup != null && CurrentGroup.id == g.id)
                    {
                        string same = "您正在看「" + g.name + "」组：" + (string.IsNullOrEmpty(g.intro) ? g.theme : g.intro) + " 说“下一组”可看其他主题。";
                        PresentReply(same, true, true);
                        return same;
                    }
                    if (IsSwitching)
                    {
                        string busy = "正在切换，请稍候再试。";
                        PresentReply(busy, false, true);
                        return busy;
                    }
                    string reply = GroupReply(h, g);
                    StartCoroutine(SwitchRoutine(h, g.id, !isCurrent, true, reply, "intent", true));
                    return reply;
                }
            }

            // 3) 展厅级语义判断（第一展厅 / 第二展厅 / 澄清 / 列表）
            HallDecision decision = HallCatalog.Decide(text, Halls, Current, CurrentIndex);
            string hallReply = HallCatalog.BuildReply(decision, Current, Halls);
            Nb9Log.V("[Hall] 语义指令 \"" + text + "\" → kind=" + decision.Kind + " reason=" + decision.Reason +
                      " target=" + (decision.Target != null ? decision.Target.id : "-") + " 候选=" + decision.Candidates.Count);

            if (decision.Kind == "switch" && decision.Target != null)
            {
                if (IsSwitching)
                {
                    string busy = "正在切换展厅，请稍候再试。";
                    PresentReply(busy, false, true);
                    return busy;
                }
                ClearPendingChoices();
                HallGroupDto g = ResolveActiveGroup(decision.Target, null);
                StartCoroutine(SwitchRoutine(decision.Target, g != null ? g.id : null, true, true, hallReply, "intent", false));
                return hallReply;
            }

            if (decision.Candidates.Count > 1) RememberChoices(decision.Candidates);
            ExhibitWorldUI.Toast("请选择想去的展厅", 2.2f);
            PresentReply(hallReply, true, true);
            return hallReply;
        }

        void PresentReply(string reply, bool speak, bool addUi)
        {
            if (string.IsNullOrEmpty(reply)) return;
            RuntimeAiManager ai = RuntimeAiManager.Instance != null ? RuntimeAiManager.Instance : FindObjectOfType<RuntimeAiManager>();
            if (addUi && ai != null) ai.AddUiMessage("assistant", reply);
            if (speak && ai != null && ai.Voice != null) ai.Voice.Speak(reply);
        }
    }
}
