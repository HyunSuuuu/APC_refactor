using System;
using System.Collections.Generic;
using UnityEngine;

namespace APC.Data
{
    /// <summary>오브젝트를 놓을 수 있는 구역 (M31-1). 여러 개를 고를 수 있다.</summary>
    [Flags]
    public enum ObjectZone
    {
        None = 0,
        Inbound = 1 << 0,
        Outbound = 1 << 1,
        Scan = 1 << 2,
        Storage = 1 << 3,
        Office = 1 << 4, // 사장실 · 사무실 · 인사 담당실
        Rest = 1 << 5,
        Forklift = 1 << 6,
        Empty = 1 << 7, // 빈 칸 (꾸미기만)
        All = ~0,
    }

    /// <summary>외곽 벽에 붙여 놓는 쪽 (M53-7 하차 = 왼쪽 · M53-8 상차 = 오른쪽, GDD 7.1 · 7.6). 붙는 것은 회전 없음 — 왼쪽 = 회전 0, 오른쪽 = 180, 북 = 90, 남 = 270 (로컬 −x = 바깥). 북 · 남은 전체 맵(FullMap)용.</summary>
    public enum WallMount { None, Left, Right, North, South }

    /// <summary>기능 = 업무에 쓰임, 일반 = 꾸미기 (GDD 4.3 오브젝트 배치).</summary>
    public enum ObjectKind { Function, Decor }

    /// <summary>몸체 위를 걷는 법 (R4-2, 옛: 코드가 선반 · 색 라인 · 벽 오브젝트를 골라 냄).</summary>
    public enum BodyWalk
    {
        Block,     // 몸체 전체를 막음
        Colliders, // 모델 충돌체만 막음 — 안쪽 통로 · 작업 자리를 걷는다 (ㄷ자 선반 M45-6, 분류 작업대 M54)
        Over,      // 막지 않음 — 팔레트 · 작업 자리 위를 걷는다 (하차 · 상차 벽 오브젝트 M53-7)
    }

    /// <summary>오브젝트 한 종류 (M31-1, GDD 4.3). 칸 수 = 몸체만 — 작업 자리(상호작용 존, 사방)는 칸에 안 들어간다 (M32-3).</summary>
    [Serializable]
    public sealed class ObjectDefinition
    {
        /// <summary>배치 칸 한 변 (m). size · 배치 격자 단위 (2026-12-15, 옛 1m).</summary>
        public const float Cell = 0.5f;

