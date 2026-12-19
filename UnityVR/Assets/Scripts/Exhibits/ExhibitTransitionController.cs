using UnityEngine;

namespace NB9.Exhibits
{
    /// <summary>
    /// 展品加载/切换过渡控制器（任务池第 4 项第一小步：加载完成后的入场过渡）。
    ///
    /// 当前落地：展品模型实例化并完成落位后，从 -riseOffset 处轻微升起、同时由 startScale
    /// 平滑恢复到 1.0（0.97 → 1.0 的克制缩放，避免 0→1 玩具式弹出），采用 ease-out cubic，
    /// 默认 0.45s，不改动展台 / 铭牌 / Hitbox / 交互逻辑与材质透明度（Neo3 上避免透明排序问题）。
    ///
    /// 约定：
    /// - 只改 Model 根节点的 localPosition.y 与 localScale，结束或被打断时恢复精确基线；
    /// - 同一展品重复调用幂等（已播放/完成/取消后不再重启）；
    /// - 对象禁用 / 场景切换 / 被观察模式打断时立即复位并标 Cancelled，不残留偏移；
    /// - 提供 Tick(dt) 供 Editor 探针无帧驱动验证。
    /// </summary>
    public class ExhibitTransitionController : MonoBehaviour
    {
        public enum TransitionState { Idle, Introducing, Completed, Cancelled }

        [Header("默认入场参数（PlayOnModel 未传参时使用）")]
        [Tooltip("入场过渡时长（秒）；0 表示立即完成")]
        public float defaultDuration = 0.45f;
        [Tooltip("起始下沉偏移（米），逐渐升到最终位置 0")]
        public float defaultRiseOffset = 0.035f;
        [Range(0.8f, 1f)]
        [Tooltip("起始缩放倍数（相对于最终尺寸），逐渐恢复到 1.0")]
        public float defaultStartScale = 0.97f;

        public string ExhibitId { get; private set; }
        public TransitionState CurrentState { get; private set; }
        public bool IsTransitioning { get { return CurrentState == TransitionState.Introducing; } }
        public float Progress { get; private set; }
        public Vector3 BaseLocalPosition { get { return _baseLocalPos; } }
        public Vector3 BaseLocalScale { get { return _baseLocalScale; } }

        Transform _target;
        Vector3 _baseLocalPos;
        Vector3 _baseLocalScale;
        bool _hasBase;
        bool _playing;
        float _elapsed;
        float _duration;
        float _riseOffset;
        float _startScale;

        /// <summary>对刚完成落位的展品 Model 根节点播放入场过渡；返回挂载的控制器（幂等）。</summary>
        public static ExhibitTransitionController PlayOnModel(GameObject modelRoot, string exhibitId,
            float duration = -1f, float riseOffset = -1f, float startScale = -1f)
        {
            if (modelRoot == null) return null;
            ExhibitTransitionController c = modelRoot.GetComponent<ExhibitTransitionController>();
            if (c == null) c = modelRoot.AddComponent<ExhibitTransitionController>();
            c.Begin(modelRoot.transform, exhibitId, duration, riseOffset, startScale);
            return c;
        }

        /// <summary>立即完成并复位指定模型上的入场过渡（放大观察等交互接管前调用，避免争夺 Transform）。</summary>
        public static void CompleteOn(Transform target)
        {
            if (target == null) return;
            ExhibitTransitionController c = target.GetComponent<ExhibitTransitionController>();
            if (c != null) c.CompleteImmediately();
        }

        /// <summary>开始一次入场过渡；同一展品幂等（已开始/完成/取消后返回 false）。</summary>
        public bool Begin(Transform target, string exhibitId, float duration = -1f, float riseOffset = -1f, float startScale = -1f)
        {
            if (target == null) return false;

            string id = exhibitId ?? string.Empty;
            if (_hasBase && ExhibitId == id && CurrentState != TransitionState.Idle) return false;
            if (_hasBase && _playing) RestoreBase();

            _target = target;
            ExhibitId = id;
            _baseLocalPos = target.localPosition;
            _baseLocalScale = target.localScale;
            _hasBase = true;

            _duration = duration >= 0f ? duration : defaultDuration;
            _riseOffset = Mathf.Max(0f, riseOffset >= 0f ? riseOffset : defaultRiseOffset);
            _startScale = startScale > 0f ? Mathf.Clamp(startScale, 0.8f, 1f) : Mathf.Clamp(defaultStartScale, 0.8f, 1f);
            _elapsed = 0f;
            Progress = 0f;

            if (_duration <= 0.001f || (_riseOffset <= 0.0001f && _startScale >= 0.999f))
            {
                Finish();
                return true;
            }

            CurrentState = TransitionState.Introducing;
            _playing = true;
            Apply(0f);
            enabled = true;
            return true;
        }

        /// <summary>立即完成入场并恢复最终位姿（不改动已 Completed / Idle 状态）。</summary>
        public void CompleteImmediately()
        {
            if (!_hasBase) return;
            bool wasIntroducing = CurrentState == TransitionState.Introducing;
            RestoreBase();
            _playing = false;
            Progress = 1f;
            if (wasIntroducing) CurrentState = TransitionState.Cancelled;
            else if (CurrentState == TransitionState.Idle) CurrentState = TransitionState.Completed;
            enabled = false;
        }

        /// <summary>取消入场并恢复最终位姿（与 CompleteImmediately 一致，供后续打断接口调用）。</summary>
        public void CancelTransition()
        {
            if (!_hasBase) return;
            RestoreBase();
            _playing = false;
            Progress = 0f;
            CurrentState = TransitionState.Cancelled;
            enabled = false;
        }

        void Update()
        {
            if (!_playing) return;
            Tick(Time.unscaledDeltaTime);
        }

        /// <summary>推进过渡（unscaled 时间由 Update 传入；Editor 探针可直接调用）。</summary>
        public void Tick(float deltaTime)
        {
            if (!_playing || !_hasBase) return;
            _elapsed += Mathf.Max(0f, deltaTime);
            float t = _duration > 0.0001f ? Mathf.Clamp01(_elapsed / _duration) : 1f;
            Progress = t;
            if (t >= 1f)
            {
                Finish();
                return;
            }
            Apply(t);
        }

        void Apply(float t)
        {
            if (_target == null) return;
            float e = 1f - Mathf.Pow(1f - Mathf.Clamp01(t), 3f); // ease-out cubic，无弹跳
            Vector3 p = _baseLocalPos;
            p.y -= _riseOffset * (1f - e);
            _target.localPosition = p;
            _target.localScale = _baseLocalScale * Mathf.Lerp(_startScale, 1f, e);
        }

        void Finish()
        {
            RestoreBase();
            _playing = false;
            _elapsed = _duration;
            Progress = 1f;
            CurrentState = TransitionState.Completed;
            enabled = false;
        }

        void RestoreBase()
        {
            if (!_hasBase || _target == null) return;
            _target.localPosition = _baseLocalPos;
            _target.localScale = _baseLocalScale;
        }

        void OnDisable()
        {
            if (!_playing || !_hasBase) return;
            // 场景切换、对象失活或被交互系统接管时立即复位，避免 Transform 停留在半空/缩小状态
            RestoreBase();
            _playing = false;
            Progress = 1f;
            CurrentState = TransitionState.Cancelled;
        }
    }
}