using System.Collections.Generic;
using UnityEngine;

namespace Museum.Preview
{
    /// <summary>
    /// 交互选取：优先用视线射线命中；如果没命中，就在距离内按"与视线夹角最小"挑一个。
    ///
    /// 为什么要兜底：门是向内开的，开完之后门扇让开门口，射线穿过门洞就打不到门扇了，
    /// 玩家站在门口反而没法关门。用视线锥兜底后，看着门口按 E 依然能开关。
    /// 这套规则对 VR 手柄射线也更宽容（手抖也选得到）。
    /// </summary>
    public class DoorInteractor : MonoBehaviour
    {
        [Header("引用")]
        public Camera view;

        [Header("参数")]
        public float distance = 3.5f;
        public LayerMask mask = ~0;

        [Tooltip("射线未命中时，允许通过视线锥选取；0 表示关闭兜底")]
        [Range(0f, 60f)] public float assistAngle = 22f;

        [Tooltip("兜底选取时，交互物焦点的高度（门中心大约 1.4 m）")]
        public float focusHeight = 1.4f;

        [Tooltip("兜底候选列表的刷新间隔（秒）")]
        public float registryRefreshInterval = 1f;

        public IInteractable Current { get; private set; }
        public string Prompt { get; private set; } = string.Empty;

        PlayerInputRouter router;

        static readonly List<IInteractable> registry = new List<IInteractable>();
        static float registryStamp = -10f;

        void Awake()
        {
            if (view == null) view = GetComponentInChildren<Camera>();
            router = GetComponent<PlayerInputRouter>();
            if (router == null) router = GetComponentInParent<PlayerInputRouter>();
        }

        void Update()
        {
            if (!Application.isPlaying) return;
            Scan();
            TryInteract();
        }

        public void Scan()
        {
            Current = null;
            Prompt = string.Empty;
            if (view == null) return;

            Vector3 origin = view.transform.position;
            Vector3 forward = view.transform.forward;

            // 1) 精确射线
            RaycastHit hit;
            if (Physics.Raycast(new Ray(origin, forward), out hit, distance, mask, QueryTriggerInteraction.Ignore))
            {
                var direct = hit.collider.GetComponentInParent<IInteractable>();
                if (direct != null)
                {
                    SetCurrent(direct);
                    return;
                }
            }

            // 2) 视线锥兜底
            if (assistAngle <= 0f) return;

            RefreshRegistryIfNeeded();

            float bestAngle = assistAngle;
            IInteractable best = null;

            for (int i = 0; i < registry.Count; i++)
            {
                var candidate = registry[i];
                var component = candidate as Component;
                if (component == null) continue;

                Vector3 focus;
                var door = candidate as DoorController;
                if (door != null)
                {
                    // 取门包围盒上离观察点最近的点，门开着一侧让开时也能选中
                    focus = door.InteractionBounds.ClosestPoint(origin);
                }
                else
                {
                    focus = component.transform.position + Vector3.up * focusHeight;
                }

                Vector3 toFocus = focus - origin;
                float dist = toFocus.magnitude;
                if (dist > distance + 1.2f || dist < 0.05f) continue;

                float angle = Vector3.Angle(forward, toFocus);
                if (angle > bestAngle) continue;

                bestAngle = angle;
                best = candidate;
            }

            if (best != null) SetCurrent(best);
        }

        void SetCurrent(IInteractable interactable)
        {
            Current = interactable;
            Prompt = interactable.InteractionPrompt;
        }

        static void RefreshRegistryIfNeeded()
        {
            if (Time.unscaledTime - registryStamp < 0.5f) return;
            registryStamp = Time.unscaledTime;
            registry.Clear();
            foreach (var mb in Object.FindObjectsOfType<MonoBehaviour>())
            {
                var it = mb as IInteractable;
                if (it != null) registry.Add(it);
            }
        }

        public void TryInteract()
        {
            if (Current == null) return;
            if (router == null) router = GetComponent<PlayerInputRouter>();
            if (router == null || router.Active == null) return;
            if (!router.Active.InteractDown) return;

            if (Current.CanInteract) Current.Interact();
        }
    }
}
