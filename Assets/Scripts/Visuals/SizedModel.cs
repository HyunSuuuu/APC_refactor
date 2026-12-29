using System;
using APC.Data;
using UnityEngine;
using UnityEngine.AI;

namespace APC.Visuals
{
    /// <summary>
    /// `CenterSizeConfig` 배율을 모델에만 건다 (새 물류센터, 2026-12-29). 모델과 같은 오브젝트에 붙은 충돌 상자 · 길찾기 장애물은 거꾸로 줄여 실제 크기를 지킨다.
    /// 설정이 없는 씬(옛 Game · 시안)에서는 붙지 않는다. 기준 = 붙인 때의 크기 — 출렁 · 등장 연출이 도는 노드에는 붙이지 않는다.
    /// </summary>
    public sealed class SizedModel : MonoBehaviour
    {
        CenterSizeConfig config;
        Func<CenterSizeConfig, float> pick;
        Action<float> applied;
        Transform model;
        Vector3 modelScale;
        Transform[] raised;       // 크기는 그대로, 자리만 배율만큼 (이름표 · 손)
        Vector3[] raisedAt;
        BoxCollider box;
        Vector3 boxSize, boxCenter;
        NavMeshObstacle obstacle;
        Vector3 obstacleSize, obstacleCenter;

        /// <param name="applied">배율을 건 뒤마다 (처음 포함).</param>
        /// <param name="raised">크기는 두고 로컬 자리만 배율만큼 옮길 것. null은 건너뛴다.</param>
        public static void Attach(GameObject owner, GameDatabase database, Func<CenterSizeConfig, float> pick, Transform model, Action<float> applied = null, params Transform[] raised)
        {
            if (database == null || database.Center == null || database.Center.Sizes == null || model == null) return;
            var sized = owner.AddComponent<SizedModel>();
            sized.config = database.Center.Sizes;
            sized.pick = pick;
            sized.applied = applied;
            sized.model = model;
            sized.modelScale = model.localScale;
            sized.raised = Array.FindAll(raised, t => t != null);
            sized.raisedAt = Array.ConvertAll(sized.raised, t => t.localPosition);
            if (model.TryGetComponent(out sized.box)) (sized.boxSize, sized.boxCenter) = (sized.box.size, sized.box.center);
            if (model.TryGetComponent(out sized.obstacle)) (sized.obstacleSize, sized.obstacleCenter) = (sized.obstacle.size, sized.obstacle.center);
            sized.config.EditorValuesChanged += sized.Apply;
            sized.Apply();
        }

        void OnDestroy()
        {
            if (config != null) config.EditorValuesChanged -= Apply;
        }

        void Apply()
        {
            var size = pick(config);
            model.localScale = modelScale * size;
            if (box != null) (box.size, box.center) = (boxSize / size, boxCenter / size);
            if (obstacle != null) (obstacle.size, obstacle.center) = (obstacleSize / size, obstacleCenter / size);
            for (var i = 0; i < raised.Length; i++)
            {
                if (raised[i].TryGetComponent<Billboard>(out var board)) board.SetHeight(raisedAt[i].y * size); // 글자는 당기는 중일 수 있다
                else raised[i].localPosition = raisedAt[i] * size;
            }
            applied?.Invoke(size);
        }

        /// <summary>놓인 건물 · 게이트에서 크기를 바꿀 모델. 없으면 null.</summary>
        public static Transform ModelOf(Transform placed)
        {
            var shelf = placed.GetComponentInChildren<Logistics.ShelfModel>(true);
            if (shelf != null) return shelf.transform;
            foreach (var path in new[] { "Art", "Side/Art", "Station_Building/Art", "Models", "CatGate", "UnloadSpace/Zone/Box_Interaction" })
                if (placed.Find(path) is { } found) return found;
            return null;
        }
    }
}
