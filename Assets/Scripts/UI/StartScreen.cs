using System.Collections;
using APC.Characters;
using APC.Core;
using APC.Data;
using APC.Site;
using APC.Visuals;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace APC.UI
{
    /// <summary>
    /// 시작 화면 (N8-1, GDD 12.1 구간 1 · 15.2): `택배왔숑` 타이틀 → [로그인] → 화면을 누르면 원형 구멍이 캐릭터로 오므라들고, 로딩 뒤 플레이어에게서 열리며 게임. 로그인은 모양만이라 바로 넘어간다.
    /// 씬에 꺼진 채 놓여 있고 새 물류센터가 켤 때 띄운다(`CenterConfig.StartScreen`). 불투명한 그림이 HUD를 덮고 조작을 막는다 (시간은 흐른다 — 첫 알바 전이라 아무 일도 없다).
    /// 다운로드 창은 받을 리소스가 없어 꺼 둔다 — `CenterConfig.AskDownload`를 켤 때만 [로그인] 뒤에 뜬다.
    /// </summary>
    public sealed class StartScreen : MonoBehaviour
    {
        [SerializeField] Button login;
        [SerializeField, Tooltip("화면 전체 — [로그인] 뒤에만 눌린다")] Button touch;
        [SerializeField] GameObject hint;
        [SerializeField, Tooltip("배경 · 캐릭터 · 로고")] GameObject picture;
        [SerializeField, Tooltip("타이틀 캐릭터 — 구멍이 오므라드는 자리")] RectTransform character;

        [Header("로딩 (원형 구멍)")]
        [SerializeField] GameObject loading;
        [SerializeField, Tooltip("화면을 덮는 고리 — 안쪽 구멍이 줄고 커진다")] UIShape iris;
        [SerializeField, Tooltip("구멍 테두리")] RectTransform irisEdge;
        [SerializeField, Tooltip("다 가려진 동안만 — 뛰는 캐릭터 · 막대")] GameObject runner;
        [SerializeField, Tooltip("막대 채움 — 오른쪽 앵커가 0 ~ 1")] RectTransform bar;
        [SerializeField, Min(0f), Tooltip("로딩 화면을 보이는 최소 시간 (초). 시작 준비가 덜 됐으면 더 기다린다 `임시`")] float loadSeconds = 1.2f;

        [Header("다운로드 창 (지금 안 씀)")]
        [SerializeField] GameObject download;
        [SerializeField] TMP_Text downloadMessage;
        [SerializeField] Button downloadYes, downloadNo;

        [Inject] GameManager game;
        [Inject] GameDatabase database;
        [Inject] PlayerMover player;

        const float OpenRadius = 2400f, PeekRadius = 230f; // 화면을 다 드러내는 · 플레이어만 보이는 구멍 반지름
        const float CloseSeconds = 0.5f, PeekSeconds = 0.35f, OpenSeconds = 0.5f; // `임시`

        float hole;

        void Awake()
        {
            login.onClick.AddListener(Login);
            touch.onClick.AddListener(() => StartCoroutine(Leave()));
            downloadYes.onClick.AddListener(WaitTouch);
            downloadNo.onClick.AddListener(() => download.SetActive(false));
            // 씬에서 고치느라 켜고 끈 것과 상관없이 처음 모습으로
            login.gameObject.SetActive(true);
            touch.interactable = false;
            hint.SetActive(false);
            download.SetActive(false);
            picture.SetActive(true);
            loading.SetActive(false);
        }

        void Start() => game.OpenPopup(stopTime: false);

        void Login()
        {
            if (!database.Center.AskDownload)
            {
                WaitTouch();
                return;
            }
            downloadMessage.text = $"{database.Center.DownloadMegabytes}MB를 다운로드합니다.\n괜찮습니까?";
            download.SetActive(true);
        }

        void WaitTouch()
        {
            download.SetActive(false);
            login.gameObject.SetActive(false);
            touch.interactable = true;
            hint.SetActive(true);
        }

        IEnumerator Leave()
        {
            touch.interactable = false;
            hint.SetActive(false);
            runner.SetActive(false);
            PlaceIris(character.TransformPoint(character.rect.center));
            SetHole(OpenRadius);
            loading.SetActive(true);
            yield return Hole(0f, CloseSeconds, Ease.OutQuad).WaitForCompletion();

            picture.SetActive(false);
            runner.SetActive(true);
            var start = FindFirstObjectByType<FullMapStart>();
            for (var time = 0f; ; time += Time.unscaledDeltaTime)
            {
                var ready = start == null || start.Done;
                bar.anchorMax = new Vector2(Mathf.Clamp(time / Mathf.Max(0.01f, loadSeconds), 0f, ready ? 1f : 0.9f), 1f);
                if (ready && time >= loadSeconds) break;
                yield return null;
            }
            runner.SetActive(false);

            PlaceIris(Camera.main.WorldToScreenPoint(player.transform.position + Vector3.up)); // Overlay 캔버스라 화면 좌표 = 월드 좌표
            yield return Hole(PeekRadius, PeekSeconds, Ease.OutBack).WaitForCompletion();
            yield return Hole(OpenRadius, OpenSeconds, Ease.InQuad).WaitForCompletion();
            Enter();
        }

        void PlaceIris(Vector3 point)
        {
            point.z = 0f;
            iris.rectTransform.position = irisEdge.position = point;
        }

        Tween Hole(float radius, float seconds, Ease ease) => DOTween.To(() => hole, SetHole, radius, seconds).SetEase(ease).SetUpdate(true).SetLink(gameObject);

        void SetHole(float radius)
        {
            hole = radius;
            iris.RingWidth = iris.rectTransform.rect.width * 0.5f - radius;
            irisEdge.sizeDelta = Vector2.one * (radius * 2f);
        }

        /// <summary>게임으로 바로 들어간다. 치트 · 자동 검사는 단추를 안 거치고 바로 부른다.</summary>
        public void Enter()
        {
            if (!gameObject.activeSelf) return;
            game.ClosePopup(stopTime: false);
            gameObject.SetActive(false);
        }
    }
}
