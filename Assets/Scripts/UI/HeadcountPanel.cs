using APC.Core;
using APC.Data;
using APC.Economy;
using APC.Staff;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace APC.UI
{
    /// <summary>
    /// 알바 수 화면 (성 맵 인사 책상, 2026-12-23 사용자): 직무마다 원하는 수를 누르거나 직접 입력하고 [적용]하면 모자란 만큼 고용, 넘치는 만큼 해고한다.
    /// 배치 페이지(`RosterPanel`) 자리를 대신 쓴다 — 가로 · 세로 크기에 맞춰 코드로 짓는다.
    /// R15: 만든 뒤 켜기 전에 주입한다 (원본 정적 StaffService · GameManager.Instance).
    /// </summary>
    public sealed class HeadcountPanel : MonoBehaviour
    {
        [Inject] StaffService staff;
        [Inject] Wallet wallet;
        [Inject] GameDatabase database;

        static readonly (StaffRole role, string name, string job)[] Rows =
        {
            (StaffRole.Unload, "하차", "트럭에서 팔레트로"), (StaffRole.Scan, "분류", "팔레트에서 분류기로"), (StaffRole.Sort, "운반", "선반으로"),
            (StaffRole.Pick, "상차", "선반에서 트럭으로"), (StaffRole.Wrap, "랩핑", "상자 4개를 묶기"), (StaffRole.Repair, "수리", "고장 난 선반 고치기"),
        };
        static readonly Color Ink = new Color32(84, 62, 66, 255), Teal = new Color32(40, 128, 130, 255), Red = new Color32(236, 92, 88, 255), Cream = new Color32(255, 240, 216, 255);

        readonly int[] wanted = new int[Rows.Length];
        readonly TMP_InputField[] inputs = new TMP_InputField[Rows.Length];
        readonly TMP_Text[] limits = new TMP_Text[Rows.Length];
        TMP_Text total, summary, applyLabel;
        Button apply;
        TMP_FontAsset font;
        Sprite sprite;

        /// <summary>배치 페이지의 옛 내용을 끄고 이 화면으로 바꾼다.</summary>
        public static void Replace(GameObject rosterPage)
        {
            if (rosterPage.GetComponentInChildren<HeadcountPanel>(true) != null) return;
            var font = rosterPage.GetComponentInChildren<TMP_Text>(true).font;
            var sprite = rosterPage.GetComponentInChildren<Button>(true).image.sprite;
            var attic = new GameObject("Old", typeof(RectTransform)).transform; // 꺼진 부모 밑으로 — 옛 배치 화면이 스스로 다시 켜도 안 보인다
            attic.gameObject.SetActive(false);
            for (var i = rosterPage.transform.childCount - 1; i >= 0; i--) rosterPage.transform.GetChild(i).SetParent(attic, false);
            attic.SetParent(rosterPage.transform, false);
            var go = new GameObject("Headcount", typeof(RectTransform));
            go.SetActive(false); // 글꼴을 넣은 뒤 OnEnable이 돌게
            go.transform.SetParent(rosterPage.transform, false);
            var rt = (RectTransform)go.transform;
            (rt.anchorMin, rt.anchorMax, rt.offsetMin, rt.offsetMax) = (Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var panel = go.AddComponent<HeadcountPanel>();
            (panel.font, panel.sprite) = (font, sprite);
            Spawn.Inject(go); // 꺼진 채 — OnEnable 전에
            panel.Build(((RectTransform)rosterPage.transform).rect.size);
            go.SetActive(true);
        }

        void Build(Vector2 page)
        {
            var portrait = page.y > page.x;
            var need = portrait ? 640f + 230f * Rows.Length : 520f + 150f * Rows.Length; // 제목 · 단추까지의 높이
            var fit = Mathf.Min(1f, page.y / need); // 직무가 많아 종이를 넘으면 위쪽을 맞춰 통째로 줄인다
            var root = (RectTransform)transform;
            root.pivot = new Vector2(0.5f, 1f);
            root.localScale = Vector3.one * fit;
            page /= fit;
            var width = Mathf.Min(page.x - 130f, 1240f);
            var rowHeight = portrait ? 230f : 150f;
            var top = portrait ? -190f : -150f;
            total = Text(transform, "Total", new Vector2(0f, top), new Vector2(width, 60f), 40f, TextAlignmentOptions.Center);
            for (var i = 0; i < Rows.Length; i++)
            {
                var index = i;
                var row = Box(transform, Rows[i].role.ToString(), new Vector2(0f, top - 70f - rowHeight * (i + 0.5f)), new Vector2(width, rowHeight - 18f), Cream);
                var half = width * 0.5f;
                var bar = Box(row, "Color", new Vector2(-half + 16f, 0f), new Vector2(16f, rowHeight - 50f), database.Staff.GetRoleColor(Rows[i].role), true);
                bar.GetComponent<Image>().raycastTarget = false;
                var textY = portrait ? 52f : 0f;
                Text(row, "Name", new Vector2(portrait ? -half + 200f : -half + 190f, textY + (portrait ? 0f : 22f)), new Vector2(300f, 60f), 46f, TextAlignmentOptions.Left, true).text = $"<b>{Rows[i].name}</b>";
                Text(row, "Job", new Vector2(portrait ? half - 290f : -half + 190f, textY + (portrait ? 0f : -30f)), new Vector2(portrait ? 520f : 300f, 44f), 28f, portrait ? TextAlignmentOptions.Right : TextAlignmentOptions.Left, true).text = Rows[i].job;
                // [−10] [−1] 입력 [+1] [+10]
                var y = portrait ? -42f : 0f;
                var center = portrait ? 0f : half - 420f;
                Step(row, "-10", index, -10, new Vector2(center - 350f, y));
                Step(row, "-1", index, -1, new Vector2(center - 225f, y));
                inputs[i] = Input(row, new Vector2(center - 45f, y), new Vector2(210f, 96f));
                inputs[i].onEndEdit.AddListener(text => Want(index, int.TryParse(text, out var n) ? n : wanted[index]));
                limits[i] = Text(row, "Limit", new Vector2(center + 112f, y), new Vector2(100f, 60f), 32f, TextAlignmentOptions.Left, true);
                Step(row, "+1", index, 1, new Vector2(center + 225f, y));
                Step(row, "+10", index, 10, new Vector2(center + 350f, y));
            }
            var bottom = top - 70f - rowHeight * Rows.Length;
            summary = Text(transform, "Summary", new Vector2(0f, bottom - (portrait ? 60f : 36f)), new Vector2(width, 60f), 36f, TextAlignmentOptions.Center);
            var buttons = bottom - (portrait ? 170f : 118f);
            Button(transform, "모두 0", new Vector2(-width * 0.36f, buttons), new Vector2(width * 0.24f, 100f), Red, () => WantAll(false));
            Button(transform, "모두 최대", new Vector2(-width * 0.08f, buttons), new Vector2(width * 0.26f, 100f), Ink, () => WantAll(true));
            apply = Button(transform, "적용", new Vector2(width * 0.3f, buttons), new Vector2(width * 0.4f, 116f), Teal, Apply);
            applyLabel = apply.GetComponentInChildren<TMP_Text>();
        }

        void Start()
        {
            staff.OnWorkersChanged.Subscribe(_ => Refresh()).AddTo(this);
            wallet.Cash.Subscribe(_ => Refresh()).AddTo(this);
        }

        void OnEnable()
        {
            for (var i = 0; i < Rows.Length; i++) wanted[i] = staff.CountRole(Rows[i].role);
            Refresh();
        }

        void Want(int i, int count)
        {
            wanted[i] = Mathf.Clamp(count, 0, staff.SlotCount(Rows[i].role));
            Refresh();
        }

        void WantAll(bool most)
        {
            for (var i = 0; i < Rows.Length; i++) wanted[i] = most ? staff.SlotCount(Rows[i].role) : 0;
            Refresh();
        }

        void Refresh()
        {
            int hire = 0, fire = 0;
            for (var i = 0; i < Rows.Length; i++)
            {
                var change = wanted[i] - staff.CountRole(Rows[i].role);
                if (change > 0) hire += change;
                else fire -= change;
                inputs[i].SetTextWithoutNotify(wanted[i].ToString());
                limits[i].text = $"/ {staff.SlotCount(Rows[i].role)}";
            }
            total.text = $"지금 일하는 알바 {staff.Workers.Count - staff.CountReserve()}명" + (staff.CountReserve() > 0 ? $" · 미분류 {staff.CountReserve()}명" : "");
            var cost = Mathf.Max(0, hire - staff.CountReserve()) * staff.BulkHireCost; // 미분류 알바부터 쓴다
            var enough = wallet.Cash.CurrentValue >= cost;
            summary.text = hire == 0 && fire == 0 ? "바꿀 수를 정하세요"
                : (hire > 0 ? $"고용 {hire}명 (₩{cost:N0})" : "") + (hire > 0 && fire > 0 ? "  ·  " : "") + (fire > 0 ? $"해고 {fire}명" : "") + (enough ? "" : "  <color=#D94A46>돈이 모자라요</color>");
            apply.interactable = (hire > 0 || fire > 0) && enough;
            applyLabel.color = apply.interactable ? Color.white : new Color(1f, 1f, 1f, 0.6f);
        }

        void Apply()
        {
            var goal = (int[])wanted.Clone(); // 고용 · 해고마다 Refresh가 불린다
            for (var i = 0; i < Rows.Length; i++) staff.SetHeadcount(Rows[i].role, goal[i]);
            OnEnable();
        }

        // ── 부품 ──

        void Step(Transform row, string label, int index, int amount, Vector2 at) => Button(row, label, at, new Vector2(112f, 96f), amount < 0 ? Red : Teal, () => Want(index, wanted[index] + amount), true);

        RectTransform Box(Transform parent, string name, Vector2 at, Vector2 size, Color color, bool middle = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rt = Place(go, parent, at, size, middle);
            var image = go.GetComponent<Image>();
            (image.sprite, image.type, image.color) = (sprite, Image.Type.Sliced, color);
            return rt;
        }

        static RectTransform Place(GameObject go, Transform parent, Vector2 at, Vector2 size, bool middle)
        {
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, middle ? 0.5f : 1f);
            (rt.sizeDelta, rt.anchoredPosition) = (size, at);
            return rt;
        }

        TMP_Text Text(Transform parent, string name, Vector2 at, Vector2 size, float fontSize, TextAlignmentOptions align, bool middle = false)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var text = go.AddComponent<TextMeshProUGUI>();
            Place(go, parent, at, size, middle);
            (text.font, text.fontSize, text.alignment, text.color, text.raycastTarget) = (font, fontSize, align, Ink, false);
            return text;
        }

        Button Button(Transform parent, string label, Vector2 at, Vector2 size, Color color, UnityEngine.Events.UnityAction click, bool middle = false)
        {
            var box = Box(parent, label, at, size, color, middle);
            var button = box.gameObject.AddComponent<Button>();
            button.targetGraphic = box.GetComponent<Image>();
            button.onClick.AddListener(click);
            var text = Text(box, "Label", Vector2.zero, size, 38f, TextAlignmentOptions.Center, true);
            (text.text, text.color) = ($"<b>{label}</b>", Color.white);
            return button;
        }

        TMP_InputField Input(Transform parent, Vector2 at, Vector2 size)
        {
            var box = Box(parent, "Input", at, size, Color.white, true);
            box.gameObject.SetActive(false); // textComponent를 넣기 전에 켜지면 오류
            var text = Text(box, "Text", Vector2.zero, size, 50f, TextAlignmentOptions.Center, true);
            var input = box.gameObject.AddComponent<TMP_InputField>();
            (input.textViewport, input.textComponent, input.contentType, input.characterLimit) = (box, text, TMP_InputField.ContentType.IntegerNumber, 3);
            (input.fontAsset, input.pointSize, input.onFocusSelectAll) = (font, 50f, true);
            box.gameObject.SetActive(true);
            return input;
        }
    }
}
