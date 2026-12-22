using TMPro;

namespace APC.Core
{
    /// <summary>
    /// 자주 바뀌는 숫자 글자 (R10-1): 천 단위 쉼표 숫자(`₩1,240` · `+180`)를 문자열 없이 TMP에 넣는다 — `ToString("N0")` · 보간 문자열은 바뀔 때마다 할당.
    /// 쉼표가 필요 없는 숫자는 TMP `SetText("{0}/{1}", a, b)`를 바로 쓴다(이것도 할당 없음). 메인 스레드 전용(버퍼 하나를 같이 씀).
    /// </summary>
    public static class NumberText
    {
        static readonly char[] buffer = new char[64];

        /// <summary>prefix + 쉼표 숫자 + suffix. 예: SetGrouped(label, 1240, "₩") = "₩1,240".</summary>
        public static void SetGrouped(this TMP_Text text, int value, string prefix = null, string suffix = null)
        {
            var n = Put(buffer, 0, prefix);
            n = PutGrouped(buffer, n, value);
            n = Put(buffer, n, suffix);
            text.SetCharArray(buffer, 0, n);
        }

        /// <summary>두 숫자: prefix + a + middle + b. 예: SetGrouped(label, "₩", 1240, "/₩", 2000) = "₩1,240/₩2,000".</summary>
        public static void SetGrouped(this TMP_Text text, string prefix, int a, string middle, int b)
        {
            var n = Put(buffer, 0, prefix);
            n = PutGrouped(buffer, n, a);
            n = Put(buffer, n, middle);
            n = PutGrouped(buffer, n, b);
            text.SetCharArray(buffer, 0, n);
        }

        /// <summary>prefix + `mm:ss` (예: "1일 새벽 · 03:25"). 음수는 0.</summary>
        public static void SetClock(this TMP_Text text, int seconds, string prefix = null)
        {
            var n = Put(buffer, 0, prefix);
            n = PutClock(buffer, n, seconds);
            text.SetCharArray(buffer, 0, n);
        }

        /// <summary>`mm:ss`를 at부터 쓰고 끝 위치를 돌려준다 (`{m:00}:{s:00}`와 같은 모양).</summary>
        public static int PutClock(char[] into, int at, int seconds)
        {
            if (seconds < 0) seconds = 0;
            at = PutTwo(into, at, seconds / 60);
            into[at++] = ':';
            return PutTwo(into, at, seconds % 60);
        }

        static int PutTwo(char[] into, int at, int v)
        {
            if (v < 10) into[at++] = '0';
            var digits = 1;
            for (var t = v; t >= 10; t /= 10) digits++;
            for (var i = digits - 1; i >= 0; i--) { into[at + i] = (char)('0' + v % 10); v /= 10; }
            return at + digits;
        }

        public static int Put(char[] into, int at, string s)
        {
            if (s == null) return at;
            for (var i = 0; i < s.Length && at < into.Length; i++) into[at++] = s[i];
            return at;
        }

        /// <summary>쉼표 숫자를 at부터 쓰고 끝 위치를 돌려준다 (`N0`와 같은 모양, 음수는 '-').</summary>
        public static int PutGrouped(char[] into, int at, int value)
        {
            long v = value; // int.MinValue도 부호를 뗄 수 있게
            if (v < 0) { into[at++] = '-'; v = -v; }
            var digits = 1;
            for (var t = v; t >= 10; t /= 10) digits++;
            var end = at + digits + (digits - 1) / 3;
            var pos = end;
            var written = 0;
            do
            {
                if (written > 0 && written % 3 == 0) into[--pos] = ',';
                into[--pos] = (char)('0' + v % 10);
                v /= 10;
                written++;
            } while (v > 0);
            return end;
        }
    }
}
