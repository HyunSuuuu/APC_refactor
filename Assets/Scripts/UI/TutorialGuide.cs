using System;
using System.Collections;
using System.Collections.Generic;
using APC.Cameras;
using APC.Core;
using APC.Data;
using APC.Interaction;
using APC.Logistics;
using APC.Site;
using APC.Staff;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using VContainer;

namespace APC.UI
{
    /// <summary>
    /// 튜토리얼 틀 (GDD 12): 표(`TutorialStep.csv`)의 단계를 차례로 — 한 줄 배너 · 대상을 가리키는 화살표 · 대상으로 날아가는 카메라 강조.
    /// 첫 튜토리얼(안내 `T`)이 끝나면 열림 안내(`TutorialGuide.csv`, `TutorialGuide.Unlock.cs`)를 돌린다. 지금은 두 표가 비어 있어 아무것도 안 뜬다 — 단계는 N9에서 채운다.
    /// 단계가 시작할 때 카메라가 대상으로 날아가 확대 → `ControlsConfig.SpotlightHoldTime`초(또는 탭) 뒤 돌아오고, 그 뒤로는 화살표가 대상을 가리킨다. 시간은 흐른다.
    /// 씬 `Site/Logistics`에 하나, 배너는 씬 `TutorialCanvas`.
    /// </summary>
    public sealed partial class TutorialGuide : MonoBehaviour
    {
        sealed class Step
        {
            public string Message;
            public Func<Transform> Target; // null이면 강조 · 화살표 없음 (대상이 아직 없으면 생길 때까지 기다림)
            public Func<bool> Done;
            public Action Begin; // 단계가 시작할 때 한 번
            public string PlaceId; // 이 오브젝트를 놓는 단계 — 배치 화면까지 화살표로 안내 (ObjectPlacer.HintId)
            public bool NoSpotlight; // 줌인 강조 없이 화살표 · 배너만 (바로 앞 단계에 이어 하던 일을 끊지 않게)
        }

        [SerializeField, Tooltip("반짝이는 자리 색 (알파 = 가장 밝을 때)")] Color glowColor = new(1f, 0.85f, 0.2f, 0.6f);

        [Header("하이어라키 참조 — 배너")]
        [SerializeField] TMP_Text banner;
        [SerializeField] GameObject bannerRoot;
        [SerializeField] CanvasScaler bannerScaler;

        [Inject] IObjectResolver resolver; // 켜진 기능 목록(Registry<T>)을 형마다
        [Inject] Registry<Interactor> interactors;
        [Inject] Registry<InteractionZone> interactionZones;
        [Inject] Registry<SharedStorage> sharedStorages;
        [Inject] Registry<Shelf> shelves;
        [Inject] Registry<OutboundBay> outboundBays;
        [Inject] Registry<InboundBay> inboundBays;
        [Inject] Registry<PlacedObject> placedObjects;
        [Inject] GameManager gameManager;
        [Inject] GameDatabase database;
        [Inject] ObjectInventory inventory;
        [Inject] PlayerUpgrades upgrades;
        [Inject] Wallet wallet;
        [Inject] ObjectPlacer placer;
        [Inject] SiteExpansion expansion;
        [Inject] StaffService staff;
        [Inject] CameraRig rig;
        [Inject] GameSave save;
        [Inject] Rules.IMetrics metrics;
        TutorialProgress progress;

        Interactor player;
        int stepIndex = -1;
        bool skipStep;
        bool bannerOn;
        bool atBottom; // 배너가 화면 아래에 있나 (창이 열렸을 때)
        bool spotlighting;
        Tween spotlightTween;
        bool spotlit;  // 이번 단계 강조를 마쳤나
        bool tapped;   // 이번 단계에서 화면을 눌렀나 (Update에서 모음)
        GameObject glow; // 반짝이는 자리
        Material glowMaterial;

        // 강조(줌인) 시간 · 확대 · 건너뛰는 거리 = ControlsConfig `튜토리얼 강조` (2026-12-13 사용자)
        ControlsConfig Spot => database.Controls;

