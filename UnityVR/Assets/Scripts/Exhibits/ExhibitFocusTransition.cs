using UnityEngine;

namespace NB9.Exhibits
{
    /// <summary>
    /// 选中/查看文物时的聚焦过渡（任务池第 4 项第二小步）。
    ///
    /// 与 <see cref="ExhibitTransitionController"/> 的加载入场分离：本组件挂在 Model 根节点上，
    /// 聚焦时只做两件克制的事（0.35s ease-out cubic，可打断复位）：
    ///   1) 展品沿本地 +Y 轻微上浮 focusLift（默认 2.5cm）；
    ///   2) 展台聚光灯（holder 下的 "Spot" 子节点）强度平滑提升到 focusSpotBoostScale 倍（默认 1.25）。
    /// 不改材质、不改缩放、不改展台/铭牌/Hitbox；失活或进入放大观察时立即恢复基线。
    /// 进入 <see cref="ExhibitInspectController"/> 放大观察前会先调用 CompleteOn 复位，避免与其争夺 Model Transform。
    /// 提供 Tick(dt) 供 Editor 探针确定性验证。
    /// </summary>
    public class ExhibitFocusTransition : MonoBehaviour
    {
        [Header("聚焦参数")]
        [Tooltip("聚焦动画时长（秒）；0 表示直接到位")]
        public float focusDuration = 0.35f;
        [Tooltip("取消聚焦回落时长（秒）；0 表示直接复位")]
        public float unfocusDuration = 0.28f;
        [Tooltip("聚焦上浮高度（米）")]
        public float focusLift = 0.025f;
        [Tooltip("聚焦时主聚光灯强度倍率（仅调 intensity，不改 enabled，不增加像素光数量）")]
        [Range(1f, 1.6f)] public float focusSpotBoostScale = 1.25f;
        [Tooltip("关闭后只上浮、不调整聚光灯")]
        public bool tuneSpotlight = true;

        public string ExhibitId { get; private set; }
        public bool IsFocused { get; private set; }
        public bool IsAnimating { get; private set; }
        public float Weight { get; private set; }
        public float BaseSpotIntensity { get { return _spotBaseIntensity; } }

        Transform _target;
        Light _spot;
        float _spotBaseIntensity = -1f;
        bool _hasSpotBase;
        bool _hasBase;
        Vector3 _baseLocalPos;
        float _fromWeight;
        float _toWeight;
        float _elapsed;
        float _duration;
        bool _animating;

        // ---------------- 静态便捷入口 ----------------

        public static ExhibitFocusTransition FocusExhibit(ExhibitInfo info, float duration = -1f, float lift = -1f, float boost = -1f)
        {
            if (info == null) return null;
            Transform model = ResolveModel(info);
            if (model == null) return null;
            // 入场过渡若未结束先收尾到基线，再开始聚焦，避免两个动画同时写 localPosition。
            ExhibitTransitionController.CompleteOn(model);
            ExhibitFocusTransition c = model.GetComponent<ExhibitFocusTransition>();
            if (c == null) c = model.gameObject.AddComponent<ExhibitFocusTransition>();
            Light spot = null;
            Transform spotT = info.transform.Find("Spot");
            if (spotT != null) spot = spotT.GetComponent<Light>();
            c.FocusInternal(model, spot, info.exhibitId, duration, lift, boost);
            return c;
        }

        public static ExhibitFocusTransition FocusExhibit(string exhibitId, float duration = -1f, float lift = -1f, float boost = -1f)
        {
            ExhibitInfo info = FindInfo(exhibitId);
            return info != null ? FocusExhibit(info, duration, lift, boost) : null;
        }

        public static bool UnfocusExhibit(ExhibitInfo info, float duration = -1f)
        {
            if (info == null) return false;
            Transform model = ResolveModel(info);
            if (model == null) return false;
            ExhibitFocusTransition c = model.GetComponent<ExhibitFocusTransition>();
            return c != null && c.Unfocus(duration);
        }

        public static bool UnfocusExhibit(string exhibitId, float duration = -1f)
        {
            ExhibitInfo info = FindInfo(exhibitId);
            return info != null && UnfocusExhibit(info, duration);
        }

        /// <summary>立即结束并复位（进入放大观察 / 观察位接管 Model 前调用）。</summary>
        public static void CompleteOn(Transform target)
        {
            if (target == null) return;
            ExhibitFocusTransition c = target.GetComponent<ExhibitFocusTransition>();
            if (c != null) c.CompleteImmediately();
        }

        static Transform ResolveModel(ExhibitInfo info)
        {
            if (info == null) return null;
            Transform m = info.transform.Find("Model");
            return m != null ? m : info.transform;
        }

