using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace APC.UI
{
    /// <summary>고용 팝업의 지원자 카드 (UI 문서 38): 얼굴 · 이름 · 고용금 · 일급 · [능력치 보기]. 카드를 누르면 고른다.</summary>
    public sealed class StaffHireCard : MonoBehaviour
    {
        [SerializeField] Button button, stats;
        [SerializeField, Tooltip("고른 카드 테두리")] GameObject outline;
        [SerializeField, Tooltip("고용한 카드에 찍히는 도장")] RectTransform stamp;
        [SerializeField] RawImage face;
        [SerializeField] TMP_Text nameLabel, cost, wage;

        public void Show(string title, Texture photo, int hireCost, int dayWage, bool hired, bool picked, UnityAction pick, UnityAction openStats)
        {
            nameLabel.text = title;
            face.texture = photo;
            face.enabled = photo != null;
            cost.text = hireCost == 0 ? "고용금 무료" : $"고용금 {hireCost:N0}";
            wage.text = $"일급 {dayWage:N0}";
            outline.SetActive(picked);
            stamp.gameObject.SetActive(hired);
            cost.enabled = wage.enabled = !hired; // 속이 빈 도장 자국이 이 글자 자리에 찍힌다
            button.interactable = !hired;
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(pick);
            stats.onClick.RemoveAllListeners();
            stats.onClick.AddListener(openStats);
        }

        /// <summary>도장을 쾅 찍는다.</summary>
        public void Stamp()
        {
            stamp.DOKill(true);
            stamp.DOScale(1f, 0.22f).From(2.4f).SetEase(Ease.InQuad).SetUpdate(true).SetLink(gameObject)
                .OnComplete(() => transform.DOPunchScale(Vector3.one * -0.05f, 0.2f, 6).SetUpdate(true).SetLink(gameObject));
        }
    }
}
