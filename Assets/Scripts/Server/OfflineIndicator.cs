using UnityEngine;
using VContainer;

namespace APC.Server
{
    /// <summary>
    /// 오프라인 표시 (2026-12-09, 서버 연결 안 됨 팝업을 바꿈). 서버 연결 시도가 실패한 동안 badge(작은 "오프라인" 표시)를 켠다.
    /// 게임은 멈추지 않는다 — 세이브는 로컬에 되고, 연결되면 서버에 올라간다 (ServerService).
    /// 씬에 둔다: 이 컴포넌트는 항상 켜진 오브젝트에, badge는 꺼진 채로 저장한다.
    /// </summary>
    public sealed class OfflineIndicator : MonoBehaviour
    {
        [SerializeField, Tooltip("켜고 끌 오프라인 표시 (씬에는 꺼진 채로 저장)")] GameObject badge;

        ServerService server;

        [Inject]
        void Construct(ServerService serverService) // R5-2: 옛 정적 ServerService
        {
            server = serverService;
            server.OfflineChanged += Refresh;
        }

        void Start() => Refresh(server != null && server.IsOffline);

        void OnDestroy()
        {
            if (server != null) server.OfflineChanged -= Refresh;
        }

        void Refresh(bool offline)
        {
            if (badge != null) badge.SetActive(offline);
        }
    }
}
