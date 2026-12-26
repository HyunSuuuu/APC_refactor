using System.Collections.Generic;
using APC.Data;
using APC.Staff;
using UnityEngine;

namespace APC.Fun
{
    /// <summary>오늘의 알바왕 후보 하나.</summary>
    public sealed class Nominee
    {
        public StaffWorker Worker { get; internal set; }
        public string Title { get; internal set; }
        public string Record { get; internal set; }

        /// <summary>상을 받으면 오르는 능력치.</summary>
        public StaffStat Stat { get; internal set; }
    }

    /// <summary>
    /// 오늘의 알바왕 (투 포인트 시리즈 · 카이로소프트의 시상식): 하루가 끝나면 가장 많이 나르고 · 만들고 · 걸은 알바 셋이 후보가 되고, 한 명을 골라 상을 준다.
    /// 상 = 그 분야 능력치 영구 +1(이미 최고면 경험치) + 다음 하루 동안 왕관. 고르는 화면은 `UI.IdeaHud`.
    /// </summary>
    public sealed class StaffAwards
    {
        const int LeastBoxes = 5; // 이만큼도 안 날랐으면 상이 없다

        readonly FunPack fun;
        readonly List<Nominee> nominees = new();

        internal StaffAwards(FunPack fun) => this.fun = fun;

        /// <summary>어제 후보. 상을 줬거나 후보가 없으면 비어 있다.</summary>
        public IReadOnlyList<Nominee> Nominees => nominees;

        /// <summary>화면이 저절로 한 번 띄울 차례.</summary>
        public bool Asking { get; set; }

        /// <summary>하루 끝: 후보를 뽑고 하루 기록을 0으로 (왕관도 벗는다).</summary>
        internal void Count()
        {
            nominees.Clear();
            Asking = false;
            if (!fun.Config.Awards) return;
            Nominate("짐꾼왕", StaffStat.Strength, w => w.Career.Boxes >= LeastBoxes ? w.Career.Boxes : 0f, v => $"상자 {v:0}개를 날랐어요");
            Nominate("손재주왕", StaffStat.Accuracy, w => w.Career.Made, v => $"상자 {v:0}개를 만들었어요");
            Nominate("마라톤왕", StaffStat.Move, w => w.Career.Boxes >= LeastBoxes ? w.Career.Walked : 0f, v => $"{v / 1000f:0.0}km를 걸었어요");
            foreach (var worker in fun.Staff.Workers) worker.Career.ResetDay();
            Asking = nominees.Count > 0;
        }

        void Nominate(string title, StaffStat stat, System.Func<StaffWorker, float> score, System.Func<float, string> record)
        {
            StaffWorker best = null;
            var most = 0f;
            foreach (var worker in fun.Staff.Workers)
            {
                if (worker == null || nominees.Exists(n => n.Worker == worker)) continue; // 한 사람이 두 상을 받지 않게
                var value = score(worker);
                if (value > most) (best, most) = (worker, value);
            }
            if (best != null) nominees.Add(new Nominee { Worker = best, Title = title, Stat = stat, Record = record(most) });
        }

        /// <summary>이 알바가 오늘의 알바왕. 능력치가 올랐으면 true, 이미 최고라 경험치를 받았으면 false.</summary>
        public bool Choose(Nominee nominee)
        {
            if (!nominees.Contains(nominee)) return false;
            nominees.Clear();
            Asking = false;
            var worker = nominee.Worker;
            if (worker == null || worker.Fired) return false;
            var grew = worker.Grow(nominee.Stat);
            if (!grew) worker.Career.Learn(fun.Config.CrownExperience);
            worker.Career.Crown(true);
            fun.Show.Smoke(worker.transform.position + Vector3.up * 1.8f, 1.5f);
            return grew;
        }
    }
}
