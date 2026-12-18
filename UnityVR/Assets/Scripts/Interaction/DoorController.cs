using UnityEngine;

namespace Museum.Preview
{
    public enum DoorState
    {
        Closed,
        Opening,
        Open,
        Closing
    }

    /// <summary>
    /// 门的状态机 + 门扇动画。
    ///
    /// 设计要点（对应"动画播放时状态、碰撞、交互表现一致"）：
    /// 1. 门的碰撞体挂在门扇下面，门扇转多少，碰撞就跟着转多少，不需要额外同步；
    /// 2. 动画进行中 IsAnimating=true，CanInteract=false，避免"看起来开了但状态还是关"；
    /// 3. Progress 是唯一真值（0=全关，1=全开），旋转量每次都由它重算，不做累加，
    ///    所以中途被打断、重复调用、外部直接改状态都不会漂移；
    /// 4. Step(dt) 是纯函数式推进，Update 里只负责把 Time.deltaTime 喂进去，
    ///    因此可以在编辑器里不进入 Play 模式就逐帧验证动画。
    /// </summary>
    public class DoorController : MonoBehaviour, IInteractable
    {
        [Header("门扇（每扇的枢轴必须在铰链边上）")]
        public Transform[] leaves = new Transform[0];

        [Tooltip("每扇门的开向：-1 表示绕 Y 负向摆入，+1 表示正向。数组长度与 leaves 对齐。")]
        public float[] swingSigns = new float[0];

        [Header("参数")]
        [Range(30f, 170f)] public float openAngle = 95f;

        [Tooltip("单程动画时长（秒）")]
        [Range(0.1f, 4f)] public float duration = 0.9f;

        public AnimationCurve ease = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        [Header("文案")]
        public string openPrompt = "按 E 开门";
        public string closePrompt = "按 E 关门";
        public string openingPrompt = "正在开启…";
        public string closingPrompt = "正在关闭…";

        public DoorState State { get; private set; } = DoorState.Closed;

        /// <summary>0 = 全关，1 = 全开。</summary>
        public float Progress { get; private set; } = 0f;

        public bool IsAnimating => State == DoorState.Opening || State == DoorState.Closing;
        public bool IsOpen => State == DoorState.Open;

        public bool CanInteract => !IsAnimating;

        public string InteractionPrompt
        {
            get
            {
                if (State == DoorState.Opening) return openingPrompt;
                if (State == DoorState.Closing) return closingPrompt;
                if (State == DoorState.Open) return closePrompt;
                return openPrompt;
            }
        }

        /// <summary>
        /// 交互判定用的包围盒（取所有门扇渲染器的联合包围盒）。
        /// 门开着的时候包围盒会覆盖门扇所在的一侧，交互器用"最近点"判断视线夹角，
        /// 站在门口斜着看也不会因为门中心偏一侧而选不中。
        /// </summary>
        public Bounds InteractionBounds
        {
            get
            {
                bool has = false;
                Bounds result = new Bounds(transform.position + Vector3.up * 1.4f, new Vector3(1f, 2.8f, 0.2f));
                if (leaves != null)
                {
                    foreach (var leaf in leaves)
                    {
                        if (leaf == null) continue;
                        var r = leaf.GetComponent<Renderer>();
                        if (r == null) continue;
                        if (!has)
                        {
                            result = r.bounds;
                            has = true;
                        }
                        else
                        {
                            result.Encapsulate(r.bounds);
                        }
                    }
                }
                return result;
            }
        }

        Quaternion[] closedRotations;
        bool cached;

        void Awake()
        {
            CacheClosedPose();
            ApplyRotation();
            Physics.SyncTransforms();
        }

        void CacheClosedPose()
        {
            if (leaves == null) return;
            if (closedRotations == null || closedRotations.Length != leaves.Length)
                closedRotations = new Quaternion[leaves.Length];
            for (int i = 0; i < leaves.Length; i++)
                if (leaves[i] != null) closedRotations[i] = leaves[i].localRotation;
            cached = true;
        }

        void Update()
        {
            if (!Application.isPlaying) return;
            Step(Time.deltaTime);
        }

        public void Interact()
        {
            Toggle();
        }

        /// <summary>
        /// 切换开/关。返回 false 表示本次没有改变状态（动画中，或状态非法）。
        /// </summary>
        public bool Toggle()
        {
            if (IsAnimating) return false;

            if (State == DoorState.Closed)
            {
                State = DoorState.Opening;
                return true;
            }

            if (State == DoorState.Open)
            {
                State = DoorState.Closing;
                return true;
            }

            return false;
        }

        public void Open()
        {
            if (IsAnimating || State == DoorState.Open) return;
            State = DoorState.Opening;
        }

        public void Close()
        {
            if (IsAnimating || State == DoorState.Closed) return;
            State = DoorState.Closing;
        }

        /// <summary>推进动画。dt 单位为秒；可在编辑模式下直接调用做验证。</summary>
        public void Step(float dt)
        {
            bool poseDirty = false;
            if (!cached || closedRotations == null || closedRotations.Length != leaves.Length)
            {
                CacheClosedPose();
                poseDirty = true;
            }

            if (dt < 0f) dt = 0f;

            if (State == DoorState.Opening || State == DoorState.Closing)
            {
                float dir = State == DoorState.Opening ? 1f : -1f;
                float span = Mathf.Max(0.0001f, duration);
                Progress = Mathf.Clamp01(Progress + dir * dt / span);

                if (State == DoorState.Opening && Progress >= 1f) State = DoorState.Open;
                else if (State == DoorState.Closing && Progress <= 0f) State = DoorState.Closed;
                poseDirty = true;
            }

            // 门静止时（绝大多数帧）不写门扇旋转、也不做全局 Physics.SyncTransforms：
            // 原来 Update 每帧都调用 SyncTransforms，6 扇门每帧各同步一次物理场景，白白占 CPU。
            if (!poseDirty) return;

            ApplyRotation();
            // 门扇是带碰撞体的，旋转后立刻同步给物理世界，
            // 否则同一帧内射线/CharacterController 仍按上一帧的门扇位置判定。
            Physics.SyncTransforms();
        }

        /// <summary>跳过动画直接置位，用于出生/初始化或测试。</summary>
        public void SetStateImmediate(bool open)
        {
            Progress = open ? 1f : 0f;
            State = open ? DoorState.Open : DoorState.Closed;
            if (!cached) CacheClosedPose();
            ApplyRotation();
            Physics.SyncTransforms();
        }

        void ApplyRotation()
        {
            if (leaves == null) return;
            if (closedRotations == null || closedRotations.Length != leaves.Length) return;

            float e = ease != null ? ease.Evaluate(Progress) : Progress;

            for (int i = 0; i < leaves.Length; i++)
            {
                var leaf = leaves[i];
                if (leaf == null) continue;
                float sign = (swingSigns != null && i < swingSigns.Length) ? swingSigns[i] : 1f;
                leaf.localRotation = closedRotations[i] * Quaternion.AngleAxis(openAngle * e * sign, Vector3.up);
            }
        }

        void OnValidate()
        {
            if (leaves == null) return;
            if (swingSigns == null || swingSigns.Length != leaves.Length)
            {
                int n = leaves.Length;
                var fixedSigns = new float[n];
                for (int i = 0; i < n; i++)
                    fixedSigns[i] = (swingSigns != null && i < swingSigns.Length) ? swingSigns[i] : -1f;
                swingSigns = fixedSigns;
            }
        }
    }
}
