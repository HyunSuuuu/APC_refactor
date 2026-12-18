using System;
using UnityEngine;

namespace APC.Data
{
    /// <summary>
    /// 세이브 한 덩어리 (2026-12-15 최종 스키마) = 로컬 파일 JSON. 네 표의 칼럼은 `Assets/Data/Schema/{User · Region · Staff · Module}.csv`가 원본이고
    /// `{이름}Dto`는 CsvRowCodeGen이 만든다 — 칼럼을 더하면 DTO · 서버 컬럼(<see cref="Server.SaveColumns"/>)은 자동, 값을 채우고 되살리는 곳(`GameSave`)만 손으로 더한다.
    /// 이 파일에는 표가 아닌 것만: 묶음과 목록 칼럼(JSON 배열)의 원소.
    /// </summary>
    [Serializable]
    public sealed class SaveDto
    {
        public UserDto user;
        public RegionDto region;
        public StaffDto[] staff;
        public ModuleDto[] modules;
    }

    /// <summary>알바 상태 — 오늘 근무. 숫자 고정 (세이브에 들어감).</summary>
    public enum StaffDayState { NotWorked = 0, Worked = 1, Tomorrow = 2 } // 일급은 하루 끝에 '오늘 일한' 알바만 (실시간 일급으로 바뀌면 Worked는 필요 없음)

    /// <summary>User.candidates 원소: 고용 대기 지원자.</summary>
    [Serializable]
    public sealed class CandidateDto
    {
        public StaffRole role;
        public int strength, accuracy, moveSpeed, stressMax;
        public Personality[] personalities;
        public bool costume, free, hired;
    }

    /// <summary>Region.belts: 벨트 + 합류 · 분리 지점.</summary>
    [Serializable]
    public sealed class BeltsDto
    {
        public BeltDto[] belts;
        public JunctionDto[] junctions; // M40-7
    }

    [Serializable]
    public sealed class BeltDto
    {
        public Vector3[] points;
        public Vector3 start; // 하차 팔레트 자리 (불러올 때 가장 가까운 것)
        public Vector3 end;   // 스캔 작업대 자리
        public int cost;      // 게이트 값 포함
        public float[] gates;
        public int startNode; // 합류 · 분리 지점 번호 + 1 (0 = 하차 팔레트, M40-7)
        public int endNode;   // 0 = 스캔 작업대
    }

    [Serializable]
    public sealed class JunctionDto
    {
        public Vector3 position;
        public int cost;
    }

    /// <summary>Region.inventory 원소: 보관함 오브젝트 (종류 + 단계별 개수).</summary>
    [Serializable]
    public sealed class StoredObjectDto
    {
        public string id; // ObjectCatalog id
        public int stage;
        public int count;
    }

    /// <summary>Module.objects 원소: 그 모듈에 놓인 오브젝트.</summary>
    [Serializable]
    public sealed class PlacedObjectDto
    {
        public string id;        // ObjectCatalog id
        public Vector3 position; // 월드 좌표 (R4-4). world = false인 옛 세이브는 모듈 Content 기준
        public float yaw;        // 월드 (옛: Content 기준)
        public int stage;
        public bool world;       // R4-4 (2026-12-18): true = position · yaw가 월드. 옛 세이브(필드 없음 = false)는 불러올 때 Content 기준으로 읽는다
    }
}