        /// <summary>단계를 돌리는 중인가 (디버그 메뉴 표시).</summary>
        public bool Running => stepIndex >= 0;
        public int StepIndex => stepIndex;

        [Inject]
        void BindProgress(TutorialProgress tutorialProgress)
        {
            progress = tutorialProgress;
            progress.BindGuide(() => Running || currentUnlock != null);
        }

        IEnumerator Start()
        {
            bannerScaler.referenceResolution = new Vector2(1080f, 2340f);
            bannerScaler.matchWidthOrHeight = OrientationCanvasScaler.ComputeMatch(Screen.width, Screen.height, bannerScaler.referenceResolution);
            PlaceBanner(false);
            bannerRoot.SetActive(false);
            yield return null; // 선반 · 알바 서비스가 Start를 마칠 때까지
            foreach (var who in interactors)
            {
                if (who.GetComponent<StaffWorker>() == null) player = who;
            }
            if (!save.Loaded) // 세이브를 이어 하면 첫 튜토리얼은 없다 (M31-9)
            {
                yield return RunSteps(StepsOf(FirstGuide, false, 0), true, (step, total) => metrics.Log(Rules.MetricEvents.TutorialStep, ("step", step), ("total", total))); // step == total이면 튜토리얼 완료
                End();
            }
            yield return RunUnlocks();
        }

        void OnDestroy()
        {
            GuideArrow.TutorialTarget = null;
            if (glowMaterial != null) Destroy(glowMaterial);
        }

