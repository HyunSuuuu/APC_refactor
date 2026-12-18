using System.Collections.Generic;
using UnityEngine;
using VContainer;

namespace APC.Site
{
    /// <summary>
    /// 외곽 벽에 붙는 오브젝트의 벽 문 (M53-7 하차 · M53-8 상차, GDD 7.1 · 7.6): 이 자리(벽 줄 위)를 가운데로 `width`만큼 바깥 벽을 비운다.
    /// 바깥 방향 = 이 트랜스폼 −x (하차 모듈 트럭 쪽과 같은 규칙). 켜고 끄거나 옮기면(`MarkDirty`) SiteWalls가 다음 프레임에 벽을 다시 세운다.
    /// </summary>
    public sealed class WallDoor : MonoBehaviour
    {
        APC.Core.Registration<WallDoor> registration; // 켜진 동안 Registry<WallDoor>에 (R3-1, 옛 정적 목록)
        [Inject] void BindRegistry(APC.Core.Registry<WallDoor> registry) => registration.Bind(registry, this);
        [SerializeField, Min(0.5f), Tooltip("비우는 벽 폭 (m) = 입구 모델(P4 Exit) 폭 6m — 4m(몸체)면 양옆 1m씩 벽이 입구 기둥과 겹쳤다 (2026-12-16 사용자: 벽은 입구와 겹치면 안 됨)")] float width = 6f;



        /// <summary>벽 문이 바뀌었다 (SiteWalls가 읽고 지움).</summary>
        public static bool Dirty { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Dirty = false;
        }

        public float Width => width;

        /// <summary>바깥(트럭) 방향 (월드).</summary>
        public Vector3 Outward
        {
            get
            {
                var d = -transform.right;
                d.y = 0f;
                return d.normalized;
            }
        }

        /// <summary>옮긴 뒤 부른다 (배치 화면) — 켜고 끄기는 저절로.</summary>
        public static void MarkDirty() => Dirty = true;

        /// <summary>SiteWalls가 다시 세울 때 지운다.</summary>
        public static bool ConsumeDirty()
        {
            var was = Dirty;
            Dirty = false;
            return was;
        }

        void OnEnable()
        {
            registration.Enable(this);
            Dirty = true;
        }

        void OnDisable()
        {
            registration.Disable(this);
            Dirty = true;
        }
    }
}
