using System;
using System.Threading;
using GoogleMobileAds.Api;
using UnityEngine;

namespace APC.Ads
{
    /// <summary>
    /// Google Mobile Ads (AdMob) SDK 기반 보상형 광고 프로바이더.
    /// 에디터 및 전 플랫폼에서 항상 컴파일되어 API 정합성과 초기화를 검증할 수 있다.
    /// </summary>
    public sealed class AdMobProvider : IAdProvider, IDisposable
    {
#if UNITY_ANDROID
        const string DefaultRewardedAdUnitId = "ca-app-pub-3940256099942544/5224354917";
#elif UNITY_IOS
        const string DefaultRewardedAdUnitId = "ca-app-pub-3940256099942544/1712485313";
#else
        const string DefaultRewardedAdUnitId = "ca-app-pub-3940256099942544/5224354917";
#endif

        readonly string adUnitId;

        RewardedAd rewardedAd;
        bool isInitialized;
        bool pendingLoadAfterInit;
        string pendingPlacementId;
        bool isLoading;
        bool isShowing;
        bool isDisposed;

        readonly AdService owner; // 콜백을 메인 스레드로 넘길 곳 (R2-5: 옛 AdService.Instance)

        public AdMobProvider(AdService owner) : this(owner, null)
        {
        }

        public AdMobProvider(AdService owner, string adUnitIdOverride)
        {
            this.owner = owner;
            adUnitId = string.IsNullOrEmpty(adUnitIdOverride)
                ? DefaultRewardedAdUnitId
                : adUnitIdOverride;

            MobileAds.Initialize(_ =>
            {
                DispatchToMainThread(() =>
                {
                    if (isDisposed) return;
                    isInitialized = true;
                    var placement = pendingLoadAfterInit ? pendingPlacementId : null;
                    pendingLoadAfterInit = false;
                    pendingPlacementId = null;
                    LoadRewarded(placement);
                });
            });
        }

        public bool IsRewardedReady(string placementId)
        {
            return !isDisposed && !isShowing && rewardedAd != null && rewardedAd.CanShowAd();
        }

        public void LoadRewarded(string placementId)
        {
            if (isDisposed) return;

            if (!isInitialized)
            {
                pendingLoadAfterInit = true;
                pendingPlacementId = placementId;
                return;
            }

            if (isLoading || (rewardedAd != null && rewardedAd.CanShowAd()))
            {
                return;
            }

            isLoading = true;
            DestroyLoadedAd();

            var request = new AdRequest();
            RewardedAd.Load(adUnitId, request, (ad, error) =>
            {
                DispatchToMainThread(() =>
                {
                    isLoading = false;

                    if (isDisposed)
                    {
                        ad?.Destroy();
                        return;
                    }

                    if (error != null || ad == null)
                    {
                        ad?.Destroy();
                        var message = error != null ? error.GetMessage() : "알 수 없는 광고 로드 오류";
                        Debug.LogWarning($"[AdMobProvider] 보상형 광고 로드 실패 ({adUnitId}): {message}");
                        return;
                    }

                    DestroyLoadedAd();
                    rewardedAd = ad;
                });
            });
        }

        public void ShowRewarded(string placementId, Action onRewarded, Action<string> onFailed)
        {
            if (isDisposed)
            {
                DispatchToMainThread(() => onFailed?.Invoke("광고 프로바이더가 해제되었습니다."));
                return;
            }

            if (isShowing)
            {
                DispatchToMainThread(() => onFailed?.Invoke("이미 광고가 재생 중입니다."));
                return;
            }

            if (rewardedAd == null || !rewardedAd.CanShowAd())
            {
                LoadRewarded(placementId);
                DispatchToMainThread(() => onFailed?.Invoke("보상형 광고가 아직 준비되지 않았습니다."));
                return;
            }

            var ad = rewardedAd;
            rewardedAd = null;
            isShowing = true;

            var rewardEarned = 0;
            var resultSent = 0;

            void SendRewarded()
            {
                if (Interlocked.Exchange(ref resultSent, 1) != 0) return;
                DispatchToMainThread(() => onRewarded?.Invoke());
            }

            void SendFailed(string reason)
            {
                if (Interlocked.Exchange(ref resultSent, 1) != 0) return;
                DispatchToMainThread(() => onFailed?.Invoke(reason));
            }

            void CompleteAndReload()
            {
                DispatchToMainThread(() =>
                {
                    isShowing = false;
                    ad.Destroy();
                    if (!isDisposed)
                    {
                        LoadRewarded(placementId);
                    }
                });
            }

            ad.OnAdFullScreenContentClosed += () =>
            {
                if (Volatile.Read(ref rewardEarned) == 0)
                {
                    SendFailed("사용자가 광고 시청을 완료하지 않고 닫았습니다.");
                }
                CompleteAndReload();
            };

            ad.OnAdFullScreenContentFailed += error =>
            {
                var reason = error != null ? error.GetMessage() : "알 수 없는 광고 재생 오류";
                Debug.LogWarning($"[AdMobProvider] 보상형 광고 재생 실패 ({adUnitId}): {reason}");
                SendFailed(reason);
                CompleteAndReload();
            };

            try
            {
                ad.Show(_ =>
                {
                    Volatile.Write(ref rewardEarned, 1);
                    SendRewarded();
                });
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                SendFailed(ex.Message);
                CompleteAndReload();
            }
        }

        public void Dispose()
        {
            if (isDisposed) return;
            isDisposed = true;
            isLoading = false;
            isShowing = false;
            pendingLoadAfterInit = false;
            pendingPlacementId = null;
            DestroyLoadedAd();
        }

        void DestroyLoadedAd()
        {
            if (rewardedAd == null) return;
            rewardedAd.Destroy();
            rewardedAd = null;
        }

        void DispatchToMainThread(Action action)
        {
            if (action == null) return;
            if (owner != null && !AdService.IsQuitting)
            {
                owner.EnqueueMainThread(action);
                return;
            }

            if (AdService.MainThreadId != 0 && Thread.CurrentThread.ManagedThreadId == AdService.MainThreadId)
            {
                action();
            }
        }
    }
}
