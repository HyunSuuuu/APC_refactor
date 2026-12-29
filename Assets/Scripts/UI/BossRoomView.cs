using System;
using APC.Characters;
using APC.Contracts;
using APC.Core;
using APC.Site;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace APC.UI
{
    /// <summary>
    /// 사장실 화면 (2026-12-28, UI 문서 32). 사장실에 들어가면 화면 전체를 덮고, [센터로]를 누르면 문 앞으로 나온다. 시간은 흐른다.
    /// UI · 3D 물건은 모두 씬에 놓아 두고 `SetActive`로 켠다. 방과 물건은 전용 카메라가 `models`를 텍스처 한 장에 찍어 화면에 꽉 채운다.
    /// </summary>
    public sealed class BossRoomView : MonoBehaviour
    {
        [Serializable]
        struct Item
        {
            public Button button;
            [Tooltip("방 안의 3D 물건 — 버튼과 이름표가 화면에서 이 물건을 따라간다")] public Renderer model;
            [Tooltip("새 소식 점 — 한 번 열면 꺼진다 `임시`")] public GameObject news;
            [Tooltip("여는 창 (soon이 비었을 때)")] public Desk desk;
            [Tooltip("아직 창이 없으면 대신 띄울 알림")] public string soon;
        }

        [SerializeField] GameObject body;
        [SerializeField, Tooltip("3D 물건과 전용 카메라 — 화면이 열린 동안만 켠다")] GameObject models;
        [SerializeField] Camera modelCamera;
        [SerializeField, Tooltip("[센터로]")] Button back;
        [SerializeField, Tooltip("이 화면 위에 그려지는 안내 화살표 캔버스 — 열린 동안 끈다")] GameObject guideArrow;
        [SerializeField, Tooltip("주문 전화기가 여는 구매 페이지")] ObjectBuyPage shop;
        [SerializeField, Tooltip("인사 책상이 여는 알바 페이지")] StaffPage staffPage;
        [SerializeField, Tooltip("컴퓨터가 여는 플레이어 업그레이드 페이지")] PlayerUpgradePage upgradePage;
        [SerializeField, Tooltip("문으로 드나들 때 도는 택배 상자 전환")] BoxWipe wipe;
        [SerializeField] Item[] items;

        [Inject] Areas areas;
        [Inject] PlayerMover player;
        [Inject] GameManager gameManager;
        [Inject] IDeskScreen deskScreen;
        [Inject] ObjectPlacer placer;
        [Inject] Toasts toasts;
        Camera view;
        [Inject] Registry<PlacedObject> placedObjects;
        static readonly Vector3 DoorStep = new(0f, 0f, -5.5f); // 방 로컬, 문 밖
        Area room;

        /// <summary>땅에 놓인 사장실 방 (`Office` 안의 방 모듈).</summary>
        Area Room()
        {
            if (room is { Alive: true }) return room;
            foreach (var placed in placedObjects)
                if (placed.Id == CenterMap.Office) return room = areas.Of(placed.GetComponentInChildren<Data.SiteModule>());
            return null;
        }

        /// <summary>화면이 떠 있는 동안 파트 교대 배너 · 정산 창은 뜨지 않고, 쓴 돈은 빠른 영수증에 모인다.</summary>
        public bool IsOpen => body.activeSelf || wipe.IsPlaying;

        int viewMask;
        bool placing; // 배치 화면에 다녀오는 중 — 돌아올 땐 전환 없이 바로 뜬다

        void Awake()
        {
            shop.gameObject.SetActive(false);
            staffPage.gameObject.SetActive(false);
            upgradePage.gameObject.SetActive(false);
            body.SetActive(false); // 씬에서 고치느라 켜 둔 채 저장해도 닫힌 채 시작
            models.SetActive(false);
            back.onClick.AddListener(WalkOut);
            foreach (var item in items) item.button.onClick.AddListener(() => Use(item));
        }

        void Update()
        {
            if (body.activeSelf)
            {
                if (view != null) models.transform.rotation = Quaternion.Euler(0f, view.transform.eulerAngles.y - 315f, 0f); // 셰이딩 빛이 본 카메라를 따라 돈다 — 늘 앞에서 비치게 (배치에서 돌아올 땐 카메라가 아직 돈다)
            }
            else if (gameManager.State.CurrentValue == GameState.Playing && Inside()) WalkIn();
        }

        bool Inside()
        {
            var at = player.transform.position;
            return Room() is { IsOpen: true } here && here.Contains(at) && here.TryRoomRect(out var rect) && rect.Contains(new Vector2(at.x, at.z));
        }

        void WalkIn()
        {
            gameManager.OpenPopup(stopTime: false);
            if (placing) Enter();
            else wipe.Play(PlayerPoint, Middle, () =>
            {
                Enter();
                body.transform.DOScale(1f, 0.4f).From(1.12f).SetDelay(0.15f).SetUpdate(true).SetLink(body);
            });
            placing = false;
        }

        /// <summary>[센터로]: 상자 전환 뒤에 문 앞. 전환이 끝나야 움직일 수 있다.</summary>
        void WalkOut() => wipe.Play(Middle, PlayerPoint, () =>
        {
            StepOut();
            Hide();
        }, () =>
        {
            gameManager.ClosePopup(stopTime: false);
            Left?.Invoke();
        });

        static Vector3 Middle() => new(Screen.width * 0.5f, Screen.height * 0.5f);

        Vector3 PlayerPoint() => Camera.main.WorldToScreenPoint(player.transform.position + Vector3.up);

        void Enter()
        {
            Show(true);
            view = Camera.main;
            if (view == null) return;
            viewMask = view.cullingMask;
            view.cullingMask = 0; // 다 가려진 센터를 그리지 않게
        }

        /// <summary>문 앞으로 나왔다 (배치 화면으로 잠깐 바뀐 것은 아님).</summary>
        public event System.Action Left;

        /// <summary>전환 없이 바로 문 앞으로 나온다 (기찻길 그리기). 닫혀 있으면 아무 일 없다.</summary>
        public void Leave()
        {
            if (!body.activeSelf) return;
            StepOut();
            Close();
            Left?.Invoke();
        }

        void StepOut()
        {
            if (Room() is { } here)
            {
                var step = here.Root.TransformPoint(DoorStep);
                player.Teleport(new Vector3(step.x, player.transform.position.y, step.z), Quaternion.LookRotation(here.Root.TransformDirection(DoorStep)));
            }
        }

        void Close()
        {
            Hide();
            gameManager.ClosePopup(stopTime: false);
        }

        void Hide()
        {
            if (view != null) view.cullingMask = viewMask;
            Show(false);
            modelCamera.targetTexture.Release();
        }

        void Show(bool on)
        {
            models.SetActive(on);
            body.SetActive(on);
            guideArrow.SetActive(!on);
            if (on) foreach (var item in items) Follow(item);
        }

        /// <summary>구매 기차가 와 있는 동안 [센터로]와 물건 이름표를 숨긴다.</summary>
        public void ShowButtons(bool on)
        {
            back.gameObject.SetActive(on);
            foreach (var item in items) item.button.gameObject.SetActive(on);
        }

        /// <summary>버튼을 화면에 보이는 물건 자리에 맞춘다 (버튼 부모 = 카메라 그림 전체라 뷰포트 좌표가 곧 앵커).</summary>
        void Follow(Item item)
        {
            var box = item.model.localBounds;
            Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
            for (var i = 0; i < 8; i++)
            {
                var corner = box.center + Vector3.Scale(box.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1));
                Vector2 at = modelCamera.WorldToViewportPoint(item.model.transform.TransformPoint(corner));
                min = Vector2.Min(min, at);
                max = Vector2.Max(max, at);
            }
            var rect = (RectTransform)item.button.transform;
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        void Use(Item item)
        {
            item.news.SetActive(false);
            if (!string.IsNullOrEmpty(item.soon)) toasts.Show(ToastKind.Info, item.soon);
            else if (item.desk == Desk.Phone)
            {
                item.model.transform.DOComplete();
                item.model.transform.DOPunchScale(Vector3.one * 0.12f, 0.25f, 6).SetUpdate(true).SetLink(item.model.gameObject);
                shop.Open();
            }
            else if (item.desk == Desk.Hr) staffPage.Open();
            else if (item.desk == Desk.Boss) upgradePage.Open();
            else if (item.desk == Desk.Office) // 센터 모형 탁자 = 배치 페이지 (UI 문서 35). 플레이어는 방 안에 그대로라 닫으면 사장실 화면이 다시 뜬다
            {
                placing = true;
                Close();
                placer.Begin();
            }
            else deskScreen.Open(item.desk);
        }
    }
}
