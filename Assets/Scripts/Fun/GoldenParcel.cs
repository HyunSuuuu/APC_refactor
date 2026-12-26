using APC.Data;
using APC.Site;
using APC.Staff;
using DG.Tweening;
using TMPro;
using UnityEngine;

namespace APC.Fun
{
    /// <summary>
    /// 황금 택배 (쿠키 클리커의 황금 쿠키): 가끔 보고 있는 곳에 금빛 상자가 낙하산으로 떨어진다. 사라지기 전에 누르거나 다가가면 알바 모두에게 잠깐 신나는 효과(`Boosts`).
    /// </summary>
    public sealed class GoldenParcel
    {
        const float DropSeconds = 4f, DropHeight = 15f, Reach = 1.7f, NameSeconds = 1.6f; // `임시`
        static readonly Color Gold = new(1f, 0.78f, 0.16f), Ribbon = new(0.93f, 0.33f, 0.27f);

        readonly FunPack fun;
        Transform box, chute;
        RectTransform label;
        TMP_Text text;
        Vector3 ground;
        float next = float.MaxValue, until, nameUntil;

        internal GoldenParcel(FunPack fun) => this.fun = fun;

        /// <summary>떨어지는 중이거나 바닥에서 기다린다.</summary>
        public bool Here => box != null;
        public Vector3 Position => ground;

        /// <summary>연 횟수.</summary>
        public int Opened { get; private set; }

        /// <summary>첫 출고부터 센다.</summary>
        internal void Wake()
        {
            if (next == float.MaxValue) Rest();
        }

        void Rest() => next = Time.time + Random.Range(fun.Config.GoldenEvery.x, fun.Config.GoldenEvery.y) / fun.Policy.Scale(p => p.luck);

        internal void Tick()
        {
            if (!fun.Config.Golden) return;
            if (!Here)
            {
                if (nameUntil > 0f) ShowName();
                else if (Time.time >= next) Drop();
                return;
            }
            FunPack.Pin(label, box.position + Vector3.up * 2.6f, 8f);
            if (fun.PlayerNear(ground, Reach) && box.position.y < 1f) Open();
            else if (Time.time >= until) Leave();
        }

        /// <summary>보고 있는 곳 가까이에 떨어뜨린다.</summary>
        public void Drop()
        {
            if (Here) return;
            var at = fun.Rig.ScreenToGround(new Vector2(Screen.width, Screen.height) * 0.5f, out var seen) ? seen : fun.Player.transform.position;
            if (!fun.Grid.IsCellOpen(fun.Grid.WorldToCell(at))) at = fun.Player.transform.position; // 부지 밖을 보고 있다
            var spread = Random.insideUnitCircle * 5f;
            ground = ShowWalker.Ground(fun.Grid, at + new Vector3(spread.x, 0f, spread.y));
            Build();
            box.position = ground + Vector3.up * DropHeight;
            box.DOMove(ground, DropSeconds).SetEase(Ease.OutSine).SetLink(box.gameObject).OnComplete(Landed);
            box.DORotate(new Vector3(0f, 180f, 0f), DropSeconds).SetLink(box.gameObject);
            until = Time.time + DropSeconds + fun.Config.GoldenStay;
            nameUntil = 0f;
            Label("톡!", Gold);
        }

        void Landed()
        {
            fun.Show.Smoke(ground + Vector3.up * 0.2f, 1f);
            chute.DOScale(new Vector3(1.3f, 0f, 1.3f), 0.3f).SetLink(chute.gameObject).OnComplete(() => Object.Destroy(chute.gameObject));
            box.DOPunchScale(new Vector3(0.25f, -0.25f, 0.25f), 0.6f, 4, 0.6f).SetLoops(-1).SetLink(box.gameObject); // 기다리는 동안 들썩인다
        }

        public void Open()
        {
            if (!Here) return;
            Opened++;
            fun.Quests.Add(QuestKind.Golden);
            fun.Show.Smoke(box.position + Vector3.up * 0.6f, 2.5f);
            Object.Destroy(box.gameObject);
            box = null;
            var boost = Pick();
            fun.Boosts.Start(boost);
            Label(boost.displayName + "!", boost.color);
            nameUntil = Time.time + NameSeconds;
            Rest();
        }

        void Leave()
        {
            Object.Destroy(box.gameObject);
            box = null;
            label.gameObject.SetActive(false);
            Rest();
        }

        void ShowName()
        {
            FunPack.Pin(label, ground + Vector3.up * (2.6f + 1.5f * (1f - (nameUntil - Time.time) / NameSeconds)), 14f);
            if (Time.time < nameUntil) return;
            nameUntil = 0f;
            label.gameObject.SetActive(false);
        }

        void Label(string words, Color color)
        {
            if (label != null) Object.Destroy(label.gameObject);
            label = ShowLabel.Create(fun.Labels.transform, words, color, new Color(0.3f, 0.15f, 0.05f), new Vector2(230f, 84f), 42f, Open);
            text = label.GetComponentInChildren<TMP_Text>();
            label.sizeDelta = new Vector2(Mathf.Max(150f, text.GetPreferredValues(words).x + 60f), 84f);
            FunPack.Pin(label, (Here ? box.position : ground) + Vector3.up * 2.6f, 8f);
        }

        BoostDefinition Pick()
        {
            BoostDefinition pick = null;
            var sum = 0f;
            foreach (var boost in fun.Config.Boosts)
            {
                sum += boost.weight;
                if (Random.value * sum <= boost.weight) pick = boost;
            }
            return pick;
        }

        void Build()
        {
            var paint = fun.Show.Paint;
            box = new GameObject("GoldenParcel").transform;
            box.SetParent(fun.Show.transform, false);
            MachinePart.Shape(PrimitiveType.Cube, box, new Vector3(0f, 0.5f, 0f), new Vector3(1.1f, 1f, 1.1f), Vector3.zero, Gold, paint);
            MachinePart.Shape(PrimitiveType.Cube, box, new Vector3(0f, 0.51f, 0f), new Vector3(0.26f, 1.02f, 1.14f), Vector3.zero, Ribbon, paint);
            MachinePart.Shape(PrimitiveType.Cube, box, new Vector3(0f, 0.51f, 0f), new Vector3(1.14f, 1.02f, 0.26f), Vector3.zero, Ribbon, paint);
            for (var side = -1; side <= 1; side += 2) // 리본
                MachinePart.Shape(PrimitiveType.Sphere, box, new Vector3(0.24f * side, 1.14f, 0f), new Vector3(0.46f, 0.26f, 0.3f), new Vector3(0f, 0f, 25f * side), Ribbon, paint);
            chute = new GameObject("Chute").transform;
            chute.SetParent(box, false);
            MachinePart.Shape(PrimitiveType.Sphere, chute, new Vector3(0f, 3.4f, 0f), new Vector3(3f, 1.4f, 3f), Vector3.zero, Color.white, paint);
            MachinePart.Shape(PrimitiveType.Sphere, chute, new Vector3(0f, 3.9f, 0f), new Vector3(1.4f, 0.6f, 1.4f), Vector3.zero, Gold, paint);
            for (var i = 0; i < 4; i++)
            {
                var rim = Quaternion.Euler(0f, 45f + 90f * i, 0f) * new Vector3(0f, 3.3f, 1.3f);
                var knot = Vector3.up;
                MachinePart.Shape(PrimitiveType.Cylinder, chute, (rim + knot) * 0.5f, new Vector3(0.05f, (rim - knot).magnitude * 0.5f, 0.05f), Quaternion.FromToRotation(Vector3.up, rim - knot).eulerAngles, Color.white, paint);
            }
        }
    }
}
