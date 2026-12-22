using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BackEnd;
using UnityEngine;

namespace APC.Server
{
    /// <summary>
    /// 뒤끝 Base 세이브 DAO (2026-12-10 BackendServer에서 분리). 세이브는 게임 정보 테이블 `Save`(개인 테이블)의 행 하나 — 테이블은 뒤끝 콘솔에서 만들어야 한다.
    /// 컬럼 규칙(나누기 · 합치기 · 바이트 로그)은 <see cref="SaveColumns"/> — Firebase(<see cref="FirebaseSaveDao"/>)와 같다. 쓸 때는 지난번과 달라진 컬럼만 보낸다.
    /// 정기 저장(파트 변경 · 배치)의 Update는 비동기, 백그라운드 · 종료 저장과 Load · Insert · Delete는 동기 (2026-12-10).
    /// </summary>
    public sealed class BackendSaveDao : ISaveDao
    {
        const string Table = "Save"; // 콘솔 테이블 이름 그대로 (대소문자 구분)

        string rowInDate; // 내 세이브 행 (Load · Insert에서 알게 됨). null = 아직 없음
        readonly Dictionary<string, object> written = new(); // 서버에 있는 컬럼 값 (바뀐 것만 보내려고)

        public Task<SaveLoadResult> LoadSaveAsync()
        {
            var bro = Backend.PlayerData.GetMyData(Table);
            if (!bro.IsSuccess())
            {
                Debug.LogError($"[Server] 뒤끝 세이브 읽기 실패 — 콘솔에 개인 테이블 '{Table}'이 있는지 확인 : {bro}");
                return Task.FromResult(SaveLoadResult.Failed);
            }
            try
            {
                var rows = bro.FlattenRows();
                if (rows == null || rows.Count == 0)
                {
                    rowInDate = null;
                    written.Clear();
                    return Task.FromResult(new SaveLoadResult(true, null)); // 세이브 없음
                }
                var row = rows[0];
                rowInDate = row["inDate"].ToString();
                var values = new Dictionary<string, object>();
                foreach (var column in SaveColumns.AllColumns)
                    if (row.ContainsKey(column)) values[column] = row[column].ToString();
                return Task.FromResult(new SaveLoadResult(true, SaveColumns.Merge(values, written)));
            }
            catch (Exception e)
            {
                Debug.LogError("[Server] 뒤끝 세이브 응답을 읽지 못함 : " + e.Message);
                return Task.FromResult(SaveLoadResult.Failed);
            }
        }

        public async Task<bool> WriteSaveAsync(string json, bool sync)
        {
            Dictionary<string, object> values;
            try { values = SaveColumns.Split(json); }
            catch (Exception e)
            {
                GameLog.Warn("[Server] 세이브 JSON을 읽지 못함 : " + e.Message);
                return false;
            }

            var insert = rowInDate == null;
            var sent = SaveColumns.Changed(values, written, !insert);
            if (!insert && sent.Count == 0) return true;

            var param = new Param();
            foreach (var (column, value) in sent)
            {
                if (value is int i) param.Add(column, i);
                else param.Add(column, (string)value);
            }

            BackendReturnObject bro;
            if (insert)
            {
                bro = Backend.PlayerData.InsertData(Table, param); // 처음 한 번뿐이라 동기 (rowInDate를 바로 알아야 함)
                if (bro.IsSuccess()) rowInDate = bro.GetInDate();
            }
            else if (sync)
            {
                bro = Backend.PlayerData.UpdateMyData(Table, rowInDate, param);
            }
            else
            {
                // 콜백 스레드가 어디든, await 뒤는 부른 쪽(메인 스레드) 문맥으로 돌아온다
                // shortcut: 비동기 Update가 날아가는 중에 종료 sync 저장이 먼저 닿으면 옛 값이 나중에 덮을 수 있음 (ms 단위 틈). 문제 되면 쓰기를 한 줄로 세운다
                var done = new TaskCompletionSource<BackendReturnObject>();
                Backend.PlayerData.UpdateMyData(Table, rowInDate, param, callback => done.TrySetResult(callback));
                bro = await done.Task;
            }
            if (!bro.IsSuccess())
            {
                GameLog.Warn("[Server] 뒤끝 세이브 쓰기 실패 : " + bro);
                return false;
            }
            foreach (var (column, value) in values) written[column] = value;
            SaveColumns.LogSent(insert ? "Insert" : sync ? "Update" : "Update(비동기)", sent, json);
            return true;
        }

        public Task<bool> DeleteSaveAsync()
        {
            // 접속 직후 예약 삭제는 Load 전에 오므로 행을 먼저 찾는다 (안 찾으면 지운 셈 치고 옛 세이브가 되살아남)
            if (rowInDate == null && !LoadSaveAsync().Result.Ok) return Task.FromResult(false);
            if (rowInDate == null) return Task.FromResult(true); // 서버에 세이브 없음
            var bro = Backend.PlayerData.DeleteMyData(Table, rowInDate);
            if (bro.IsSuccess()) { rowInDate = null; written.Clear(); }
            else GameLog.Warn("[Server] 뒤끝 세이브 지우기 실패 : " + bro);
            return Task.FromResult(bro.IsSuccess());
        }
    }
}
