using UnityEngine;

namespace APC.Site
{
    /// <summary>
    /// 게임 층이 오브젝트를 정해진 자리에 놓거나 옮길 때 (R14 — 원본은 게임 코드가 `UI.ObjectPlacer` 정적 함수를 바로 불렀다). 구현 = `UI.ObjectPlacer`.
    /// 검사 · 동선은 배치 화면 규칙 그대로(PlaceAt), MoveTo는 검사 없이 (디버그 최종 형태).
    /// </summary>
    public interface IObjectPlacing
    {
        /// <summary>그 자리 · 방향에 놓는다. 못 놓으면 null, why = 까닭.</summary>
        GameObject PlaceAt(string id, Vector3 point, float yaw, out string why);

        void MoveTo(Transform placed, Vector3 to);

        /// <summary>작업장 배치 화면을 연다 (성 맵): 그 건물 둘레만 보며 그 작업장 작업대만 놓고 옮긴다. id = 보관함에서 바로 꺼낼 것 (없으면 null).</summary>
        void OpenWorkshop(Workshop.StationWeb web, string id = null);
    }
}
