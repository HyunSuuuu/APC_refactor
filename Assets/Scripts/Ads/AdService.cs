using System;
using System.Collections.Generic;
using System.Threading;
using APC.Rules;
using UnityEngine;

namespace APC.Ads
{
    /// <summary>
    /// 보상형 광고 서비스 싱글톤.
    /// 기본 프로바이더로 MockAdProvider를 사용하며 SetProvider로 실제 SDK 프로바이더를 교체할 수 있다.
    /// </summary>
    [DefaultExecutionOrder(-900)]
    public sealed class AdService : MonoBehaviour, IAds
    {
        static bool isQuitting;
        static int mainThreadId;

        internal static bool IsQuitting => isQuitting;
        internal static int MainThreadId => mainThreadId;

        /// <summary>루트 컨테이너(`ProjectLifetimeScope`)가 만든다 (R2-5: 옛 `Instance` 지연 생성 · BeforeSceneLoad 생성 대신). 씬을 다시 열어도 하나.</summary>
        public static AdService Create(IMetrics metrics)
        {
            var ads = new GameObject(nameof(AdService)).AddComponent<AdService>();
            ads.metrics = metrics; // R5-2: 옛 정적 Metrics
            return ads;
        }

        IMetrics metrics;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            isQuitting = false;
            mainThreadId = 0;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void InitializeOnLoad()
        {
            mainThreadId = Thread.CurrentThread.ManagedThreadId;
        }

        readonly Queue<Action> mainThreadQueue = new();
        readonly List<Action> drainBuffer = new();
        readonly object queueLock = new();
        volatile int pendingCount;

        IAdProvider provider;
        bool isShowing;
        int lastReliefDay = -1;

        public bool IsShowing => isShowing;

        /// <summary>광고 재생 시작 · 끝 — 게임 씬의 `GameManager`가 받아 팝업처럼 멈춘다 (R2-5: 루트 서비스라 씬을 모름).</summary>
        public event Action ShowStarted;
        public event Action ShowEnded;

        /// <summary>해당 일차에 긴급 구제 보상형 광고를 아직 사용하지 않았는지 여부 (1일 1회 제한).</summary>
        public bool CanUseReliefToday(int day) => lastReliefDay != day;

        /// <summary>해당 일차의 긴급 구제 보상형 광고 사용을 기록한다.</summary>
        public void MarkReliefUsed(int day) => lastReliefDay = day;

        void Awake()
        {
            if (mainThreadId == 0) mainThreadId = Thread.CurrentThread.ManagedThreadId;
            DontDestroyOnLoad(gameObject);
            provider ??= CreateDefaultProvider();
        }

        void OnApplicationQuit() => isQuitting = true;

        void OnDestroy()
        {
            if (provider is IDisposable disposable)
            {
                disposable.Dispose();
                provider = null;
            }

            if (isShowing)
            {
                isShowing = false;
                ShowEnded?.Invoke();
            }

            lock (queueLock)
            {
                mainThreadQueue.Clear();
                pendingCount = 0;
            }
            drainBuffer.Clear();
        }

        void Update()
        {
            if (pendingCount == 0) return;

            lock (queueLock)
            {
                if (mainThreadQueue.Count == 0)
                {
                    pendingCount = 0;
                    return;
                }

                while (mainThreadQueue.Count > 0)
                {
                    drainBuffer.Add(mainThreadQueue.Dequeue());
                }
                pendingCount = 0;
            }

            for (var i = 0; i < drainBuffer.Count; i++)
            {
                try
                {
                    drainBuffer[i]?.Invoke();
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex, this);
                }
            }
            drainBuffer.Clear();
        }

        /// <summary>실제 광고 SDK 프로바이더로 교체한다.</summary>
        public void SetProvider(IAdProvider newProvider)
        {
            var next = newProvider ?? CreateDefaultProvider();
            if (!ReferenceEquals(provider, next) && provider is IDisposable disposable)
            {
                disposable.Dispose();
            }
            provider = next;
        }

        IAdProvider CreateDefaultProvider()
        {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            return new AdMobProvider(this);
#else
            return new MockAdProvider();
#endif
        }

        public bool IsRewardedReady(string placementId) => provider != null && provider.IsRewardedReady(placementId);

        public void LoadRewarded(string placementId) => provider?.LoadRewarded(placementId);

        /// <summary>보상형 광고를 재생한다. 중복 재생을 막고, 재생 중 GameManager 팝업 상태를 유지한다.</summary>
        public void ShowRewarded(string placementId, Action onRewarded, Action<string> onFailed = null)
        {
            if (isShowing)
            {
                onFailed?.Invoke("이미 광고가 재생 중입니다.");
                return;
            }

            provider ??= CreateDefaultProvider();
            isShowing = true;
            ShowStarted?.Invoke();

            var completed = 0;

            void RunOnMainThread(Action action)
            {
                if (mainThreadId != 0 && Thread.CurrentThread.ManagedThreadId == mainThreadId)
                {
                    action();
                }
                else
                {
                    EnqueueMainThread(action);
                }
            }

            void HandleRewarded()
            {
                if (Interlocked.Exchange(ref completed, 1) != 0) return;
                RunOnMainThread(() =>
                {
                    EndShowing();
                    metrics?.Log(MetricEvents.AdView, ("placement", placementId));
                    onRewarded?.Invoke();
                });
            }

            void HandleFailed(string reason)
            {
                if (Interlocked.Exchange(ref completed, 1) != 0) return;
                RunOnMainThread(() =>
                {
                    EndShowing();
                    onFailed?.Invoke(reason);
                });
            }

            try
            {
                provider.ShowRewarded(placementId, HandleRewarded, HandleFailed);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex, this);
                HandleFailed(ex.Message);
            }
        }

        public void EnqueueMainThread(Action action)
        {
            if (action == null) return;
            lock (queueLock)
            {
                mainThreadQueue.Enqueue(action);
                pendingCount = mainThreadQueue.Count;
            }
        }

        void EndShowing()
        {
            if (!isShowing) return;
            isShowing = false;
            ShowEnded?.Invoke();
        }
    }
}
