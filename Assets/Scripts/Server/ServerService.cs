using System;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;

namespace APC.Server
{
    /// <summary>
    /// 세이브 저장소 + 서버 동기화 싱글톤 (로컬 우선, 2026-12-09). 씬에 두지 않는다 — Play 시작 시(씬 로드 전) 스스로 1개 만들고 DontDestroyOnLoad로 유지한다.
    /// 세이브는 항상 로컬 파일(`persistentDataPath/save_local.json`)이 원본이다 — 서버가 없어도 게임은 로컬로 시작 · 저장한다.
    /// 서버(ServerConfig에서 고른 구현)는 뒤에서 초기화 → 로그인 → 서버 세이브와 savedAt 비교:
    ///   로컬이 더 새것(또는 서버에 없음) → 서버에 올림 / 서버가 더 새것(재설치 · 다른 기기) → 로컬에 받고 OnServerSaveNewer로 씬을 다시 연다.
    /// 저장(WriteSave)은 로컬에 바로 쓰고, 연결돼 있으면 서버에도 올린다. 연결이 안 돼 있으면 다시 연결을 시도한다 (파트가 바뀔 때만 — 종료 직전엔 안 함).
    /// 게임 코드는 SDK를 직접 부르지 않고 여기(WriteSave · DeleteSave · LocalSave)나 ServerService.Server로만 접근한다.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class ServerService : MonoBehaviour
    {
        static ServerService instance;

        /// <summary>지금 쓰는 서버 구현. 고른 구현이 없으면 null.</summary>
        public static IGameServer Server { get; private set; }

        /// <summary>초기화가 성공했는지.</summary>
        public static bool IsInitialized { get; private set; }

        /// <summary>서버와 연결돼 세이브를 주고받을 수 있는지 (로그인 + 서버 세이브 비교까지 끝남).</summary>
        public static bool IsOnline { get; private set; }

        /// <summary>마지막 연결 시도가 실패했는지 (첫 연결 중에는 false — 오프라인 표시가 잠깐 깜빡이지 않게).</summary>
        public static bool IsOffline { get; private set; }

        /// <summary>로컬 세이브 JSON (시작할 때 파일에서 읽고, 쓸 때마다 갱신). null = 세이브 없음 → 새 게임.</summary>
        public static string LocalSave { get; private set; }

        /// <summary>IsOffline이 바뀔 때 (인자 = 새 값). 오프라인 표시용.</summary>
        public static event Action<bool> OnOfflineChanged;

        /// <summary>서버 세이브가 로컬보다 새로워 로컬을 바꿨다 — GameSave가 씬을 다시 열어 그 세이브로 시작한다.</summary>
        public static event Action OnServerSaveNewer;

        static bool connecting;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            instance = null;
            Server = null;
            IsInitialized = false;
            IsOnline = false;
            IsOffline = false;
            LocalSave = null;
            OnOfflineChanged = null;
            OnServerSaveNewer = null;
            connecting = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Bootstrap()
        {
            if (instance != null) return;
            var go = new GameObject(nameof(ServerService));
            DontDestroyOnLoad(go);
            go.AddComponent<ServerService>();
        }

        static IGameServer Create(ServerProvider provider) => provider switch
        {
            ServerProvider.Backend => new BackendServer(),
            ServerProvider.Firebase => new FirebaseServer(),
            _ => null, // SelfHosted — 아직 없음
        };

        void Awake()
        {
            // 씬에 실수로 하나 더 놓였을 때 중복 제거
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;

            LocalSave = ReadLocal(); // 동기 — 씬의 GameSave.Start보다 먼저

            var provider = ServerConfig.LoadProvider();
            Server = Create(provider);
            if (Server == null)
            {
                Debug.LogError($"[Server] {provider} 구현이 아직 없다 — ServerConfig에서 다른 서버를 고를 것 (게임은 로컬로만 저장)");
                SetOnline(false);
                return;
            }
            Connect();
        }

        /// <summary>초기화 → 로그인 → 서버 세이브와 맞추기. 실패하면 오프라인으로 두고 다음 저장 때 다시 시도한다.</summary>
        static async void Connect()
        {
            if (connecting || IsOnline || Server == null) return;
            connecting = true;
            try
            {
                if (!IsInitialized)
                {
                    IsInitialized = await Server.InitializeAsync();
                    if (instance == null) return; // 도중에 Play가 멈춤
                    if (!IsInitialized)
                    {
                        Offline("서버 초기화 실패");
                        return;
                    }
                }
                var loggedIn = await Server.LoginAsync();
                if (instance == null) return;
                if (!loggedIn)
                {
                    Offline("로그인 실패");
                    return;
                }

                // 지난번에 못 지운 서버 세이브 (오프라인에서 [세이브 지우고 다시 시작])
                if (PlayerPrefs.GetInt(DeletePendingKey, 0) == 1)
                {
                    if (!await Server.Save.DeleteSaveAsync())
                    {
                        Offline("서버 세이브 지우기 실패");
                        return;
                    }
                    PlayerPrefs.DeleteKey(DeletePendingKey);
                    Debug.Log("[Server] 미뤄 둔 서버 세이브 지우기 완료");
                }

                var result = await Server.Save.LoadSaveAsync();
                if (instance == null) return;
                if (!result.Ok)
                {
                    Offline("세이브 불러오기 실패");
                    return;
                }

                var local = LocalSave;
                var localAt = SavedAt(local);
                var serverAt = SavedAt(result.Json);
                SetOnline(true);
                if (result.Json != null && string.CompareOrdinal(serverAt, localAt) > 0)
                {
                    // 서버가 더 새것 (재설치 · 다른 기기) — 로컬을 바꾸고 씬을 다시 연다
                    Debug.Log($"[Server] 서버 세이브가 더 새것 ({serverAt} > {(localAt.Length > 0 ? localAt : "로컬 없음")}) — 받아서 다시 시작");
                    WriteLocal(result.Json);
                    OnServerSaveNewer?.Invoke();
                }
                else if (local != null && localAt != serverAt)
                {
                    Debug.Log($"[Server] 로컬 세이브가 더 새것 ({localAt} > {(serverAt.Length > 0 ? serverAt : "서버 없음")}) — 서버에 올림");
                    await Upload(local, false);
                }
                else
                {
                    Debug.Log($"[Server] 서버와 로컬 세이브가 같음 ({(localAt.Length > 0 ? localAt : "둘 다 없음")})");
                }
            }
            catch (Exception e)
            {
                Offline("연결 중 예외 : " + e.Message);
            }
            finally
            {
                connecting = false;
            }
        }

        static void Offline(string reason)
        {
            Debug.LogWarning($"[Server] 오프라인 — {reason}. 로컬에만 저장하고 다음 저장 때 다시 연결");
            SetOnline(false);
        }

        static void SetOnline(bool online)
        {
            IsOnline = online;
            if (online) Metrics.Flush(); // 연결 전에 모아 둔 지표
            if (IsOffline == !online) return;
            IsOffline = !online;
            OnOfflineChanged?.Invoke(IsOffline);
        }

        /// <summary>세이브 JSON의 user.savedAt ("yyyy-MM-dd HH:mm:ss" — 글자 순서 = 시간 순서). 없으면 "".</summary>
        static string SavedAt(string json)
        {
            if (string.IsNullOrEmpty(json)) return "";
            try
            {
                return JsonUtility.FromJson<SavedAtOnly>(json)?.user?.savedAt ?? "";
            }
            catch (Exception)
            {
                return "";
            }
        }

        [Serializable]
        sealed class SavedAtOnly
        {
            public User user;

            [Serializable]
            public sealed class User { public string savedAt; }
        }

        const string DeletePendingKey = "save_delete_pending";

        static string LocalPath => Path.Combine(Application.persistentDataPath, "save_local.json");

        /// <summary>로컬 우선으로 바꾸기 전(2026-12-08)의 "서버에 못 올린 세이브" 파일. 로컬 파일이 없으면 이걸 로컬 세이브로 옮긴다.</summary>
        static string LegacyPendingPath => Path.Combine(Application.persistentDataPath, "save_pending.json");

        static string ReadLocal()
        {
            try
            {
                if (!File.Exists(LocalPath) && File.Exists(LegacyPendingPath)) File.Move(LegacyPendingPath, LocalPath);
                return File.Exists(LocalPath) ? File.ReadAllText(LocalPath) : null;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Server] 로컬 세이브 읽기 실패 : " + e.Message);
                return null;
            }
        }

