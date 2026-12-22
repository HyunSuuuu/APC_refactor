using System;
using System.Globalization;
using System.Threading.Tasks;
using BackEnd;
using UnityEngine;

namespace APC.Server
{
    /// <summary>
    /// 뒤끝 Base 구현 (메인). 키는 SDK의 TheBackendSettings(Resources)에서 읽는다.
    /// 초기화 · 게스트 로그인 · 서버 시각만 맡고, 세이브는 <see cref="BackendSaveDao"/>(2026-12-10 분리).
    /// 지금은 전부 동기 호출이라 부르는 동안 잠깐 멈춘다 (프로토타입. 나중에 비동기 · SendQueue로).
    /// </summary>
    public sealed class BackendServer : IGameServer
    {
        public ISaveDao Save { get; } = new BackendSaveDao();

        public IMetricsSender Metrics { get; } = new BackendMetrics();

        public ServerProvider Provider => ServerProvider.Backend;
        public string UserId => Backend.UserInDate;

        public Task<bool> InitializeAsync()
        {
            var bro = Backend.Initialize();
            if (bro.IsSuccess()) GameLog.Info("[Server] 뒤끝 초기화 성공 : " + bro);   // 성공 시 statusCode 204
            else Debug.LogError("[Server] 뒤끝 초기화 실패 : " + bro);              // 실패 시 statusCode 400대
            return Task.FromResult(bro.IsSuccess());
        }

        public Task<bool> LoginAsync()
        {
            var bro = Backend.BMember.GuestLogin("APC guest");
            // 콘솔에서 게스트 계정이 지워졌는데 기기에 옛 게스트 정보가 남은 경우(401 bad customId)만 — 지우고 새로 만든다.
            // 다른 401(해시키 · 인증 · 장애)에 지우면 기존 계정과 서버 세이브를 영영 잃으므로 메시지로 좁힌다
            if (!bro.IsSuccess() && bro.GetStatusCode() == "401"
                && (bro.GetMessage() ?? "").IndexOf("customId", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                GameLog.Warn("[Server] 뒤끝 게스트 로그인 실패, 기기 게스트 정보를 지우고 다시 시도 : " + bro);
                Backend.BMember.DeleteGuestInfo();
                bro = Backend.BMember.GuestLogin("APC guest");
            }
            if (bro.IsSuccess()) GameLog.Info($"[Server] 뒤끝 게스트 로그인 성공 ({bro.GetStatusCode()}) : {Backend.UserInDate}"); // 200 기존 · 201 새 계정
            else Debug.LogError("[Server] 뒤끝 게스트 로그인 실패 : " + bro);
            return Task.FromResult(bro.IsSuccess());
        }

        public Task<(bool ok, long unixMs)> GetServerTimeAsync()
        {
            if (!Backend.IsInitialized) return Task.FromResult((false, 0L));
            var bro = Backend.Utils.GetServerTime(); // {"utcTime":"2026-12-04T01:39:08.174Z"} — ms 단위
            if (bro.IsSuccess())
            {
                try
                {
                    var text = bro.GetReturnValuetoJSON()["utcTime"].ToString();
                    var time = DateTimeOffset.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);
                    return Task.FromResult((true, time.ToUnixTimeMilliseconds()));
                }
                catch (Exception e)
                {
                    GameLog.Warn("[Server] 뒤끝 서버 시각을 읽지 못함 : " + e.Message);
                    return Task.FromResult((false, 0L));
                }
            }
            GameLog.Warn("[Server] 뒤끝 서버 시각 받기 실패 : " + bro);
            return Task.FromResult((false, 0L));
        }
    }
}
