using System;
using System.Collections.Generic;

namespace APC.Core
{
    /// <summary>
    /// 튜토리얼 진행 (R5-2: 옛 `UI.TutorialGuide`의 정적 `doneGuides` · `Guiding`을 Game 층 씬 서비스로).
    /// 끝낸 열림 안내 키는 세이브 `progress.guides`(GameSave), 안내 중인지는 보관소 넘침(StorageOverflow)이 본다. 화면(`UI.TutorialGuide`)이 채운다.
    /// </summary>
    public sealed class TutorialProgress
    {
        readonly HashSet<string> done = new();
        Func<bool> guiding;
        Action skipAll;

        /// <summary>끝낸 열림 안내 키 (예: E10@2).</summary>
        public IEnumerable<string> Done => done;

        public bool Contains(string key) => done.Contains(key);

        public bool Add(string key) => done.Add(key);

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

        /// <summary>안내 화면이 깔렸는가 — 깔리기 전에는 <see cref="SkipAll"/>이 아무것도 안 한다.</summary>
        public bool CanSkip => skipAll != null;

        /// <summary>안내 화면이 "튜토리얼 끝 + 지금 열림 안내 모두 끝" 동작을 알려 준다 (R14: 전체 맵 시작이 게임 층에서 부름 — 원본은 UI.TutorialGuide.Instance).</summary>
        public void BindSkip(Action stopAndSkipGuides) => skipAll = stopAndSkipGuides;

        /// <summary>튜토리얼을 끝내고 열림 안내도 끝낸 것으로 친다 (전체 맵 새 게임).</summary>
        public void SkipAll() => skipAll?.Invoke();
    }
}
