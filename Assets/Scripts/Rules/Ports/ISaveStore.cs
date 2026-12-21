using System;
using System.Threading.Tasks;

namespace APC.Rules
{
    /// <summary>
    /// 세이브 저장소 (R5-2). 로컬 파일이 원본이고, 연결돼 있으면 서버에도 올린다.
    /// 게임(`GameSave`)은 이것만 보고, 구현(`APC.Server.ServerService`)은 Services 층에 있다.
    /// </summary>
    public interface ISaveStore
    {
        /// <summary>로컬 세이브 JSON. null = 세이브 없음 → 새 게임.</summary>
        string LocalSave { get; }

        /// <summary>서버에 연결돼 있으면 로그인한 계정 ID, 아니면 null.</summary>
        string UserId { get; }

        /// <summary>서버 세이브가 로컬보다 새로워 로컬을 바꿨다 — 씬을 다시 열어 그 세이브로 시작한다.</summary>
        event Action ServerSaveNewer;

        /// <summary>로컬에 (동기) 쓰고, 연결돼 있으면 서버에도 올린다. Task = 서버 쓰기까지 끝남.</summary>
        Task Write(string json, bool reconnect, bool sync);

        /// <summary>읽을 수 없는 옛 세이브를 덮어쓰기 전에 남긴다.</summary>
        void BackupLocal();

        /// <summary>로컬은 바로, 서버는 연결돼 있으면 지금 · 아니면 다음 연결 때 지운다.</summary>
        void Delete();
    }
}
