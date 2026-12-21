using APC.Cameras;
using APC.Controls;
using APC.Core;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace APC.UI
{
    /// <summary>
    /// HUD 우하단 카메라 버튼 (GDD 3.2, 12.1). 추적 ↔ 자유 모드를 바꾸고, 자유 모드에서는 조이스틱을 끈다.
    /// 자유 모드에서는 버튼이 **'내 캐릭터로'** 가 된다. 다른 UI 진입 시 숨긴다.
    /// </summary>
    [RequireComponent(typeof(Button))]
    public sealed class CameraModeButton : MonoBehaviour
    {
        APC.Core.Registration<CameraModeButton> registration; // 켜진 동안 Registry<CameraModeButton>에 (옛 Find — 남김 다시 고치기)
        [Inject] void BindRegistry(APC.Core.Registry<CameraModeButton> registry) => registration.Bind(registry, this);

        [Inject] APC.Core.GameManager gameManager; // R2-5
        [Inject] APC.UI.ObjectPlacer objectPlacer; // R2-5
        [SerializeField] CameraRig cameraRig;
        [SerializeField] FloatingJoystick joystick;
        [SerializeField] TMP_Text label;
        [SerializeField] string followLabel = "카메라";
        [SerializeField] string freeLabel = "내 캐릭터로";
        [SerializeField, Tooltip("추적 모드 아이콘 (카메라) — 자식, 크기 · 위치는 씬에서")] GameObject followIcon;
        [SerializeField, Tooltip("자유 모드 '내 캐릭터로' 아이콘 (사람) — 자식, 크기 · 위치는 씬에서")] GameObject freeIcon;

        void Start()
        {
            GetComponent<Button>().onClick.AddListener(cameraRig.ToggleMode);

            cameraRig.Mode
                .Subscribe(mode =>
                {
                    var free = mode == CameraMode.Free;
                    joystick.InputEnabled = !free;
                    if (label != null) label.text = free ? freeLabel : followLabel;
                    if (followIcon != null) followIcon.SetActive(!free);
                    if (freeIcon != null) freeIcon.SetActive(free);
                })
                .AddTo(this);

            if (gameManager != null)
            {
                gameManager.State
                    .Subscribe(state =>
                    {
                        var show = state == GameState.Playing && (objectPlacer == null || !objectPlacer.IsActive);
                        gameObject.SetActive(show);
                    })
                    .AddTo(this);
            }
        }

        void OnEnable() => registration.Enable(this);
        void OnDisable() => registration.Disable(this);
    }
}
