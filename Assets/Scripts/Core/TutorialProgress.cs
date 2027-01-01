using System;
using System.Collections.Generic;

namespace APC.Core
{
    /// <summary>
    /// 튜토리얼 진행 (R5-2): 끝낸 열림 안내 키는 세이브 `guides`(GameSave)가 저장하고, 안내 중인지는 보관소 넘침(StorageOverflow)이 본다. 화면(`UI.TutorialGuide`)이 채운다.
    /// </summary>
    public sealed class TutorialProgress
    {
        readonly HashSet<string> done = new();
        Func<bool> guiding;

        public bool Contains(string key) => done.Contains(key);

        public bool Add(string key) => done.Add(key);

        /// <summary>그 안내를 한 번이라도 끝냈나 (다시 열리는 안내의 키 = `안내@장`).</summary>
        public bool Seen(string guide)
        {
            foreach (var key in done) if (key == guide || key.StartsWith(guide + "@")) return true;
            return false;
        }

        /// <summary>세이브: 끝낸 열림 안내 키.</summary>
        public List<string> Export() => new(done);

        public void Restore(IEnumerable<string> keys)
        {
            done.Clear();
            if (keys != null) done.UnionWith(keys);
        }

        /// <summary>튜토리얼 · 열림 안내가 화면에 떠 있는가 — 그동안 보관함이 넘쳐도 안 터진다 (2026-12-12 사용자).</summary>
        public bool Guiding => guiding != null && guiding();

        /// <summary>안내 화면이 자기 상태를 알려 준다 (씬에 하나).</summary>
        public void BindGuide(Func<bool> isGuiding) => guiding = isGuiding;
    }
}
