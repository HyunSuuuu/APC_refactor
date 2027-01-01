using System.Collections.Generic;
using APC.Data;
using APC.Server;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace APC.EditorTools
{
    /// <summary>
    /// 서버 세이브 컬럼 자가 점검 (2026-12-10): 견본 세이브(`SaveDto`)를 컬럼으로 나눈 뒤 서버가 돌려주는 꼴로 바꿔 다시 합쳐 원래 JSON과 같은지 본다.
    /// 뒤끝 = 값이 전부 글자, Firestore = 숫자가 long. 두 경우 다 본다.
    /// </summary>
    static class SaveColumnsSelfTest
    {
        [MenuItem("APC/Server/세이브 컬럼 자가 점검")]
        static void Run()
        {
            var json = JsonUtility.ToJson(new SaveDto
            {
                user = new UserDto { uid = "u", remaining = 41.5f, truckStages = new[] { 1, 2 }, guides = new[] { "a,b" }, version = 7, savedAt = "2026-12-15 11:00:23", candidates = new[] { new CandidateDto { strength = 3, hired = true } } },
                region = new RegionDto { level = 3, cash = -120, inventory = new[] { new StoredObjectDto { id = "Sofa", stage = 2, count = 1 } } },
                staff = new[] { new StaffDto { id = 1, role = StaffRole.Scan, costume = true, currentStress = 12.5f } },
                modules = new[] { new ModuleDto { id = "Store2", col = 4, row = 2, yaw = 90, placed = true, objects = new[] { new PlacedObjectDto { id = "ShelfBrown", position = new Vector3(0.5f, 0f, -1f), yaw = 90f, stage = 2 } } } },
            });
            var original = JObject.Parse(json);
            var values = SaveColumns.Split(json);

            foreach (var (name, asServer) in new (string, System.Func<object, object>)[]
            {
                ("뒤끝(글자)", v => v is int i ? i.ToString() : v),
                ("Firestore(long)", v => v is int i ? (long)i : v),
            })
            {
                var row = new Dictionary<string, object>();
                foreach (var (column, value) in values) row[column] = asServer(value);
                var written = new Dictionary<string, object>();
                var back = JObject.Parse(SaveColumns.Merge(row, written));
                if (!JToken.DeepEquals(original, back)) { Debug.LogError($"[세이브 컬럼] 자가 점검 실패 ({name}) — 합친 JSON이 원래와 다름"); return; }
                if (SaveColumns.Changed(values, written, true).Count != 0) { Debug.LogError($"[세이브 컬럼] 자가 점검 실패 ({name}) — 읽은 직후인데 바뀐 컬럼이 있음"); return; }
            }
            Debug.Log($"[세이브 컬럼] 자가 점검 통과 — 컬럼 {values.Count}개, 나누기 → 합치기 왕복 같음 · 읽은 직후 보낼 것 없음 (뒤끝 · Firestore)");
        }
    }
}
