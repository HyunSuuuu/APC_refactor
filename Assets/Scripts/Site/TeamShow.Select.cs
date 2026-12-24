using APC.Controls;
using UnityEngine;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace APC.Site
{
    /// <summary>
    /// 건물 누르기 (2026-12-23 사용자): 화면이 지저분하지 않게 평소에는 글자를 띄우지 않는다.
    /// 건물을 짧게 누르면 그 구역 이름표 · 매니저 · 시간 단추가 열리고, 같은 건물이나 다른 곳을 누르면 닫힌다. 급한 구역 이름표만 저절로 뜬다.
    /// </summary>
    public sealed partial class TeamShow
    {
        const float TapTime = 0.4f;
        const int NoPointer = int.MinValue;

        float[] heights; // 구역 건물 높이 — 누르는 범위와 이름표 자리
        int tapId = NoPointer;
        Vector2 tapFrom;
        float tapAt;

        /// <summary>눌러서 연 구역. −1 = 없음.</summary>
        public int Opened { get; private set; } = -1;

        public void Open(int zone)
        {
            Opened = zone;
            choosing = -1;
            nextText = 0f;
        }

        void MeasureZones()
        {
            heights = new float[zones.Length];
            System.Array.Fill(heights, 4f);
            foreach (var mesh in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                var bounds = mesh.bounds;
                if (bounds.size.x > 8f || bounds.size.z > 8f || bounds.size.y < 0.1f) continue; // 땅 · 벽처럼 구역보다 큰 것, 공중에 뜬 빈 글자
                for (var i = 0; i < zones.Length; i++)
                {
                    var to = bounds.center - zones[i].at;
                    if (to.x * to.x + to.z * to.z < 4f) heights[i] = Mathf.Clamp(bounds.max.y, heights[i], 10f);
                }
            }
        }

        void ReadTap()
        {
            foreach (var pointer in PointerInput.Active)
            {
                if (pointer.Phase == TouchPhase.Began)
                {
                    tapId = UiHitTest.IsOverUi(pointer.Position) ? NoPointer : pointer.Id;
                    tapFrom = pointer.Position;
                    tapAt = Time.unscaledTime;
                }
                if (pointer.Id != tapId || !pointer.IsEnding) continue;
                tapId = NoPointer;
                var still = (pointer.Position - tapFrom).magnitude < Mathf.Min(Screen.width, Screen.height) * 0.03f; // 조이스틱 · 카메라 끌기는 누르기가 아니다
                if (pointer.Phase != TouchPhase.Ended || !still || Time.unscaledTime - tapAt > TapTime) continue;
                var zone = ZoneAt(pointer.Position);
                Open(zone == Opened ? -1 : zone);
            }
        }

        /// <summary>그 화면 자리에 보이는 구역 건물. 없으면 −1.</summary>
        public int ZoneAt(Vector2 screen)
        {
            var ray = Camera.main.ScreenPointToRay(screen);
            var best = -1;
            var nearest = float.MaxValue;
            for (var i = 0; i < zones.Length; i++)
            {
                var box = new Bounds(zones[i].at + Vector3.up * (heights[i] * 0.5f), new Vector3(6f, heights[i], 6f));
                if (!box.IntersectRay(ray, out var distance) || distance >= nearest) continue;
                nearest = distance;
                best = i;
            }
            return best;
        }
    }
}
