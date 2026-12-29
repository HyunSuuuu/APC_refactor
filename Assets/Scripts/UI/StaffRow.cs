using APC.Staff;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace APC.UI
{
    /// <summary>관리 팝업의 알바 한 줄 (UI 문서 42): 얼굴 · 이름 · 직무 · 스트레스 게이지 + [능력치] · [해고하기].</summary>
    public sealed class StaffRow : MonoBehaviour
    {
        [SerializeField] RawImage face;
        [SerializeField] TMP_Text nameLabel, role;
        [SerializeField, Tooltip("오른쪽 앵커가 값만큼 늘어난다")] RectTransform stress;
        [SerializeField] Button stats, fire;

        StaffWorker worker;

        public void Show(StaffWorker shown, Texture photo, string roleText, bool canFire, UnityAction openStats, UnityAction askFire)
        {
            worker = shown;
            face.texture = photo;
            face.enabled = photo != null;
            nameLabel.text = worker.DisplayName;
            role.text = roleText;
            fire.interactable = canFire;
            stats.onClick.RemoveAllListeners();
            stats.onClick.AddListener(openStats);
            fire.onClick.RemoveAllListeners();
            fire.onClick.AddListener(askFire);
            RefreshStress();
        }

        public void RefreshStress()
        {
            if (worker != null) stress.anchorMax = new Vector2(Mathf.Clamp01(worker.Stress.Value / worker.Stress.Max), 1f);
        }
    }
}
