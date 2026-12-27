using System.Collections.Generic;
using APC.Visuals;
using UnityEngine;
using UnityEngine.InputSystem;

namespace APC.Debugging
{
    /// <summary>
    /// 알바 모델 모아 보기 (`Scenes/Worker.unity` 전용). 모델마다 처음 놓인 자리 둘레를 서성거린다.
    /// 드래그 = 화면 이동, 휠 = 확대 · 축소, O = 외곽선 켜고 끄기 (게임 기본 = 끔). 왼쪽 위 버튼 = 모두 상자 들기 · 내려놓기.
    /// 빛 방향 · 실시간 그림자는 게임(`CameraRig` · `SunShadows`)과 같게 넣는다. 컨테이너가 없는 씬이라 주입은 쓰지 않는다.
    /// </summary>
    public sealed class WorkerShowcase : MonoBehaviour
    {
        [SerializeField] Camera cam;
        [SerializeField] Light sun;
        [SerializeField, Tooltip("자식 = 모델 하나씩. 새로 넣어 살펴보는 모델")] Transform featured;
        [SerializeField, Tooltip("자식 = 모델 하나씩. 나머지 알바")] Transform others;
        [Header("서성거리기")]
        [SerializeField, Min(0f), Tooltip("처음 자리에서 벗어나는 거리 (m)")] float featuredRadius = 1.2f;
        [SerializeField, Min(0f)] float othersRadius = 1.6f;
        [SerializeField, Min(0.1f), Tooltip("걷는 속도 (m/s)")] float walkSpeed = 1.5f;
        [SerializeField, Min(0.1f), Tooltip("walk 애니가 발이 안 미끄러지는 속도 = 알바 기본 이동 속도 (StaffRules)")] float animationSpeed = 2.5f;
        [SerializeField, Min(0f)] float turnSpeed = 480f;
        [SerializeField, Tooltip("멈춰 쉬는 시간 (초, 최소 ~ 최대)")] Vector2 rest = new(1f, 3f);
        [Header("카메라")]
        [SerializeField, Tooltip("직교 크기 (가장 가까이 ~ 가장 멀리)")] Vector2 zoom = new(0.8f, 15f);
        [SerializeField, Min(0f), Tooltip("시작할 때 가로로 이만큼(중심에서, m)은 보이게 — 세로 화면에서도 새 모델이 다 들어온다")] float startHalfWidth = 4.3f;
        [SerializeField, Range(0.5f, 0.99f), Tooltip("휠 한 칸에 곱하는 크기")] float zoomStep = 0.88f;

        static readonly int Idle = Animator.StringToHash("idle");
        static readonly int Walk = Animator.StringToHash("walk");
        static readonly int CarryIdle = Animator.StringToHash("carry_idle");
        static readonly int CarryMove = Animator.StringToHash("carry_move");
        const float CrossFade = 0.12f; // CharacterAnimator와 같게

        sealed class Walker
        {
            public Transform Body;
            public Animator Animator;
            public GameObject Box; // 자식 "Box" — 게임의 손 위치(StackAnchor)에 놓은 상자
            public Vector3 Home;
            public Vector3 Goal;
            public float Radius;
            public float RestUntil;
            public bool Walking;
        }

        readonly List<Walker> walkers = new();
        SunShadows shadows;
        Vector2 lastPointer;
        bool outlineBefore;
        bool carrying;

        void Awake() => shadows = gameObject.AddComponent<SunShadows>(); // Start에서 붙이면 첫 LateUpdate가 SunShadows.Start보다 먼저일 수 있다

        void Start()
        {
            outlineBefore = OutlinePasses.Enabled;
            Shader.SetGlobalColor("_APC_LightColor", sun.color.linear * sun.intensity);
            Shader.SetGlobalVector("_APC_ShadeDir", -sun.transform.forward);
            sun.transform.rotation = SunShadows.Rotation(sun.transform.rotation);
            cam.orthographicSize = Mathf.Max(cam.orthographicSize, startHalfWidth / cam.aspect);
            Add(featured, featuredRadius);
            Add(others, othersRadius);
        }

        void OnDestroy() => OutlinePasses.Enabled = outlineBefore;

        void Add(Transform group, float radius)
        {
            foreach (Transform body in group)
                walkers.Add(new Walker
                {
                    Body = body, Animator = body.GetComponentInChildren<Animator>(), Box = body.Find("Box").gameObject, Home = body.position, Radius = radius,
                    RestUntil = Time.time + Random.Range(0f, rest.y),
                });
        }

        void Update()
        {
            foreach (var w in walkers) Wander(w);
            MoveCamera();
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.oKey.wasPressedThisFrame) OutlinePasses.Enabled = !OutlinePasses.Enabled;
        }

        void LateUpdate() => shadows.OnLateUpdate(); // Ticker가 없는 씬

        void Wander(Walker w)
        {
            if (!w.Walking)
            {
                if (Time.time < w.RestUntil) return;
                var offset = Random.insideUnitCircle * w.Radius;
                w.Goal = w.Home + new Vector3(offset.x, 0f, offset.y);
                Play(w, true);
            }
            var to = w.Goal - w.Body.position;
            if (to.sqrMagnitude < 0.0001f)
            {
                w.RestUntil = Time.time + Random.Range(rest.x, rest.y);
                Play(w, false);
                return;
            }
            w.Body.position = Vector3.MoveTowards(w.Body.position, w.Goal, walkSpeed * Time.deltaTime);
            w.Body.rotation = Quaternion.RotateTowards(w.Body.rotation, Quaternion.LookRotation(to), turnSpeed * Time.deltaTime);
        }

        void Play(Walker w, bool walking)
        {
            w.Walking = walking;
            w.Animator.speed = walking ? walkSpeed / animationSpeed : 1f;
            w.Animator.CrossFadeInFixedTime(carrying ? (walking ? CarryMove : CarryIdle) : walking ? Walk : Idle, CrossFade);
        }

        void OnGUI()
        {
            var unit = Mathf.Min(Screen.width, Screen.height) / 100f;
            var style = new GUIStyle(GUI.skin.button) { fontSize = Mathf.RoundToInt(unit * 4f) };
            if (!GUI.Button(new Rect(unit * 3f, unit * 3f, unit * 34f, unit * 10f), carrying ? "상자 내려놓기" : "상자 들기", style)) return;
            carrying = !carrying;
            foreach (var w in walkers)
            {
                w.Box.SetActive(carrying);
                Play(w, w.Walking);
            }
        }

        void MoveCamera()
        {
            var pointer = Pointer.current;
            if (pointer != null)
            {
                var now = pointer.position.ReadValue();
                // 누른 바닥 지점이 손가락을 따라온다
                if (pointer.press.isPressed && !pointer.press.wasPressedThisFrame) cam.transform.position += Ground(lastPointer) - Ground(now);
                lastPointer = now;
            }
            var scroll = Mouse.current != null ? Mouse.current.scroll.ReadValue().y : 0f;
            if (scroll != 0f)
                cam.orthographicSize = Mathf.Clamp(cam.orthographicSize * (scroll > 0f ? zoomStep : 1f / zoomStep), zoom.x, zoom.y);
        }

        Vector3 Ground(Vector2 screen)
        {
            var ray = cam.ScreenPointToRay(screen);
            return ray.GetPoint(-ray.origin.y / ray.direction.y);
        }
    }
}
