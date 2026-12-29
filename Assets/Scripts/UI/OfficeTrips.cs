using System.Collections;
using APC.Cameras;
using APC.Characters;
using APC.Core;
using APC.Site;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace APC.UI
{
    /// <summary>
    /// 사장실 드나들기 (N1-4, GDD 4.6): 땅의 사장실 입구(`Office`) 발판을 밟으면 화면을 잠깐 가렸다가 땅에서 떨어진 방으로, 방 문을 밟으면 입구 앞으로.
    /// 씬은 그대로라 물류는 계속 돈다. 새 물류센터(`FullMapLifetimeScope`)에서만 만든다.
    /// </summary>
    public sealed class OfficeTrips : MonoBehaviour
    {
        const float Fade = 0.22f; // 가리고 걷는 시간 (초) `임시`
        static readonly Rect Plate = new(-1.6f, -3.3f, 3.2f, 2.2f);   // 입구 발판 (건물 로컬 x · z)
        static readonly Rect Door = new(-1.5f, -6f, 3f, 1.2f);        // 방 문 앞 (방 로컬)
        static readonly Vector3 InRoom = new(0f, 0f, -3.2f), AtFront = new(0f, 0f, -4.6f);

        [Inject] SiteGrid grid;
        [Inject] Areas areas;
        [Inject] PlayerMover player;
        [Inject] CameraRig rig;
        [Inject] Registry<PlacedObject> placedObjects;

        Image cover;
        bool moving;

        public static void Create(IObjectResolver resolver)
        {
            var go = new GameObject("OfficeTrips", typeof(Canvas), typeof(OfficeTrips));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 500; // HUD · 창 위
            var trips = go.GetComponent<OfficeTrips>();
            trips.cover = new GameObject("Cover", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            trips.cover.transform.SetParent(go.transform, false);
            trips.cover.rectTransform.anchorMin = Vector2.zero;
            trips.cover.rectTransform.anchorMax = Vector2.one;
            trips.cover.rectTransform.sizeDelta = Vector2.zero;
            trips.cover.color = new Color(0.23f, 0.15f, 0.1f, 0f);
            trips.cover.raycastTarget = false;
            trips.cover.enabled = false;
            resolver.Inject(trips);
        }

        /// <summary>플레이어가 사장실 방 안에 있는가.</summary>
        bool Inside => grid.RoomCells.Contains(grid.WorldToCell(player.transform.position));

        void Update()
        {
            if (moving || Time.timeScale <= 0f || areas.Find(CenterMap.RoomId) is not { } room) return;
            if (Inside)
            {
                if (On(room.Root, Door) && Entrance() is { } entrance) StartCoroutine(Go(entrance, AtFront, 180f));
                return;
            }
            foreach (var placed in placedObjects)
                if (placed.Id == CenterMap.Office && placed.isActiveAndEnabled && On(placed.transform, Plate))
                {
                    StartCoroutine(Go(room.Root, InRoom, 0f));
                    return;
                }
        }

        Transform Entrance()
        {
            foreach (var placed in placedObjects) if (placed.Id == CenterMap.Office && placed.isActiveAndEnabled) return placed.transform;
            return null;
        }

        bool On(Transform frame, Rect local)
        {
            var p = Quaternion.Inverse(frame.rotation) * (player.transform.position - frame.position);
            return local.Contains(new Vector2(p.x, p.z));
        }

        IEnumerator Go(Transform frame, Vector3 to, float yaw)
        {
            moving = true;
            player.Frozen = true;
            cover.enabled = true;
            yield return cover.DOFade(1f, Fade).SetUpdate(true).SetLink(gameObject).WaitForCompletion();
            var at = frame.position + frame.rotation * to;
            at.y = 0.1f;
            player.Teleport(at, frame.rotation * Quaternion.Euler(0f, yaw, 0f));
            rig.SnapToTarget();
            yield return null; // 카메라가 옮겨 간 화면부터 걷는다
            player.Frozen = false;
            moving = false;
            yield return cover.DOFade(0f, Fade).SetUpdate(true).SetLink(gameObject).WaitForCompletion();
            if (!moving) cover.enabled = false;
        }
    }
}
