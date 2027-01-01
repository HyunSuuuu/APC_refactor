using APC.Data;
using UnityEngine;

namespace APC.Site
{
    /// <summary>
    /// 바닥 차지 질의 (R4-3): 열린 바닥 · 몸체 자리를 월드 좌표(m)로 묻는다.
    /// 놓기(ObjectPlacer) · 알바(StaffWorker)는 칸 집합을 직접 보지 않고 이것만 쓴다.
    /// 지금 구현 = <see cref="GridPlacementSpace"/> (땅 칸 · 몸체 사각형). 바닥을 세는 법이 바뀌면 구현만 바꾼다.
    /// </summary>
    public interface IPlacementSpace
    {
        /// <summary>열린 바닥 (열린 땅 칸). 부지가 없으면 false.</summary>
        bool IsOpen(Vector3 point);
        /// <summary>걸을 수 있는 바닥 (열린 땅 칸). 부지가 없으면 true.</summary>
        bool IsWalkable(Vector3 point);

        /// <summary>definition을 center · yaw에 놓았을 때 몸체 사각형 (월드 XZ).</summary>
        Rect Body(ObjectDefinition definition, Vector3 center, float yaw);
        /// <summary>놓인 오브젝트의 몸체 사각형.</summary>
        Rect BodyOf(PlacedObject placed);
        /// <summary>rect와 겹치는 첫 몸체 (except 빼고, 몸체를 shrink만큼 줄여 봄). 없으면 null.</summary>
        PlacedObject BodyOverlapping(Rect rect, PlacedObject except, float shrink = 0f);
    }
}
