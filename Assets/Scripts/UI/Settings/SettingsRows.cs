using System;
using APC.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace APC.UI
{
    /// <summary>
    /// 설정 창의 7줄 (UI 문서 6): 배경음 · 효과음 · 언어 · 알림 · 진동 · 절전 모드 · 프레임. 켜질 때 저장된 값을 보여 주고, 바꾸면 바로 저장한다.
    /// 열기 · 닫기는 <see cref="SettingsPopup"/>. 언어는 번역이 없어 한국어 하나만 있다.
    /// </summary>
    public sealed class SettingsRows : MonoBehaviour
    {
        [Serializable]
        public sealed class Volume
        {
            public Slider slider;
            public Graphic fill;
            public Button mute;
            public TMP_Text muteLabel;
        }

        static readonly int[] FrameValues = { 30, 60 };

        [SerializeField] Volume music, sfx;
        [SerializeField] MorphToggle alarm, vibration, powerSave;
        [SerializeField, Tooltip("30 · 60 순서")] Button[] frames;
        [SerializeField, Tooltip("프레임 버튼 그림: 고름 · 안 고름")] Sprite pickedFrame, plainFrame;
        [SerializeField, Tooltip("음소거일 때 바에 곱하는 색")] Color offColor;

        void Awake()
        {
            Wire(music, v => GameOptions.Music = v, () => GameOptions.MusicMuted, m => GameOptions.MusicMuted = m);
            Wire(sfx, v => GameOptions.Sfx = v, () => GameOptions.SfxMuted, m => GameOptions.SfxMuted = m);
            alarm.onValueChanged.AddListener(on => GameOptions.Alarm = on);
            vibration.onValueChanged.AddListener(on => GameOptions.Vibration = on);
            powerSave.onValueChanged.AddListener(on =>
            {
                GameOptions.PowerSave = on;
                ShowFrames();
            });
            for (var i = 0; i < frames.Length; i++)
            {
                var fps = FrameValues[i];
                frames[i].onClick.AddListener(() =>
                {
                    FrameLimit.Set(fps);
                    ShowFrames();
                });
            }
        }

        void Wire(Volume row, Action<float> save, Func<bool> muted, Action<bool> mute)
        {
            row.slider.onValueChanged.AddListener(v =>
            {
                save(v);
                mute(false); // 바를 움직이면 다시 들리게
                ShowMute(row, false);
            });
            row.mute.onClick.AddListener(() =>
            {
                mute(!muted());
                ShowMute(row, muted());
            });
        }

        void OnEnable()
        {
            music.slider.SetValueWithoutNotify(GameOptions.Music);
            sfx.slider.SetValueWithoutNotify(GameOptions.Sfx);
            ShowMute(music, GameOptions.MusicMuted);
            ShowMute(sfx, GameOptions.SfxMuted);
            alarm.SetIsOn(GameOptions.Alarm);
            vibration.SetIsOn(GameOptions.Vibration);
            powerSave.SetIsOn(GameOptions.PowerSave);
            ShowFrames();
        }

        void OnDisable() => PlayerPrefs.Save();

        void ShowMute(Volume row, bool muted)
        {
            row.fill.color = muted ? offColor : Color.white;
            row.muteLabel.text = muted ? "켜기" : "끄기";
        }

        // 절전 모드 동안은 30으로 묶여 60을 못 고른다
        void ShowFrames()
        {
            for (var i = 0; i < frames.Length; i++)
            {
                frames[i].image.sprite = Application.targetFrameRate == FrameValues[i] ? pickedFrame : plainFrame;
                frames[i].interactable = !GameOptions.PowerSave || FrameValues[i] == FrameLimit.Default;
            }
        }
    }
}
