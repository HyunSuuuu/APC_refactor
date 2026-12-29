using UnityEngine;

namespace APC.Core
{
    /// <summary>
    /// 설정 창(UI 문서 6)에서 고른 값 — 이 기기의 PlayerPrefs에 두고 다음 실행에도 쓴다. 프레임은 <see cref="FrameLimit"/>.
    /// 배경음 · 효과음 · 알림 · 진동은 아직 쓰는 기능이 없어 저장만 한다. 그 기능을 만들 때 여기 값을 읽는다.
    /// </summary>
    public static class GameOptions
    {
        public static float Music { get => PlayerPrefs.GetFloat("APC.Music", 1f); set => PlayerPrefs.SetFloat("APC.Music", value); }
        public static float Sfx { get => PlayerPrefs.GetFloat("APC.Sfx", 1f); set => PlayerPrefs.SetFloat("APC.Sfx", value); }
        public static bool MusicMuted { get => Get("APC.MusicMuted", false); set => Set("APC.MusicMuted", value); }
        public static bool SfxMuted { get => Get("APC.SfxMuted", false); set => Set("APC.SfxMuted", value); }
        public static bool Alarm { get => Get("APC.Alarm", true); set => Set("APC.Alarm", value); }
        public static bool Vibration { get => Get("APC.Vibration", true); set => Set("APC.Vibration", value); }

        /// <summary>절전 모드 `임시`: 30fps로 묶고 그림자를 끈다. 고른 프레임은 지우지 않아 끄면 돌아온다.</summary>
        public static bool PowerSave
        {
            get => Get("APC.PowerSave", false);
            set
            {
                Set("APC.PowerSave", value);
                ApplyPowerSave();
            }
        }

        public static void ApplyPowerSave()
        {
            FrameLimit.Apply();
            Visuals.BlobShadow.SetHidden(PowerSave);
        }

        static bool Get(string key, bool fallback) => PlayerPrefs.GetInt(key, fallback ? 1 : 0) != 0;
        static void Set(string key, bool value) => PlayerPrefs.SetInt(key, value ? 1 : 0);
    }
}
