using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
#if APC_FIREBASE
using Firebase;
using Firebase.Auth;
using Firebase.Firestore;
#endif

namespace APC.Server
{
    /// <summary>
    /// Firebase 구현 (서브, 2026-12-04). Auth 익명 로그인 + 서버 시각. 세이브는 <see cref="FirebaseSaveDao"/>(2026-12-10 분리 — 뒤끝과 같은 구조 · 컬럼).
    /// 문서 `users/{uid}` 하나: 세이브 컬럼(<see cref="SaveColumns"/>) + `serverTime`(서버 시각 받기용).
    /// 서버에만 저장하는 정책이라 Firestore 로컬 캐시(오프라인 저장)를 끈다.
    /// SDK(com.google.firebase.app · auth · firestore tgz)를 넣고 Scripting Define Symbols에 `APC_FIREBASE`가 있어야 컴파일된다.
    /// 콘솔: Authentication 익명 사용 설정, Firestore 규칙 `users/{uid}`는 본인만 읽기 · 쓰기.
    /// </summary>
    public sealed class FirebaseServer : IGameServer
    {
        public ServerProvider Provider => ServerProvider.Firebase;

        public IMetricsSender Metrics { get; } = new FirebaseMetrics(); // SDK 없으면 아무것도 안 함

#if APC_FIREBASE
        const string Collection = "users";
        const int TimeoutMs = 10000;

        string uid;
        public string UserId => uid;

        public ISaveDao Save { get; }

        public FirebaseServer() => Save = new FirebaseSaveDao(() => MyDoc);

        DocumentReference MyDoc => FirebaseFirestore.DefaultInstance.Collection(Collection).Document(uid);

        public async Task<bool> InitializeAsync()
        {
            try
            {
                var status = await FirebaseApp.CheckAndFixDependenciesAsync();
                if (status != DependencyStatus.Available)
                {
                    Debug.LogError("[Server] Firebase 초기화 실패 : " + status);
                    return false;
                }
                FirebaseFirestore.DefaultInstance.Settings.PersistenceEnabled = false; // 서버에만 — 오프라인 캐시 안 씀 (첫 사용 전에 설정)
                GameLog.Info("[Server] Firebase 초기화 성공");
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError("[Server] Firebase 초기화 실패 : " + e.Message);
                return false;
            }
        }

        public async Task<bool> LoginAsync()
        {
            try
            {
                var auth = FirebaseAuth.DefaultInstance;
                if (auth.CurrentUser == null) // 기기에 남은 익명 계정이 있으면 그대로 쓴다
                {
                    if (!await WithTimeout(auth.SignInAnonymouslyAsync())) return Fail("Firebase 익명 로그인 시간 초과", false);
                }
                uid = auth.CurrentUser?.UserId;
                if (string.IsNullOrEmpty(uid)) return Fail("Firebase 익명 로그인 실패 : 사용자 없음", false);
                GameLog.Info("[Server] Firebase 익명 로그인 성공 : " + uid);
                return true;
            }
            catch (Exception e)
            {
                return Fail("Firebase 익명 로그인 실패 : " + Inner(e), false);
            }
        }

        /// <summary>Firestore에는 시각만 묻는 API가 없어 내 문서에 서버 시각을 쓰고 다시 읽는다 (쓰기 1 + 읽기 1).</summary>
        public async Task<(bool ok, long unixMs)> GetServerTimeAsync()
        {
            if (string.IsNullOrEmpty(uid)) return (false, 0L);
            try
            {
                var write = MyDoc.SetAsync(new Dictionary<string, object> { { "serverTime", FieldValue.ServerTimestamp } }, SetOptions.MergeAll);
                if (!await WithTimeout(write)) return (false, 0L);
                var read = MyDoc.GetSnapshotAsync(Source.Server);
                if (!await WithTimeout(read)) return (false, 0L);
                if (!read.Result.TryGetValue("serverTime", out Timestamp time)) return (false, 0L);
                return (true, time.ToDateTimeOffset().ToUnixTimeMilliseconds());
            }
            catch (Exception e)
            {
                GameLog.Warn("[Server] Firebase 서버 시각 받기 실패 : " + Inner(e));
                return (false, 0L);
            }
        }

        /// <summary>task가 제한 시간 안에 끝나면 true (실패면 예외를 그대로 던진다).</summary>
        internal static async Task<bool> WithTimeout(Task task)
        {
            if (await Task.WhenAny(task, Task.Delay(TimeoutMs)) != task) return false;
            await task; // 예외 전달
            return true;
        }

        internal static string Inner(Exception e) => (e is AggregateException a && a.InnerException != null ? a.InnerException : e).Message;

        internal static T Fail<T>(string message, T value)
        {
            Debug.LogError("[Server] " + message);
            return value;
        }
#else
        public string UserId => null;
        public ISaveDao Save { get; } = new NoSdkSaveDao();

        public Task<bool> InitializeAsync()
        {
            Debug.LogError("[Server] Firebase SDK가 없다 — SDK를 넣고 Scripting Define Symbols에 APC_FIREBASE를 추가할 것");
            return Task.FromResult(false);
        }

        public Task<bool> LoginAsync() => Task.FromResult(false);
        public Task<(bool ok, long unixMs)> GetServerTimeAsync() => Task.FromResult((false, 0L));

        sealed class NoSdkSaveDao : ISaveDao
        {
            public Task<SaveLoadResult> LoadSaveAsync() => Task.FromResult(SaveLoadResult.Failed);
            public Task<bool> WriteSaveAsync(string json, bool sync) => Task.FromResult(false);
            public Task<bool> DeleteSaveAsync() => Task.FromResult(false);
        }
#endif
    }
}
