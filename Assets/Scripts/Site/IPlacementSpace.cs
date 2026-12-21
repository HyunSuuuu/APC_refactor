using System.Collections.Generic;
using APC.Data;
using UnityEngine;

namespace APC.Site
{
    /// <summary>
    /// 바닥 차지 질의 (R4-3): 열린 바닥 · 몸체 · 벨트 자리를 월드 좌표(m)로 묻는다.
    /// 놓기(ObjectPlacer) · 벨트(BeltPlacer) · 알바(StaffWorker)는 칸 집합을 직접 보지 않고 이것만 쓴다.
    /// 지금 구현 = <see cref="GridPlacementSpace"/> (모듈 칸 · 0.5m 몸체 · 1m 벨트 칸). 자유 배치가 오면 구현만 바꾼다.
    /// </summary>
    public interface IPlacementSpace
    {
        /// <summary>열린 바닥 (모듈이 붙어 열린 칸).</summary>
        bool IsOpen(Vector3 point);
        /// <summary>걸을 수 있는 바닥 (열린 칸 + 시작 전 빈 땅 · 입구). 부지가 없으면 true.</summary>
        bool IsWalkable(Vector3 point);
        /// <summary>열린 바닥 사각형들 (월드 XZ) — 그리기 · 범위용.</summary>
        IEnumerable<Rect> OpenRects { get; }

        /// <summary>definition을 center · yaw에 놓았을 때 몸체 사각형 (월드 XZ).</summary>
        Rect Body(ObjectDefinition definition, Vector3 center, float yaw);
        /// <summary>놓인 오브젝트의 몸체 사각형.</summary>
        Rect BodyOf(PlacedObject placed);
        /// <summary>rect와 겹치는 첫 몸체 (except 빼고, 몸체를 shrink만큼 줄여 봄). 없으면 null.</summary>
        PlacedObject BodyOverlapping(Rect rect, PlacedObject except, float shrink = 0f);
        /// <summary>깔린 벨트 자리와 겹치나.</summary>
        bool OverlapsBelt(Rect rect);
    }
}
