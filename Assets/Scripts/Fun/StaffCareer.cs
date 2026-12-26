using APC.Data;
using APC.Site;
using APC.Staff;
using DG.Tweening;
using UnityEngine;

namespace APC.Fun
{
    /// <summary>
    /// 알바 1명의 경력 (카이로소프트 게임의 직원 성장): 상자를 집고 · 놓고 · 만들 때마다 경험치가 쌓여 수습 → 일꾼 → 숙련 → 고수 → 달인으로 오른다.
    /// 오르면 걷기 · 손이 빨라지고 더 든다. 머리띠 색으로 보인다. 하루 기록(시상식)도 여기 있다. `FunPack`이 없는 씬에서는 아무 일도 안 한다.
    /// </summary>
    public sealed class StaffCareer
    {
        static readonly string[] RankLines = { "몸이 풀렸어요!", "이제 좀 알겠어요", "눈 감고도 하죠", "제가 바로 달인입니다" };

        readonly StaffWorker owner;
        Transform band;
        Vector3 last;

        internal StaffCareer(StaffWorker owner) => this.owner = owner;

        FunPack Fun => owner.fun;
        bool On => Fun != null && Fun.Config.Career && !owner.Commute.Temp;

        /// <summary>등급 1 ~ 5.</summary>
        public int Rank { get; private set; } = 1;
        public float Experience { get; private set; }

        /// <summary>다음 등급까지 0 ~ 1. 최고 등급이면 1.</summary>
        public float Progress
        {
            get
            {
                if (Fun == null || Rank >= Fun.Config.MaxRank) return 1f;
                var from = Fun.Config.ExperienceFor(Rank - 1);
                return Mathf.InverseLerp(from, Fun.Config.ExperienceFor(Rank), Experience);
            }
        }

        /// <summary>오늘 기록 (하루가 바뀌면 0).</summary>
        public int Boxes { get; private set; }
        public int Made { get; private set; }
        public float Walked { get; private set; }

        /// <summary>오늘의 알바왕 — 하루 동안 왕관.</summary>
        public bool Crowned { get; private set; }

        /// <summary>지금 있는 구역의 팀워크 (`Teamwork`가 넣는다). 없으면 null.</summary>
        internal TeamState Team { get; set; }

        /// <summary>일을 했다 (`Interactor.Worked`: 상자 1개 집기 · 내려놓기 · 만들기 = 1).</summary>
        internal void Worked(int count)
        {
            if (Fun == null) return;
            if (owner.job.Scanning) Made += count;
            else if (owner.job.Dropping) Boxes += count;
            Learn(count);
        }

        internal void Learn(float amount)
        {
            if (!On) return;
            Experience += amount * Fun.ExperienceScale(owner);
            while (Rank < Fun.Config.MaxRank && Experience >= Fun.Config.ExperienceFor(Rank)) RankUp();
        }

        void RankUp()
        {
            Rank++;
            owner.ApplyFun();
            Dress();
            Fun.Quests.Add(QuestKind.RankUp);
            if (!owner.isActiveAndEnabled) return;
            Fun.Show.Smoke(owner.transform.position + Vector3.up * 1.8f, 0.8f);
            Fun.Show.Speak(owner, RankLines[Mathf.Clamp(Rank - 2, 0, RankLines.Length - 1)]);
            if (Rank == Fun.Config.MaxRank) Fun.Toasts.Show(Core.ToastKind.Info, $"{owner.DisplayName} 승급! 이제 {Fun.Config.RankName(Rank)}이에요", owner.transform.position, $"{owner.Number}번");
        }

        internal void Walk()
        {
            var at = owner.transform.position;
            var moved = new Vector2(at.x - last.x, at.z - last.z).magnitude;
            last = at;
            if (moved < 2f) Walked += moved; // 순간 이동은 빼고
        }

        internal void ResetDay()
        {
            Boxes = Made = 0;
            Walked = 0f;
            Crown(false);
        }

        internal void Crown(bool on)
        {
            if (Crowned == on) return;
            Crowned = on;
            owner.ApplyFun();
            Dress();
        }

        /// <summary>머리띠(등급 색) · 왕관을 다시 씌운다.</summary>
        void Dress()
        {
            if (band != null) Object.Destroy(band.gameObject);
            band = null;
            if (Rank < 2 && !Crowned || owner.Model == null) return;
            var head = System.Array.Find(owner.Model.GetComponentsInChildren<Transform>(), t => t.name == "Bip001 Head");
            if (head == null) return;
            band = new GameObject("CareerBand").transform;
            band.SetParent(head, false);
            var paint = Fun.Show.Paint;
            var turn = new Vector3(0f, 0f, 90f); // 머리뼈는 −x가 위
            if (Rank >= 2) MachinePart.Shape(PrimitiveType.Cylinder, band, new Vector3(-0.38f, 0.03f, 0f), new Vector3(0.78f, 0.05f, 0.78f), turn, Fun.Config.RankColor(Rank), paint);
            if (!Crowned) return;
            var gold = new Color(1f, 0.8f, 0.2f);
            MachinePart.Shape(PrimitiveType.Cylinder, band, new Vector3(-0.72f, 0.03f, 0f), new Vector3(0.5f, 0.07f, 0.5f), turn, gold, paint);
            for (var i = 0; i < 5; i++)
            {
                var around = Quaternion.Euler(72f * i, 0f, 0f) * new Vector3(0f, 0.2f, 0f);
                MachinePart.Shape(PrimitiveType.Sphere, band, new Vector3(-0.86f, 0.03f + around.y, around.z), Vector3.one * 0.14f, Vector3.zero, gold, paint);
            }
            band.DOPunchScale(Vector3.one * 0.4f, 0.6f, 5, 0.5f).SetLink(band.gameObject);
        }
    }
}
