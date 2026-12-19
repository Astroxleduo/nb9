using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace NB9.Stamps
{
    /// <summary>
    /// 观展自动印章收集：展品信息面板首次打开主展品时，后台调用 POST /ai/stamps/collect
    /// （统一使用 VisitSession.Current 会话 id）。同一运行时同一展品只尝试一次；
    /// 离线/失败静默不阻塞观展交互，成功后更新 StampServicePanel 的本地状态与缓存。
    /// </summary>
    public class VisitStampCollector : MonoBehaviour
    {
        public string baseUrl = "http://127.0.0.1:8000";
        public float requestTimeoutSeconds = 4f;

        static VisitStampCollector runner;
        static readonly HashSet<string> attempted = new HashSet<string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            runner = null;
            attempted.Clear();
        }

        public static bool HasAttempted(string exhibitId)
        {
            return !string.IsNullOrEmpty(exhibitId) && attempted.Contains(exhibitId);
        }

        public static void NotifyExhibitViewed(string exhibitId)
        {
            if (!Application.isPlaying || string.IsNullOrEmpty(exhibitId)) return;
            if (attempted.Contains(exhibitId)) return;
            attempted.Add(exhibitId);
            VisitStampCollector r = EnsureRunner();
            if (r != null) r.StartCoroutine(r.CollectRoutine(exhibitId));
        }

        static VisitStampCollector EnsureRunner()
        {
            if (runner != null) return runner;
            VisitStampCollector existing = FindObjectOfType<VisitStampCollector>();
            if (existing != null)
            {
                runner = existing;
                return runner;
            }
            GameObject go = new GameObject("_VisitStampCollector");
            runner = go.AddComponent<VisitStampCollector>();
            return runner;
        }

        IEnumerator CollectRoutine(string exhibitId)
        {
            yield return StampServiceClient.CollectStampRoutine(baseUrl, VisitSession.Current, exhibitId, requestTimeoutSeconds, r =>
            {
                // 离线/失败静默：不弹窗、不打断展品浏览；下次打开印章面板时会重新拉取/收集。
                if (r != null && r.ok && r.data != null)
                {
                    StampServicePanel panel = StampServicePanel.Instance;
                    if (panel != null) panel.ApplyCollected(r.data);
                }
            });
        }
    }
}