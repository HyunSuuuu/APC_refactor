using APC.Cameras;
using R3;
using UnityEngine;
using VContainer;

namespace APC.Visuals
{
    /// <summary>
    /// 털 층 LOD (M50-10, 2026-12-14): 줌아웃(`CameraRig.ZoomedOut` — 외곽선 · 발자국과 같은 기준)이면 털 렌더러를 끈다. 몸체(`Sofa`)는 남는다.
    /// `LODGroup`은 화질마다 lodBias가 달라(Mobile 1 · PC 2) 꺼지는 거리가 어긋나서 안 쓴다.
    /// </summary>
    [RequireComponent(typeof(Renderer))]
    public sealed class FurLod : MonoBehaviour
    {
        [Inject] APC.Cameras.CameraRig cameraRig; // R2-5
        void Start()
        {
            if (cameraRig == null) return;
            var fur = GetComponent<Renderer>();
            cameraRig.ZoomedOut.Subscribe(far => fur.enabled = !far).AddTo(this);
        }
    }
}
