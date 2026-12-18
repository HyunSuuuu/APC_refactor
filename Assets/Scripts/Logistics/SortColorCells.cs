using R3;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace APC.Logistics
{
    /// <summary>
    /// 색 라인 켜기 (M45-3 분류 모듈 색 칸 → M54-1 분류 작업대 색 라인, GDD 7.2a): 그 색 지역(회사 `UnlockLevel`)이 열리면 그 라인의 보관(`Sorted`)을 켠다.
    /// 잠긴 라인은 보관을 꺼 두고 바닥 선(`Image`, 라인 부모 아래)을 회색으로 칠한다. 레벨은 오르기만 하니 한 번 켠 라인은 끄지 않는다. 작업대 · 옛 모듈 뿌리에 붙는다.
    /// </summary>
    public sealed class SortColorCells : MonoBehaviour
    {
        [Inject] APC.Core.LevelProgress levelProgress; // R2-5
        [Inject] APC.Data.GameDatabase gameDatabase; // R2-5
        [SerializeField, Tooltip("잠긴 색 라인 바닥 선 색")] Color lockedColor = new(0.55f, 0.55f, 0.55f, 1f);

        void Start() => levelProgress.Level.Subscribe(_ => Refresh()).AddTo(this); // 구독하자마자 한 번 불린다

        void Refresh()
        {
            var database = gameDatabase;
            var level = levelProgress.Level.CurrentValue;
            foreach (var storage in GetComponentsInChildren<SharedStorage>(true))
            {
                if (storage.Kind != StorageKind.Sorted) continue;
                var company = storage.Item != null ? database.GetCompanyOf(storage.Item) : null;
                var open = company != null && company.UnlockLevel <= level;
                if (open && !storage.gameObject.activeSelf) storage.gameObject.SetActive(true);
                Tint(storage.transform.parent, open); // 라인 = 보관의 부모 (바닥 선 + 보관)
            }
        }

        // 라인 바닥 선: 처음 색을 기억해 두고, 잠기면 회색
        void Tint(Transform line, bool open)
        {
            foreach (var image in line.GetComponentsInChildren<Image>(true))
            {
                if (image.GetComponentInParent<SharedStorage>(true) != null) continue; // 보관 쪽 그림은 건드리지 않음
                if (!original.ContainsKey(image)) original[image] = image.color;
                image.color = open ? original[image] : lockedColor;
            }
        }

        readonly System.Collections.Generic.Dictionary<Image, Color> original = new();
    }
}
