using System;
using System.Collections.Generic;
using APC.Data;
using APC.Orders;
using R3;
using UnityEngine;
using Random = UnityEngine.Random;

namespace APC.Fun
{
    /// <summary>떠 있는 의뢰 하나.</summary>
    public sealed class Quest
    {
        public QuestDefinition Rule { get; internal set; }

        /// <summary>그 색 상자만 센다 (`QuestKind.Color`). 다른 의뢰는 null.</summary>
        public ItemDefinition Item { get; internal set; }
        public string Text { get; internal set; }
        public int Goal { get; internal set; }
        public int Reward { get; internal set; }
        public int Progress { get; internal set; }
        public bool Done => Progress >= Goal;
    }

    /// <summary>
    /// 의뢰 3칸 (스타듀 밸리의 꾸러미 · 공장류의 다음 목표): 곧 끝날 것 같은 작은 목표가 늘 셋 떠 있다. 끝내고 [받기]를 누르면 ₩ + 도장, 도장 5개면 성장 카드 1장.
    /// 끝낼수록 다음 의뢰의 수와 보상이 함께 커진다. 지금 할 수 없는 의뢰(교육장이 없는데 교육 등)는 뽑지 않는다.
    /// </summary>
    public sealed class QuestBoard
    {
        const float SwapSeconds = 60f; // `임시`

        readonly FunPack fun;
        readonly List<Quest> quests = new();
        readonly IDisposable crafted;
        float nextSwap;
        int taught = -1, staff = -1;

        internal QuestBoard(FunPack fun)
        {
            this.fun = fun;
            crafted = fun.Workshop.Crafted.Subscribe(made => Add(QuestKind.Crafted, made.count));
        }

        internal void Dispose() => crafted.Dispose();

        public IReadOnlyList<Quest> Quests => quests;

        /// <summary>모은 도장 (성장 카드로 바뀌면 0부터).</summary>
        public int Stamps { get; private set; }

        /// <summary>끝낸 의뢰 수.</summary>
        public int Finished { get; private set; }

        /// <summary>마음에 안 드는 의뢰를 바꿀 수 있을 때까지 (초).</summary>
        public float SwapWait => Mathf.Max(0f, nextSwap - Time.time);

        internal void Tick()
        {
            if (!fun.Config.Quests) return;
            if (taught >= 0 && fun.Traits.Taught > taught) Add(QuestKind.Train, fun.Traits.Taught - taught);
            taught = fun.Traits.Taught;
            if (staff >= 0 && fun.Staff.Workers.Count > staff) Add(QuestKind.Hire, fun.Staff.Workers.Count - staff);
            staff = fun.Staff.Workers.Count;
            while (quests.Count < fun.Config.QuestSlots && Draw() is { } quest) quests.Add(quest);
        }

        internal void Add(QuestKind kind, int count = 1)
        {
            foreach (var quest in quests) if (quest.Rule.kind == kind) Count(quest, count);
        }

        /// <summary>쌓지 않고 한 번에 닿아야 하는 것 (콤보).</summary>
        internal void Reach(QuestKind kind, int value)
        {
            foreach (var quest in quests) if (quest.Rule.kind == kind && value > quest.Progress) Count(quest, value - quest.Progress);
        }

        internal void OnShipped(Order order)
        {
            Add(QuestKind.Ship, order.LoadedCount);
            Add(QuestKind.Trucks);
            if (order.Big) Add(QuestKind.BigOrder);
            foreach (var quest in quests)
                if (quest.Rule.kind == QuestKind.Color)
                    foreach (var line in order.Lines) if (line.Item == quest.Item) Count(quest, line.Loaded);
        }

        static void Count(Quest quest, int count) => quest.Progress = Mathf.Min(quest.Goal, quest.Progress + count);

        /// <summary>끝낸 의뢰의 보상을 받고 그 칸에 새 의뢰를 건다.</summary>
        public bool Claim(Quest quest)
        {
            var slot = quests.IndexOf(quest);
            if (slot < 0 || !quest.Done) return false;
            fun.Wallet.AddToPiggy(quest.Reward);
            Finished++;
            if (++Stamps >= fun.Config.StampsPerCard)
            {
                Stamps = 0;
                fun.Perks.Grant();
            }
            Replace(slot);
            return true;
        }

        /// <summary>안 끝난 의뢰를 다른 것으로 바꾼다 (공짜, 1분에 한 번).</summary>
        public bool Swap(Quest quest)
        {
            var slot = quests.IndexOf(quest);
            if (slot < 0 || quest.Done || SwapWait > 0f) return false;
            nextSwap = Time.time + SwapSeconds;
            Replace(slot);
            return true;
        }

        void Replace(int slot)
        {
            var next = Draw(); // 옛 의뢰가 아직 칸에 있을 때 뽑아 같은 것이 바로 다시 나오지 않게
            if (next != null) quests[slot] = next;
            else quests.RemoveAt(slot);
        }

        Quest Draw()
        {
            QuestDefinition pick = null;
            var sum = 0f;
            foreach (var rule in fun.Config.QuestList)
            {
                if (quests.Exists(q => q.Rule.kind == rule.kind) || !Possible(rule)) continue;
                sum += rule.weight;
                if (Random.value * sum < rule.weight) pick = rule;
            }
            if (pick == null) return null;
            var scale = fun.Config.QuestScale(Finished);
            var item = pick.kind == QuestKind.Color ? AnyItem() : null;
            var goal = pick.grows ? Mathf.CeilToInt(pick.amount * scale) : pick.amount;
            return new Quest
            {
                Rule = pick,
                Item = item,
                Goal = goal,
                Reward = Mathf.RoundToInt(pick.reward * scale / 5f) * 5,
                Text = string.Format(pick.text, goal, item != null ? fun.NameOf(item) : ""),
            };
        }

        /// <summary>지금 와 있는 트럭 가운데 하나가 찾는 상자. 없으면 null.</summary>
        ItemDefinition AnyItem()
        {
            var orders = fun.Orders.Orders;
            return orders.Count > 0 ? orders[Random.Range(0, orders.Count)].Lines[0].Item : null;
        }

        bool Possible(QuestDefinition rule) => rule.kind switch
        {
            QuestKind.Color => fun.Orders.Orders.Count > 0,
            QuestKind.Crafted => fun.WorkshopOpen,
            QuestKind.Combo => fun.Config.Combo && Finished > 0,
            QuestKind.Golden => fun.Config.Golden && Finished > 0,
            QuestKind.Catch => fun.Config.Thief && Finished > 2,
            QuestKind.RankUp => fun.Config.Career && fun.Staff.Workers.Count >= rule.amount,
            QuestKind.BigOrder => fun.Show.BigOrder != null && Finished > 1,
            QuestKind.Train => fun.Traits.Rooms.Count > 0 && fun.Staff.Workers.Count > 4,
            QuestKind.Hire => fun.Staff.Workers.Count + rule.amount <= fun.Staff.HireLimit,
            _ => true,
        };
    }
}