        static ExhibitInfo FindInfo(string exhibitId)
        {
            if (string.IsNullOrEmpty(exhibitId)) return null;
            ExhibitInfo[] all = FindObjectsOfType<ExhibitInfo>();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].exhibitId == exhibitId) return all[i];
            }
            return null;
        }

        // ---------------- 实例控制 ----------------

        void FocusInternal(Transform target, Light spot, string exhibitId, float duration, float lift, float boost)
        {
            if (target == null) return;
            _target = target;
            ExhibitId = exhibitId ?? string.Empty;
            if (!_hasBase)
            {
                _baseLocalPos = target.localPosition;
                _hasBase = true;
            }
            if (spot != null && spot != _spot)
            {
                RestoreSpot();
                _spot = spot;
                _hasSpotBase = false;
            }
            if (_spot != null && !_hasSpotBase)
            {
                _spotBaseIntensity = Mathf.Max(0f, _spot.intensity);
                _hasSpotBase = true;
            }
            if (lift >= 0f) focusLift = Mathf.Max(0f, lift);
            if (boost > 0f) focusSpotBoostScale = Mathf.Clamp(boost, 1f, 1.6f);
            float d = duration >= 0f ? duration : focusDuration;

            // 已经聚焦且不在动画中：幂等忽略
            if (IsFocused && !IsAnimating && Weight >= 0.999f) return;

            IsFocused = true;
            if (d <= 0.001f)
            {
                SetWeightImmediate(1f);
                return;
            }
            StartAnimation(1f, d);
        }

        public bool Unfocus(float duration = -1f)
        {
            if (!_hasBase) return false;
            if (!IsFocused && !IsAnimating && Weight <= 0.001f) return false;
            IsFocused = false;
            float d = duration >= 0f ? duration : unfocusDuration;
            if (d <= 0.001f)
            {
                SetWeightImmediate(0f);
                return true;
            }
            StartAnimation(0f, d);
            return true;
        }

        void StartAnimation(float targetWeight, float duration)
        {
            _fromWeight = Weight;
            _toWeight = Mathf.Clamp01(targetWeight);
            _elapsed = 0f;
            _duration = Mathf.Max(0.0001f, duration);
            _animating = true;
            IsAnimating = true;
            Apply(Weight);
            enabled = true;
        }

        void SetWeightImmediate(float weight)
        {
            Weight = Mathf.Clamp01(weight);
            _fromWeight = Weight;
            _toWeight = Weight;
            _elapsed = _duration;
            _animating = false;
            IsAnimating = false;
            Apply(Weight);
            enabled = false;
        }

        /// <summary>立即复位到基线并清除聚焦状态（不播回落动画）。</summary>
        public void CompleteImmediately()
        {
            if (!_hasBase) return;
            _animating = false;
            IsAnimating = false;
            IsFocused = false;
            Weight = 0f;
            _fromWeight = 0f;
            _toWeight = 0f;
            Apply(0f);
            RestoreBase();
            enabled = false;
        }

        void Update()
        {
            if (!_animating) return;
            Tick(Time.unscaledDeltaTime);
        }

        /// <summary>推进聚焦/回落动画；Editor 探针可直接调用。</summary>
        public void Tick(float deltaTime)
        {
            if (!_animating || !_hasBase) return;
            _elapsed += Mathf.Max(0f, deltaTime);
            float t = _duration > 0.0001f ? Mathf.Clamp01(_elapsed / _duration) : 1f;
            float e = 1f - Mathf.Pow(1f - t, 3f); // ease-out cubic，无弹跳
            Weight = Mathf.Lerp(_fromWeight, _toWeight, e);
            Apply(Weight);
            if (t >= 1f)
            {
                Weight = _toWeight;
                Apply(Weight);
                _animating = false;
                IsAnimating = false;
                enabled = false;
            }
        }

        void Apply(float weight)
        {
            float w = Mathf.Clamp01(weight);
            if (_target != null)
            {
                Vector3 p = _baseLocalPos;
                p.y += focusLift * w;
                _target.localPosition = p;
            }
            if (tuneSpotlight && _spot != null && _hasSpotBase)
            {
                float scale = Mathf.Lerp(1f, Mathf.Max(1f, focusSpotBoostScale), w);
                _spot.intensity = _spotBaseIntensity * scale;
            }
        }

        void RestoreBase()
        {
            if (_target != null && _hasBase) _target.localPosition = _baseLocalPos;
            RestoreSpot();
        }

        void RestoreSpot()
        {
            if (_spot != null && _hasSpotBase) _spot.intensity = _spotBaseIntensity;
        }

        void OnDisable()
        {
            if (!_animating) return;
            // 对象失活 / 场景切换 / 面板强制关闭：立即回到基线，避免模型停在半空、灯光停在提亮状态。
            _animating = false;
            IsAnimating = false;
            IsFocused = false;
            Weight = 0f;
            RestoreBase();
        }
    }
}