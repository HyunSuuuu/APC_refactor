namespace APC.Core
{
    /// <summary>한국어 문장 조각.</summary>
    public static class Korean
    {
        /// <summary>받침 있으면 a(을 · 이), 없으면 b(를 · 가).</summary>
        public static string Josa(string word, string a, string b)
        {
            var c = string.IsNullOrEmpty(word) ? ' ' : word[^1];
            return c >= '가' && c <= '힣' && (c - 0xAC00) % 28 != 0 ? a : b;
        }

        /// <summary>낱말 + 을/를.</summary>
        public static string Object(string word) => word + Josa(word, "을", "를");
    }
}