        [Tooltip("저장 · 보관함 키. 바꾸면 세이브가 깨진다")] public string id;
        public string displayName;
        public ObjectKind kind;
        [Tooltip("몸체 크기 (m, x = 가로 · y = 앞뒤). 회전 0° 기준 — 프리팹 원점 = 몸체 가운데. 상호작용 존은 안 들어감 (M32-3). 배치 칸(0.5m)은 여기서 뽑는다 (R4-2)")] public Vector2 body = Vector2.one;
        [Tooltip("배치 간격 (m). 벨트가 붙는 하차 팔레트 · 분류 작업대 = 1 — 짝수 칸 축의 중심이 1m 격자에 (2026-12-16 사용자)"), Min(Cell)] public float snap = Cell;
        [Tooltip("몸체 위를 걷는 법 (R4-2)")] public BodyWalk walk;
        [Tooltip("놓을 수 있는 구역. 꾸미기는 All")] public ObjectZone zones = ObjectZone.All;
        [Tooltip("이 건물(ID)의 작업장 땅 안에만 놓는다 — 성 맵 개봉대 · 조합대. 비우면 아무 데나")] public string home;
        [Tooltip("외곽 벽에 붙여 놓음 (M53-7): 몸체 바깥 변 = 그쪽 바깥 벽, 회전 없음, 벽 문(WallDoor)이 벽을 비움")] public WallMount mount;
        [Tooltip("배치에서 뺄 수 없음 (옮기기 · 돌리기는 됨). 빠져 있으면 [적용] 불가")] public bool required;
        [Tooltip("첫 개 값. n번째 = price × priceRate^(n−1) (M56-4)"), Min(0)] public int price;
        [Tooltip("살수록 오르는 비율 (1.35 = 하나마다 ×1.35). 1 이하 = 고정 (M56-4 레벨디자인 v2)")] public float priceRate = 1f;
        [Tooltip("값 오를 때 같이 세는 이름 (상차장 4색 = Load). 비우면 혼자")] public string priceGroup;
        [Min(1)] public int unlockLevel = 1;
        [Tooltip("종류별 최대 개수 (보관함 + 놓인 것). maxPerLevel이 있으면 그쪽"), Min(1)] public int maxCount = 1;
        [Tooltip("레벨(1 ~ 5)마다 최대 개수 (M46-10 엑셀 `오브젝트`). 비우면 maxCount")] public int[] maxPerLevel;
        [Tooltip("같은 이름끼리 최대 개수를 합쳐 셈 (선반 4색 = Shelf, M46-10). 비우면 혼자")] public string limitGroup;
        [Tooltip("새 게임 보관함에 처음 들어 있는 수 (빨강 선반 4 — 시작 보관 구역도 빈 모듈, 2026-12-01 M33-3)"), Min(0)] public int startCount;
        [Tooltip("선반 · 팔레트가 담는 상자 수. 0 = 상자 없음")] public int capacity;
        [Tooltip("선반 색 = 받는 회사 (M30-1). 비우면 색 없음")] public CompanyDefinition company;
        [Tooltip("놓을 프리팹 (M31-2에서 채움)")] public GameObject prefab;
        public Sprite icon;

        /// <summary>몸체가 차지하는 배치 칸 수 (색인 — 진짜 값은 body m).</summary>
        public Vector2Int Cells => new(Mathf.Max(1, Mathf.RoundToInt(body.x / Cell)), Mathf.Max(1, Mathf.RoundToInt(body.y / Cell))); 
    }

    /// <summary>
    /// 오브젝트 목록 (M31-1, GameDatabase.Objects). 기능 오브젝트(선반 · 팔레트 · 사무실 · 휴게실) + 꾸미기(M31-6).
    /// 크기 · 가격 · 해금 레벨 · 최대 개수는 `임시` (GDD 4.4).
    /// </summary>
    [CreateAssetMenu(menuName = "APC/Data/Object Catalog", fileName = "ObjectCatalog")]
    public sealed class ObjectCatalog : ScriptableObject
    {
        [SerializeField, Tooltip("배치 가능한 물건 목록 — 한 줄 = 물건 하나 (크기 · 가격 · 해금 레벨 · 최대 개수 `임시`)")] List<ObjectDefinition> objects = new();

        public IReadOnlyList<ObjectDefinition> Objects => objects;

        /// <summary>id로 찾는다. 없으면 null.</summary>
        public ObjectDefinition Get(string id)
        {
            foreach (var definition in objects)
            {
                if (definition.id == id) return definition;
            }
            return null;
        }

        void OnValidate()
        {
            var seen = new HashSet<string>();
            foreach (var definition in objects)
            {
                if (string.IsNullOrEmpty(definition.id)) GameLog.Warn($"[ObjectCatalog] id가 빈 오브젝트: {definition.displayName}", this);
                else if (!seen.Add(definition.id)) GameLog.Warn($"[ObjectCatalog] id 중복: {definition.id}", this);
                if (definition.body.x < ObjectDefinition.Cell || definition.body.y < ObjectDefinition.Cell) GameLog.Warn($"[ObjectCatalog] {definition.id}: 크기 {definition.body}m가 한 칸(0.5m)보다 작음", this);
                if (definition.kind == ObjectKind.Decor && definition.required) GameLog.Warn($"[ObjectCatalog] {definition.id}: 꾸미기는 필수일 수 없음", this);
            }
        }
    }
}