        /// <summary>읽을 수 없는 옛 버전 세이브를 덮어쓰기 전에 `save_local.old.json`으로 남긴다 (지난 것은 덮어씀).</summary>
        public static void BackupLocal()
        {
            try
            {
                if (File.Exists(LocalPath)) File.Copy(LocalPath, Path.ChangeExtension(LocalPath, ".old.json"), true);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Server] 옛 세이브 남기기 실패 : " + e.Message);
            }
        }

        /// <summary>동기로 쓴다 — 종료 · 백그라운드 직전에도 끝난다. 임시 파일에 쓰고 바꿔 넣어 도중에 꺼져도 깨진 파일이 남지 않게.</summary>
        static void WriteLocal(string json)
        {
            LocalSave = json;
            try
            {
                var tmp = LocalPath + ".tmp";
                File.WriteAllText(tmp, json);
                if (File.Exists(LocalPath)) File.Replace(tmp, LocalPath, null);
                else File.Move(tmp, LocalPath);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Server] 로컬 세이브 쓰기 실패 : " + e.Message);
            }
        }

        static async Task Upload(string json, bool sync)
        {
            if (await Server.Save.WriteSaveAsync(json, sync)) return;
            Offline("세이브 올리기 실패");
        }

        /// <summary>
        /// 세이브를 로컬 파일에 (동기) 쓰고, 연결돼 있으면 서버에도 올린다.
        /// reconnect = 연결이 안 돼 있으면 다시 연결을 시도 (연결되면 savedAt 비교로 지금 세이브를 올린다). 종료 · 백그라운드 직전엔 false — 뒤끝 초기화가 동기라 멈출 수 있음.
        /// </summary>
        /// 돌려주는 Task = 서버 쓰기까지 끝남 (게임 종료 버튼이 기다린다). 보통은 기다리지 않고 버린다.
        /// sync = 서버 쓰기를 동기로 (백그라운드 · 종료 직전 — 비동기면 프로세스가 먼저 죽을 수 있음)
        public static Task WriteSave(string json, bool reconnect, bool sync)
        {
            WriteLocal(json);
            if (IsOnline && Server != null) return Upload(json, sync);
            if (reconnect) Connect();
            return Task.CompletedTask;
        }

        /// <summary>세이브를 지운다 (디버그 [세이브 지우고 다시 시작]). 로컬은 바로, 서버는 연결돼 있으면 지금 · 아니면 다음 연결 때.</summary>
        public static async void DeleteSave()
        {
            LocalSave = null; // 바로 다시 여는 씬이 옛 세이브를 읽지 않게 먼저
            try
            {
                if (File.Exists(LocalPath)) File.Delete(LocalPath);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Server] 로컬 세이브 지우기 실패 : " + e.Message);
            }
            PlayerPrefs.SetInt(DeletePendingKey, 1);
            PlayerPrefs.Save();
            if (!IsOnline || Server == null)
            {
                Debug.Log("[Server] 로컬 세이브를 지웠습니다 — 서버 세이브는 다음 연결 때 지웁니다");
                return;
            }
            if (await Server.Save.DeleteSaveAsync())
            {
                PlayerPrefs.DeleteKey(DeletePendingKey);
                Debug.Log("[Server] 로컬 · 서버 세이브를 지웠습니다");
            }
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }
    }
}