        void Update()
        {
            if (Running && !spotlighting && Tapped()) tapped = true;
            var inPopup = !spotlighting && gameManager.State.CurrentValue == GameState.Popup; // 창이 열려 있으면 화면 아래 (창 머리를 가리지 않게)
            if (inPopup != atBottom) PlaceBanner(inPopup);
            if (bannerRoot.activeSelf != bannerOn) bannerRoot.SetActive(bannerOn);
            // 화면 아래 배너는 잘 안 보여서 커졌다 작아졌다 (2026-12-11 사용자)
            bannerRoot.transform.localScale = Vector3.one * (inPopup ? 1f + 0.06f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3f)) : 1f);
        }

        /// <summary>디버그: 지금 단계를 끝난 것으로 친다.</summary>
        public void SkipStep() => skipStep = true;

        /// <summary>디버그: 지금 안내를 끝낸다. 열림 안내는 계속 돈다.</summary>
        public void Stop()
        {
            StopAllCoroutines();
            if (spotlighting) // 강조 중에 끊으면 입력이 막힌 채 남는다
            {
                spotlightTween.Kill();
                EndSpotlight();
            }
            End();
            StartCoroutine(RunUnlocks());
        }

        /// <summary>단계들을 차례로 (배너 · 화살표 · 강조). spotlightEach = 단계마다 강조, 아니면 첫 단계만 (열림 안내 — 게임을 덜 끊음).</summary>
        IEnumerator RunSteps(List<Step> steps, bool spotlightEach, Action<int, int> stepDone)
        {
            for (stepIndex = 0; stepIndex < steps.Count; stepIndex++)
            {
                var step = steps[stepIndex];
                skipStep = false;
                tapped = false;
                ObjectPlacer.HintId = step.PlaceId;
                step.Begin();
                banner.text = step.Message;
                bannerOn = true;

                // 대상이 생길 때까지 기다렸다가, 화면이 비어 있을 때(창 · 연출 없음) 한 번 강조한다
                Transform target = null;
                spotlit = step.Target == null || step.NoSpotlight || (!spotlightEach && stepIndex > 0);
                var stepStart = Time.unscaledTime;
                while (!skipStep && !step.Done())
                {
                    if (step.Target != null) target = step.Target() ?? target;
                    GuideArrow.TutorialTarget = placer.IsActive ? null : target; // 오브젝트를 놓는 동안엔 화살표 없음 (대상에 놓으라는 것처럼 보임)
                    if (!spotlit && target != null && gameManager.State.CurrentValue == GameState.Playing
                        && Time.unscaledTime - stepStart >= Spot.SpotlightDelay)
                    {
                        if (!NearPlayer(target.position)) yield return Spotlight(target.position); // 플레이어 가까이 = 이미 보임 — 화살표 · 배너만
                        spotlit = true;
                        tapped = false; // 강조를 넘긴 탭은 단계 탭이 아님
                        continue;
                    }
                    yield return null;
                }
                stepDone?.Invoke(stepIndex + 1, steps.Count);
            }
            stepIndex = -1;
        }

        /// <summary>안내 하나를 끝낸다: 열림 안내면 끝낸 것으로 적고, 배너 · 화살표 · 반짝임을 끈다.</summary>
        void End()
        {
            if (currentUnlock != null) progress.Add(currentUnlock);
            currentUnlock = null;
            stepIndex = -1;
            GlowRect(null);
            ObjectPlacer.HintId = null;
            ObjectPlacer.HintRect = null;
            GuideArrow.TutorialTarget = null;
            bannerOn = false;
        }

        bool NearPlayer(Vector3 point)
        {
            var d = point - player.transform.position;
            d.y = 0f;
            return d.sqrMagnitude <= Spot.SpotlightSkipDistance * Spot.SpotlightSkipDistance;
        }

        /// <summary>입력 막음(시간은 흐름, 2026-12-14 사용자) → 카메라 대상으로 이동 · 확대 → `SpotlightHoldTime`초 또는 탭 → 돌아와 재개.</summary>
        IEnumerator Spotlight(Vector3 point)
        {
            gameManager.OpenPopup(stopTime: false);
            spotlighting = true;
            spotlightTween = rig.Spotlight(point, Spot.SpotlightZoom, Spot.SpotlightFlyDuration);
            yield return spotlightTween.WaitForCompletion();
            for (var t = 0f; t < Spot.SpotlightHoldTime && !Tapped(); t += Time.unscaledDeltaTime) yield return null;
            EndSpotlight();
        }

        void EndSpotlight()
        {
            rig.EndSpotlight();
            spotlighting = false;
            gameManager.ClosePopup(stopTime: false);
        }

        static bool Tapped() => Pointer.current is { } pointer && pointer.press.wasPressedThisFrame;

        /// <summary>월드 x · z 사각형에 반짝이는 판 (놓을 자리 · 설 자리, M56-12). null = 끔.</summary>
        void GlowRect(Rect? area)
        {
            if (glow != null) Destroy(glow);
            glow = null;
            if (area is not { } rect) return;
            var half = rect.size * 0.5f;
            var mesh = new Mesh();
            mesh.SetVertices(new List<Vector3> { new(-half.x, 0f, -half.y), new(-half.x, 0f, half.y), new(half.x, 0f, half.y), new(half.x, 0f, -half.y) });
            mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            glow = new GameObject("TutorialGlow");
            glow.AddComponent<MeshFilter>().sharedMesh = mesh;
            if (glowMaterial == null) glowMaterial = new Material(database.Logistics.OverlayMaterial);
            glowMaterial.color = glowColor;
            glow.AddComponent<MeshRenderer>().sharedMaterial = glowMaterial;
            DOTween.Sequence()
                .Append(glowMaterial.DOFade(glowColor.a * 0.3f, 0.45f).SetEase(Ease.InQuad))
                .Append(glowMaterial.DOFade(glowColor.a, 0.45f).SetEase(Ease.OutQuad))
                .SetLoops(-1).SetUpdate(true).SetLink(glow);
            glow.transform.position = new Vector3(rect.center.x, 0.07f, rect.center.y);
        }

        /// <summary>배너 자리: 좌우 여백 20, 화면 위에서 1/5 지점. bottom이면 화면 맨 아래.</summary>
        void PlaceBanner(bool bottom)
        {
            atBottom = bottom;
            var r = (RectTransform)bannerRoot.transform;
            r.anchorMin = new Vector2(0f, bottom ? 0f : 0.8f);
            r.anchorMax = new Vector2(1f, bottom ? 0f : 0.8f);
            r.pivot = new Vector2(0.5f, bottom ? 0f : 0.5f);
            r.anchoredPosition = new Vector2(0f, bottom ? 8f : 0f);
            r.sizeDelta = new Vector2(-40f, 84f);
        }
    }
}
