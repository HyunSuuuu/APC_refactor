using System.Collections.Generic;
using APC.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using VContainer.Unity;

namespace APC.Tests
{
    /// <summary>R9-4 `Ticker`: 도는 중에 빠지고 들어와도 안전, 두 번 넣어도 한 번, 예외가 나도 나머지는 돈다.</summary>
    public sealed class TickerTests
    {
        sealed class Probe : IUpdate, ILateUpdate
        {
            public int Updates, Lates;
            public System.Action OnTick;
            public void OnUpdate() { Updates++; OnTick?.Invoke(); }
            public void OnLateUpdate() => Lates++;
        }

        static void Frame(Ticker t)
        {
            ((IPostTickable)t).PostTick();
            ((IPostLateTickable)t).PostLateTick();
        }

        [Test]
        public void AddTwice_TicksOnce_BothLanes()
        {
            var t = new Ticker();
            var p = new Probe();
            t.Add(p);
            t.Add(p);
            Frame(t);
            Assert.AreEqual(1, p.Updates);
            Assert.AreEqual(1, p.Lates);
            t.Remove(p);
            Frame(t);
            Assert.AreEqual(1, p.Updates);
            Assert.AreEqual(0, t.UpdateCount);
        }

        [Test]
        public void RemoveDuringRun_SkipsRemoved_KeepsOrder()
        {
            var t = new Ticker();
            var order = new List<int>();
            var a = new Probe();
            var b = new Probe();
            var c = new Probe();
            a.OnTick = () => { order.Add(0); t.Remove(b); };
            b.OnTick = () => order.Add(1);
            c.OnTick = () => order.Add(2);
            t.Add(a);
            t.Add(b);
            t.Add(c);
            Frame(t);
            CollectionAssert.AreEqual(new[] { 0, 2 }, order);
            Assert.AreEqual(2, t.UpdateCount);
            order.Clear();
            Frame(t);
            CollectionAssert.AreEqual(new[] { 0, 2 }, order);
        }

        [Test]
        public void AddDuringRun_StartsNextFrame()
        {
            var t = new Ticker();
            var late = new Probe();
            var a = new Probe { OnTick = null };
            a.OnTick = () => t.Add(late);
            t.Add(a);
            Frame(t);
            Assert.AreEqual(0, late.Updates);
            Frame(t);
            Assert.AreEqual(1, late.Updates);
        }

        [Test]
        public void Exception_OthersStillTick()
        {
            var t = new Ticker();
            var bad = new Probe { OnTick = () => throw new System.InvalidOperationException("test") };
            var good = new Probe();
            t.Add(bad);
            t.Add(good);
            LogAssert.Expect(LogType.Exception, new System.Text.RegularExpressions.Regex("test"));
            Frame(t);
            Assert.AreEqual(1, good.Updates);
        }
    }
}
