using UnityEngine;

namespace APC.UI
{
    /// <summary>
    /// 알바 증명사진 (2026-12-16): 켜진 모델(유니폼 · 코스튬)을 멀리 떨어진 곳에 복제해 정면 상반신을 한 장 찍고 바로 지운다.
    /// 걷는 중이어도 복제본은 기본(서 있는) 자세다.
    /// </summary>
    public static class StaffPortrait
    {
        static readonly Vector3 Studio = new(0f, -500f, 0f); // 맵 · 다른 카메라에 안 보이는 곳
        const float CenterY = 1.06f, HalfHeight = 0.64f;     // 머리 + 상반신 위쪽 (모델 키 약 1.6m) `임시`

        public static void Capture(GameObject model, RenderTexture target, Color background)
        {
            var copy = Object.Instantiate(model, Studio, Quaternion.identity);
            var cameraObject = new GameObject(nameof(StaffPortrait));
            try
            {
                copy.SetActive(true);
                foreach (var skin in copy.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.updateWhenOffscreen = true;
                var baked = copy.GetComponentInChildren<Visuals.BoneSkin>();
                if (baked != null) baked.Play(Animator.StringToHash("idle"));
                else if (copy.TryGetComponent<Animator>(out var animator))
                {
                    animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    animator.Rebind();
                    animator.Update(0f);
                }

                var camera = cameraObject.AddComponent<Camera>();
                camera.enabled = false;
                camera.orthographic = true;
                camera.orthographicSize = HalfHeight;
                camera.nearClipPlane = 0.1f;
                camera.farClipPlane = 10f;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = background;
                camera.transform.SetPositionAndRotation(Studio + new Vector3(0f, CenterY, 4f), Quaternion.Euler(0f, 180f, 0f));
                camera.targetTexture = target;
                camera.Render();
                camera.targetTexture = null;
            }
            finally
            {
                copy.SetActive(false); // Destroy는 프레임 끝 — 그 전에 다른 카메라에 안 잡히게
                Object.Destroy(copy);
                Object.Destroy(cameraObject);
            }
        }
    }
}
