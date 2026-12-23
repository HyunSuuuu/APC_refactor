using APC.Core;
using DG.Tweening;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace APC.Economy
{
    /// <summary>
    /// 사무실(사장실) 투명 저금통 (M28-1, 기획 발표 PPT): **장 확장 발판에 넣은 돈**(SiteExpansion.Pad.Paid)만큼 지폐 층이 **3단계**(`EconomyConfig.piggyStepCount`)로 차오른다
    /// (`layers`가 있으면 층을 켜고, 없으면 `fill` 높이). 가득 = 확장 비용. 장이 넓어지면 비워진다. 돈이 들어올 때마다 통이 살짝 튄다.
    /// 옛 (M26 이전): 이번 파트 주운 돈 → 정산 때 비움.
    /// </summary>
    public sealed class PiggyBankView : MonoBehaviour
    {
        APC.Core.Registration<PiggyBankView> registration; // 켜진 동안 Registry<PiggyBankView>에 (옛 Find — 남김 다시 고치기)
        [Inject] void BindRegistry(APC.Core.Registry<PiggyBankView> registry) => registration.Bind(registry, this);

        [Inject] APC.Characters.PlayerMover playerMover; // R2-5
        [Inject] APC.Core.LevelProgress levelProgress; // R2-5
        [Inject] APC.Data.GameDatabase database; // R2-5
        [Inject] APC.Site.SiteExpansion siteExpansion; // R2-5
        [Inject] APC.Site.FullMap fullMap; // 전체 맵 프로토타입 씬에만 (R14, 옛 FullMap.Instance)
        [SerializeField, Tooltip("동전 층 (y 크기로 높이 조절, 피벗은 바닥). layers가 있으면 쓰지 않는다")] Transform fill;
        [SerializeField, Tooltip("지폐 층 (아래부터, 단계 수만큼). 있으면 단계만큼 켠다 (모델이 찌그러지지 않게)")] GameObject[] layers;
        [SerializeField, Tooltip("튀는 대상 (유리 통)")] Transform jar;
        [SerializeField] TMP_Text amountLabel;
        [SerializeField, Min(0.01f), Tooltip("가득 찼을 때 동전 층 높이 (y 크기)")] float fullHeight = 1f;
        [Header("안내 말풍선 (M42-3)")]
        [SerializeField, Tooltip("플레이어가 가까이 오면 저금통 위에 보이는 글자")] string hintText = "발판에 돈을 넣어 가득 채우면\n공장이 넓어져요";
        [SerializeField, Min(0f), Tooltip("이 거리(m) 안에 플레이어가 있으면 보임 `임시`")] float hintRadius = 3f;
        [SerializeField, Min(0f), Tooltip("말풍선 높이 (저금통 바닥 기준 m). 말풍선 아래 끝이 저금통 · 금액 글자(3.1m) 위로 — 45° 시점에서 5.5 `임시`")] float hintHeight = 5.5f;
        [Header("다음 확장 필요 레벨 (M43-4) — 말풍선 마지막 줄")]
        [SerializeField, Tooltip("누적 금액(레벨)을 달성했을 때 레벨 줄 색 `임시`")] Color levelReadyColor = new(0.1f, 0.6f, 0.25f);

        int lastStep = -1;
        int lastAmount;
        GameObject hint;
        TMP_Text hintLabel;
        int shownNeed = -1;
        bool shownReady;
        readonly System.Collections.Generic.List<Material> onTop = new();
        Transform player;
        Camera cam;

        void Start()
        {
            hint = BuildHint();
            if (HasLayers) foreach (var layer in layers) layer.SetActive(false);
            else fill.localScale = new Vector3(fill.localScale.x, 0f, fill.localScale.z);
            lastAmount = -1;
        }

        void Update()
        {
            var pad = siteExpansion != null ? siteExpansion.Pad : null;
            var amount = pad != null ? pad.Paid : 0;
            if (amount != lastAmount) Refresh(amount, pad != null ? Mathf.Max(1, pad.Cost) : 1);
            UpdateHint(pad != null);
        }

        void OnDestroy()
        {
            foreach (var material in onTop) Destroy(material);
        }

        /// <summary>월드 캔버스 그래픽을 깊이 검사 없이(벽보다 앞에) 그린다 — UI · TMP 셰이더의 `unity_GUIZTestMode`를 재질 복사본에서 Always로.</summary>
        void DrawOnTop(GameObject root)
        {
            foreach (var graphic in root.GetComponentsInChildren<Graphic>(true))
            {
                if (graphic is TMP_Text text)
                {
                    var material = new Material(text.fontSharedMaterial);
                    material.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);
                    text.fontSharedMaterial = material;
                    onTop.Add(material);
                }
                else
                {
                    var material = new Material(graphic.defaultMaterial);
                    material.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);
                    graphic.material = material;
                    onTop.Add(material);
                }
            }
        }

        /// <summary>플레이어가 hintRadius 안이고 확장 발판이 있을 때(마지막 장이면 없음)만 말풍선. 카메라를 본다.</summary>
        void UpdateHint(bool hasPad)
        {
            if (player == null && Time.frameCount % 30 == 0)
            {
                var mover = playerMover; // R2-5: 옛 FindFirstObjectByType
                if (mover != null) player = mover.transform;
            }
            var offset = player != null ? player.position - transform.position : Vector3.positiveInfinity;
            offset.y = 0f;
            var show = hasPad && offset.sqrMagnitude <= hintRadius * hintRadius;
            if (hint.activeSelf != show)
            {
                hint.SetActive(show);
                if (show)
                {
                    hint.transform.DOKill();
                    hint.transform.localScale = Vector3.zero;
                    hint.transform.DOScale(0.015f, 0.2f).SetEase(Ease.OutBack).SetLink(hint);
                }
            }
            if (!show) return;
            UpdateHintLevel();
            if (cam == null) cam = Camera.main;
            hint.transform.position = transform.position + Vector3.up * hintHeight;
            if (cam != null) hint.transform.rotation = cam.transform.rotation;
        }

        /// <summary>말풍선 마지막 줄 '다음 확장 Lv.N' (M43-4 — M46-1부터 레벨 = 장이라 지금 레벨 + 1). 누적 조건이 되면 초록. 바뀔 때만 글자를 다시 짠다.</summary>
        void UpdateHintLevel()
        {
            var expansion = siteExpansion;
            if (expansion == null || expansion.IsMaxStage) return;
            var need = fullMap != null ? expansion.Stage.CurrentValue + 1 : levelProgress.Level.CurrentValue + 1;
            var ready = expansion.EarnedReady;
            if (need == shownNeed && ready == shownReady) return;
            shownNeed = need;
            shownReady = ready;
            var line = fullMap != null ? $"다음 확장 {expansion.NextStage.size.x} × {expansion.NextStage.size.y}" : $"다음 확장 Lv.{need}";
            if (ready) line = $"<color=#{ColorUtility.ToHtmlStringRGB(levelReadyColor)}>{line}</color>";
            hintLabel.text = hintText + "\n" + line;
        }

        /// <summary>월드 캔버스 말풍선 — 스캔 말풍선(ScanIndicator)과 같은 스프라이트 · 글꼴 (LogisticsConfig).</summary>
        GameObject BuildHint()
        {
            var config = database.Logistics;
            var go = new GameObject("PiggyHint", typeof(RectTransform), typeof(Canvas));
            go.transform.SetParent(transform, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 10;
            ((RectTransform)go.transform).sizeDelta = new Vector2(580f, 190f);

            var bubble = new GameObject("Bubble", typeof(RectTransform)).AddComponent<Image>();
            bubble.transform.SetParent(go.transform, false);
            bubble.rectTransform.sizeDelta = new Vector2(560f, 160f); // 3줄 (안내 2 + 레벨 1)
            bubble.sprite = config.ScanBubbleSprite;
            bubble.type = bubble.sprite != null && bubble.sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            bubble.raycastTarget = false;
            var tail = new GameObject("Tail", typeof(RectTransform)).AddComponent<Image>();
            tail.transform.SetParent(go.transform, false);
            tail.transform.SetAsFirstSibling();
            tail.rectTransform.anchoredPosition = new Vector2(0f, -80f);
            tail.rectTransform.sizeDelta = new Vector2(22f, 22f);
            tail.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            tail.raycastTarget = false;

            var text = new GameObject("Text", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            text.transform.SetParent(bubble.transform, false);
            if (config.ScanFont != null) text.font = config.ScanFont;
            text.text = hintText;
            hintLabel = text;
            text.fontSize = 30f;
            text.color = new Color(0.15f, 0.15f, 0.18f);
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;
            text.rectTransform.anchorMin = Vector2.zero;
            text.rectTransform.anchorMax = Vector2.one;
            text.rectTransform.offsetMin = new Vector2(16f, 8f);
            text.rectTransform.offsetMax = new Vector2(-16f, -8f);
            DrawOnTop(go); // 벽보다 앞에 (M43-4, 2026-12-08 사용자)
            go.SetActive(false);
            return go;
        }

        void Refresh(int amount, int full)
        {
            if (amountLabel == null) return;
            if (amount > 0) amountLabel.SetGrouped(amount);
            else amountLabel.text = "";

            var steps = database.Economy.PiggyStepCount;
            var step = amount <= 0 ? 0 : Mathf.Clamp(Mathf.CeilToInt((float)amount / full * steps), 1, steps);

            if (step != lastStep)
            {
                lastStep = step;
                if (HasLayers) ShowLayers(step * layers.Length / steps);
                else
                {
                    fill.DOKill();
                    fill.DOScaleY(fullHeight * step / steps, 0.3f).SetEase(Ease.OutBack).SetLink(gameObject);
                }
            }

            if (amount > lastAmount && lastAmount >= 0 && jar != null)
            {
                jar.DOKill(true);
                jar.DOPunchScale(new Vector3(0.08f, -0.06f, 0.08f), 0.25f, 6, 0.5f).SetLink(gameObject);
            }
            lastAmount = amount;
        }

        bool HasLayers => layers != null && layers.Length > 0;

        /// <summary>아래부터 count층을 켠다. 새로 켜지는 층은 팝.</summary>
        void ShowLayers(int count)
        {
            for (var i = 0; i < layers.Length; i++)
            {
                var on = i < count;
                if (on == layers[i].activeSelf) continue;
                layers[i].SetActive(on);
                if (!on) continue;
                var t = layers[i].transform;
                t.DOKill(true);
                t.DOPunchScale(Vector3.one * 0.2f, 0.3f, 6, 0.5f).SetLink(gameObject);
            }
        }

        void OnEnable() => registration.Enable(this);
        void OnDisable() => registration.Disable(this);
    }
}
