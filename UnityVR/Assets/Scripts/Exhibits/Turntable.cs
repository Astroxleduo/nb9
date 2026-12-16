using UnityEngine;

namespace NB9.Exhibits
{
    /// <summary>展品转台：绕世界 Y 轴匀速自转（rpm = 每分钟转数，1 rpm ≈ 6°/s）。</summary>
    public class Turntable : MonoBehaviour
    {
        [Tooltip("每分钟转数；0 或负数表示不转")]
        public float rpm = 1f;

        public bool running = true;

        void Update()
        {
            if (!running || Mathf.Approximately(rpm, 0f)) return;
            transform.Rotate(Vector3.up, rpm * 6f * Time.deltaTime, Space.World);
        }

        public void SetRpm(float value)
        {
            rpm = value;
        }
    }
}