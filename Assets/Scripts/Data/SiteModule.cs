using UnityEngine;

namespace APC.Data
{
    /// <summary>
    /// 부지 모듈 프리팹의 루트 (GDD 4.1): 땅 칸 · 부지 밖 배경 칸 · 사장실 방. n × m 칸 크기이며, 안에 바닥 · 놓인 것(`Content`)을 담는다.
    /// 루트 위치 = 차지하는 칸들의 중심. 땅 칸이 어디에 · 언제 붙는지는 SiteLayout(config)이 정한다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SiteModule : MonoBehaviour
    {
        [SerializeField, Tooltip("차지하는 칸 수 (x = 가로 열, y = 세로 행). 회전 0° 기준")] Vector2Int size = Vector2Int.one;
        [SerializeField, Min(1f), Tooltip("칸 한 변 (m). SiteLayout의 칸 크기와 같아야 한다")] float cellSize = 10f;

        public Vector2Int Size => size;
        public float CellSize => cellSize;

        void OnDrawGizmos()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            var width = size.x * cellSize;
            var depth = size.y * cellSize;
            Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.9f);
            Gizmos.DrawWireCube(new Vector3(0f, 0.05f, 0f), new Vector3(width, 0.1f, depth));

            // 칸 경계
            Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.35f);
            for (var x = 1; x < size.x; x++)
            {
                var px = -width * 0.5f + x * cellSize;
                Gizmos.DrawLine(new Vector3(px, 0.05f, -depth * 0.5f), new Vector3(px, 0.05f, depth * 0.5f));
            }
            for (var y = 1; y < size.y; y++)
            {
                var pz = -depth * 0.5f + y * cellSize;
                Gizmos.DrawLine(new Vector3(-width * 0.5f, 0.05f, pz), new Vector3(width * 0.5f, 0.05f, pz));
            }
        }
    }
}
