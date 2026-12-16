using UnityEngine;

namespace NB9.Exhibits
{
    /// <summary>
    /// 展品转台：绕世界 Y 轴匀速自转（rpm = 每分钟转数，1 rpm ≈ 6°/s）。
    /// 为了头显性能与观展舒适度：观众离得较远时自动停转（远处小件转动既看不清也白耗性能），
    /// 走近到 activeRadius 以内才缓缓转动；信息面板 / 放大观察仍可通过 running 暂停。
    /// </summary>
    public class Turntable : MonoBehaviour
    {
        [Tooltip("每分钟转数；0 或负数表示不转")]
        public float rpm = 0.8f;

        public bool running = true;

        [Tooltip("观众进入该距离（米）内才自转；0 表示始终自转")]
        public float activeRadius = 9f;

        static Transform _viewer;
        float _checkTimer;
        bool _near = true;

        void Update()
        {
            if (!running || Mathf.Approximately(rpm, 0f)) return;

            if (activeRadius > 0f)
            {
                // 每 0.25 s 检查一次距离即可，避免每帧遍历相机
                _checkTimer -= Time.deltaTime;
                if (_checkTimer <= 0f)
                {
                    _checkTimer = 0.25f;
                    if (_viewer == null)
                    {
                        Camera cam = Camera.main;
                        if (cam != null) _viewer = cam.transform;
                    }
                    if (_viewer != null)
                    {
                        Vector3 d = _viewer.position - transform.position;
                        d.y = 0f;
                        _near = d.sqrMagnitude <= activeRadius * activeRadius;
                    }
                    else
                    {
                        _near = true;
                    }
                }
                if (!_near) return;
            }

            transform.Rotate(Vector3.up, rpm * 6f * Time.deltaTime, Space.World);
        }

        public void SetRpm(float value)
        {
            rpm = value;
        }
    }
}
