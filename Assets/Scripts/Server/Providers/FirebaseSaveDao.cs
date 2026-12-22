#if APC_FIREBASE
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Firebase.Firestore;
using UnityEngine;

namespace APC.Server
{
    /// <summary>
    /// Firebase 세이브 DAO (2026-12-10, FirebaseServer에서 분리 — 뒤끝 <see cref="BackendSaveDao"/>와 같은 구조).
    /// 세이브 = Firestore 문서 `users/{uid}` 하나, 필드 = 뒤끝 `Save` 테이블과 같은 컬럼(<see cref="SaveColumns"/>). 쓸 때는 지난번과 달라진 필드만 merge로 보낸다.
    /// 옛 문서(`data` 한 칸 + `savedAt` 타임스탬프)도 읽는다 — 다음 저장이 컬럼으로 나눠 씀 (옛 필드는 지우지 않음, 뒤끝과 같음).
    /// 서버에만 저장하는 정책이라 읽기는 Source.Server — 오프라인이면 실패.
    /// </summary>
    public sealed class FirebaseSaveDao : ISaveDao
    {
        readonly Func<DocumentReference> doc; // 로그인 뒤 uid가 정해지므로 부를 때마다 받는다

        bool exists; // 서버에 내 문서가 있음 (Load · 쓰기에서 알게 됨)
        readonly Dictionary<string, object> written = new(); // 서버에 있는 컬럼 값 (바뀐 것만 보내려고)

        public FirebaseSaveDao(Func<DocumentReference> doc) => this.doc = doc;

        public async Task<SaveLoadResult> LoadSaveAsync()
        {
            try
            {
                var task = doc().GetSnapshotAsync(Source.Server);
                if (!await FirebaseServer.WithTimeout(task)) return FirebaseServer.Fail("Firebase 세이브 읽기 시간 초과", SaveLoadResult.Failed);
                var snapshot = task.Result;
                exists = snapshot.Exists;
                if (!exists)
                {
                    written.Clear();
                    return new SaveLoadResult(true, null); // 세이브 없음
                }
                return new SaveLoadResult(true, SaveColumns.Merge(snapshot.ToDictionary(), written));
            }
            catch (Exception e)
            {
                return FirebaseServer.Fail("Firebase 세이브 읽기 실패 — Firestore 생성 · 규칙 확인 : " + FirebaseServer.Inner(e), SaveLoadResult.Failed);
            }
        }

        public async Task<bool> WriteSaveAsync(string json, bool sync) // sync 무시 — Firestore는 동기 API가 없다
        {
            Dictionary<string, object> values;
            try { values = SaveColumns.Split(json); }
            catch (Exception e)
            {
                GameLog.Warn("[Server] 세이브 JSON을 읽지 못함 : " + e.Message);
                return false;
            }

            var insert = !exists; // 옛 문서(컬럼 없음)는 written이 비어 있어 어차피 전부 보낸다
            var sent = SaveColumns.Changed(values, written, !insert);
            if (!insert && sent.Count == 0) return true;
            try
            {
                if (!await FirebaseServer.WithTimeout(doc().SetAsync(sent, SetOptions.MergeAll)))
                {
                    GameLog.Warn("[Server] Firebase 세이브 쓰기 시간 초과");
                    return false;
                }
            }
            catch (Exception e)
            {
                GameLog.Warn("[Server] Firebase 세이브 쓰기 실패 : " + FirebaseServer.Inner(e));
                return false;
            }
            exists = true;
            foreach (var (column, value) in values) written[column] = value;
            SaveColumns.LogSent(insert ? "Insert" : "Update", sent, json);
            return true;
        }

        public async Task<bool> DeleteSaveAsync()
        {
            try
            {
                if (!await FirebaseServer.WithTimeout(doc().DeleteAsync()))
                {
                    GameLog.Warn("[Server] Firebase 세이브 지우기 시간 초과");
                    return false;
                }
                exists = false;
                written.Clear();
                return true;
            }
            catch (Exception e)
            {
                GameLog.Warn("[Server] Firebase 세이브 지우기 실패 : " + FirebaseServer.Inner(e));
                return false;
            }
        }
    }
}
#endif
