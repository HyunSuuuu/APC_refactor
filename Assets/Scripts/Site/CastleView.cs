using APC.Data;
using APC.Logistics;
using DG.Tweening;
using R3;
using UnityEngine;
using VContainer;

namespace APC.Site
{
    /// <summary>
    /// 땅 가운데 성 (전체 맵, 2026-12-23 사용자): 저금통(`PiggyBankView`)을 이어받은 메인 업그레이드 — 앞 발판을 채우면 땅이 넓어지고 작은 성 → 중간 성 → 큰 성으로 자란다.
    /// 모델은 메뉴 `APC/Art/Build Castle`이 굽는다. R15: 원본 정적 SiteExpansion · GameManager.Instance → 주입.
    /// </summary>
    public sealed class CastleView : MonoBehaviour
    {
        [Inject] SiteExpansion siteExpansion;
        [Inject] GameDatabase database;
        [Inject] Vfx.VfxPool vfx;

        [SerializeField, Tooltip("작은 성 · 중간 성 · 큰 성 (땅 단계 차례)")] GameObject[] models;
        [SerializeField, Tooltip("성마다 막는 크기 (x · z m)")] Vector2[] bodies;
        [SerializeField] BoxCollider body;

        int shown = -1;

        void Start() => siteExpansion?.Stage.Subscribe(Show).AddTo(this);

        void Show(int stage)
        {
            var index = Mathf.Clamp(stage, 1, models.Length) - 1;
            if (index == shown) return;
            for (var i = 0; i < models.Length; i++) models[i].SetActive(i == index);
            body.size = new Vector3(bodies[index].x, 4f, bodies[index].y);
            if (shown >= 0) Grow(models[index].transform);
            shown = index;
        }

        /// <summary>연기 속에서 아래부터 쑥 솟는다.</summary>
        void Grow(Transform model)
        {
            var smoke = database.Logistics.OverflowSmoke;
            for (var i = 0; i < 8; i++)
            {
                var at = transform.position + Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward * (body.size.x * 0.5f) + Vector3.up * 0.8f;
                vfx?.Play(smoke, at, 2f, 14, 0.25f, showZoomedOut: true);
            }
            model.DOKill(true);
            model.localScale = new Vector3(1.15f, 0f, 1.15f);
            DOTween.Sequence().SetLink(model.gameObject).SetUpdate(true) // 새 땅을 보여 주는 동안 시간이 멈춘다
                .Append(model.DOScaleY(1.18f, 0.55f).SetEase(Ease.OutCubic))
                .Join(model.DOScaleX(0.94f, 0.55f)).Join(model.DOScaleZ(0.94f, 0.55f))
                .Append(model.DOScale(Vector3.one, 0.5f).SetEase(Ease.OutBounce));
        }
    }
}
