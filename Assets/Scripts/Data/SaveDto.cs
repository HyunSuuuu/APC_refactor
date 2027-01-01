using System;
using UnityEngine;

namespace APC.Data
{
    /// <summary>
    /// 세이브 한 덩어리 (2026-12-15 최종 스키마) = 로컬 파일 JSON. 네 표의 칼럼은 `Assets/Data/Schema/{User · Region · Staff · Module}.csv`가 원본이고
    /// `{이름}Dto`는 CsvRowCodeGen이 만든다 — 칼럼을 더하면 DTO · 서버 컬럼(`Server.SaveColumns`)은 자동, 값을 채우고 되살리는 곳(`GameSave`)만 손으로 더한다.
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

    /// <summary>User.candidates 원소: 고용 대기 지원자.</summary>
    [Serializable]
    public sealed class CandidateDto
    {
        public int strength, accuracy, moveSpeed, stressMax;
        public Personality[] personalities;
        public bool costume, hired;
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
