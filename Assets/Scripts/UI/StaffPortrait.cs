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
        static readonly int OutsideShade = Shader.PropertyToID("_DayExteriorShade"), InsideShade = Shader.PropertyToID("_DayInteriorShade"), DoorLight = Shader.PropertyToID("_DoorLightStrength"), LightFrom = Shader.PropertyToID("_APC_ShadeDir");
        static readonly Vector4 FrontLight = new Vector3(0.25f, 0.6f, 0.75f).normalized; // 카메라(+z) 쪽 위 — 게임 빛은 시점 회전을 따라 돌아 얼굴이 그늘졌다 `임시`
        const float CenterY = 1.06f, HalfHeight = 0.64f;     // 머리 + 상반신 위쪽 (모델 키 약 1.6m) `임시`

        public static void Capture(GameObject model, RenderTexture target, Color background)
        {
            var copy = Object.Instantiate(model, Studio, Quaternion.identity);
            var cameraObject = new GameObject(nameof(StaffPortrait));
            // 밤 · 파산에도 낮 색으로 찍는다 (`APC_DayTint.hlsl`). 값은 linear 그대로라 색이 아니라 벡터로 오간다
            var (outside, inside, door, light) = (Shader.GetGlobalVector(OutsideShade), Shader.GetGlobalVector(InsideShade), Shader.GetGlobalFloat(DoorLight), Shader.GetGlobalVector(LightFrom));
            try
            {
                Shader.SetGlobalVector(OutsideShade, Vector4.zero);
                Shader.SetGlobalVector(InsideShade, Vector4.zero);
                Shader.SetGlobalFloat(DoorLight, 0f);
                Shader.SetGlobalVector(LightFrom, FrontLight);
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
                Shader.SetGlobalVector(OutsideShade, outside);
                Shader.SetGlobalVector(InsideShade, inside);
                Shader.SetGlobalFloat(DoorLight, door);
                Shader.SetGlobalVector(LightFrom, light);
                copy.SetActive(false); // Destroy는 프레임 끝 — 그 전에 다른 카메라에 안 잡히게
                Object.Destroy(copy);
                Object.Destroy(cameraObject);
            }
        }
    }
}
