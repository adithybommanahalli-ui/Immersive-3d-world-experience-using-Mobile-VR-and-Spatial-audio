using UnityEngine;
using UnityEngine.UI;

namespace AudioSystem
{
    /// <summary>
    /// Reusable UI builder that constructs the Audio Settings controls (Master, BGM, SFX sliders
    /// and Mute/Unmute toggle) inside an existing settings modal without cluttering the HUD.
    /// </summary>
    public static class AudioSettingsUIHelper
    {
        private static readonly Color TrackBg = new Color(0.16f, 0.20f, 0.30f, 1f);
        private static readonly Color FillCyan = new Color(0.05f, 0.72f, 0.90f, 1f);
        private static readonly Color KnobWhite = new Color(0.95f, 0.97f, 1.0f, 1f);
        private static readonly Color MuteOffBg = new Color(0.18f, 0.24f, 0.36f, 1f);
        private static readonly Color MuteOnBg = new Color(0.75f, 0.22f, 0.22f, 1f);

        public static void BuildAudioSection(Transform parent, Font font, float startY, float width)
        {
            var audioMgr = AudioManager.Instance;
            var settings = audioMgr != null ? audioMgr.Settings : null;

            float masterInit = settings != null ? settings.MasterVolume : PlayerPrefs.GetFloat("Audio_MasterVolume", 0.85f);
            float bgmInit = settings != null ? settings.BGMVolume : PlayerPrefs.GetFloat("Audio_BGMVolume", 0.65f);
            float sfxInit = settings != null ? settings.SFXVolume : PlayerPrefs.GetFloat("Audio_SFXVolume", 0.85f);
            bool mutedInit = settings != null ? settings.IsMuted : (PlayerPrefs.GetInt("Audio_Muted", 0) == 1);

            // Section Divider & Title
            CreateLabel(parent, "AudioHeader", "AUDIO SETTINGS", 20, FontStyle.Bold,
                new Color(0.92f, 0.96f, 1f, 1f), new Vector2(0, startY), new Vector2(width, 30), font, TextAnchor.MiddleCenter);

            // Master Volume Slider
            BuildSliderRow(parent, font, "Master Volume", startY - 40f, width, masterInit, (val) =>
            {
                if (AudioManager.Instance != null && AudioManager.Instance.Settings != null)
                    AudioManager.Instance.Settings.SetMasterVolume(val);
            });

            // BGM Volume Slider
            BuildSliderRow(parent, font, "Music (BGM)", startY - 88f, width, bgmInit, (val) =>
            {
                if (AudioManager.Instance != null && AudioManager.Instance.Settings != null)
                    AudioManager.Instance.Settings.SetBGMVolume(val);
            });

            // SFX Volume Slider
            BuildSliderRow(parent, font, "Ambience & SFX", startY - 136f, width, sfxInit, (val) =>
            {
                if (AudioManager.Instance != null && AudioManager.Instance.Settings != null)
                    AudioManager.Instance.Settings.SetSFXVolume(val);
            });

            // Mute / Unmute Toggle Button
            var muteBtnGO = new GameObject("MuteToggleBtn");
            muteBtnGO.transform.SetParent(parent, false);
            var muteRect = muteBtnGO.AddComponent<RectTransform>();
            muteRect.anchoredPosition = new Vector2(0, startY - 190f);
            muteRect.sizeDelta = new Vector2(Mathf.Min(260f, width * 0.65f), 42f);

            var muteImg = muteBtnGO.AddComponent<Image>();
            muteImg.color = mutedInit ? MuteOnBg : MuteOffBg;

            var muteBtn = muteBtnGO.AddComponent<Button>();
            muteBtn.targetGraphic = muteImg;

            var muteText = CreateLabel(muteBtnGO.transform, "MuteLabel",
                mutedInit ? "🔇 UNMUTE AUDIO" : "🔊 MUTE ALL AUDIO",
                16, FontStyle.Bold, Color.white, Vector2.zero, Vector2.zero, font, TextAnchor.MiddleCenter);
            var mtRect = muteText.GetComponent<RectTransform>();
            mtRect.anchorMin = Vector2.zero;
            mtRect.anchorMax = Vector2.one;
            mtRect.offsetMin = Vector2.zero;
            mtRect.offsetMax = Vector2.zero;

            muteBtn.onClick.AddListener(() =>
            {
                if (AudioManager.Instance != null && AudioManager.Instance.Settings != null)
                {
                    AudioManager.Instance.Settings.ToggleMute();
                    bool nowMuted = AudioManager.Instance.Settings.IsMuted;
                    muteImg.color = nowMuted ? MuteOnBg : MuteOffBg;
                    muteText.text = nowMuted ? "🔇 UNMUTE AUDIO" : "🔊 MUTE ALL AUDIO";
                }
            });
        }

        private static void BuildSliderRow(Transform parent, Font font, string labelText, float posY, float width, float initialVal, System.Action<float> onChanged)
        {
            var rowGO = new GameObject($"Row_{labelText}");
            rowGO.transform.SetParent(parent, false);
            var rowRect = rowGO.AddComponent<RectTransform>();
            rowRect.anchoredPosition = new Vector2(0, posY);
            rowRect.sizeDelta = new Vector2(width, 36f);

            float labelW = width * 0.34f;
            float pctW = 54f;
            float sliderW = width - labelW - pctW - 16f;

            var lbl = CreateLabel(rowGO.transform, "Label", labelText, 15, FontStyle.Bold,
                new Color(0.85f, 0.90f, 0.98f, 1f),
                new Vector2(-width * 0.5f + labelW * 0.5f, 0), new Vector2(labelW, 32f), font, TextAnchor.MiddleLeft);

            var pctText = CreateLabel(rowGO.transform, "Pct", $"{Mathf.RoundToInt(initialVal * 100f)}%", 14, FontStyle.Bold,
                new Color(0.55f, 0.88f, 1.0f, 1f),
                new Vector2(width * 0.5f - pctW * 0.5f, 0), new Vector2(pctW, 32f), font, TextAnchor.MiddleRight);

            // Slider container
            var sliderGO = new GameObject("Slider");
            sliderGO.transform.SetParent(rowGO.transform, false);
            var sliderRect = sliderGO.AddComponent<RectTransform>();
            sliderRect.anchoredPosition = new Vector2(-width * 0.5f + labelW + 8f + sliderW * 0.5f, 0);
            sliderRect.sizeDelta = new Vector2(sliderW, 24f);

            // Background Track
            var bgGO = new GameObject("Background");
            bgGO.transform.SetParent(sliderGO.transform, false);
            var bgRect = bgGO.AddComponent<RectTransform>();
            bgRect.anchorMin = new Vector2(0, 0.32f);
            bgRect.anchorMax = new Vector2(1, 0.68f);
            bgRect.offsetMin = Vector2.zero;
            bgRect.offsetMax = Vector2.zero;
            var bgImg = bgGO.AddComponent<Image>();
            bgImg.color = TrackBg;

            // Fill Area
            var fillArea = new GameObject("Fill Area");
            fillArea.transform.SetParent(sliderGO.transform, false);
            var faRect = fillArea.AddComponent<RectTransform>();
            faRect.anchorMin = new Vector2(0, 0.32f);
            faRect.anchorMax = new Vector2(1, 0.68f);
            faRect.offsetMin = Vector2.zero;
            faRect.offsetMax = Vector2.zero;

            var fillGO = new GameObject("Fill");
            fillGO.transform.SetParent(fillArea.transform, false);
            var fillRect = fillGO.AddComponent<RectTransform>();
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = Vector2.one;
            fillRect.offsetMin = Vector2.zero;
            fillRect.offsetMax = Vector2.zero;
            var fillImg = fillGO.AddComponent<Image>();
            fillImg.color = FillCyan;

            // Handle Slide Area
            var handleArea = new GameObject("Handle Slide Area");
            handleArea.transform.SetParent(sliderGO.transform, false);
            var haRect = handleArea.AddComponent<RectTransform>();
            haRect.anchorMin = Vector2.zero;
            haRect.anchorMax = Vector2.one;
            haRect.offsetMin = new Vector2(10, 0);
            haRect.offsetMax = new Vector2(-10, 0);

            var handleGO = new GameObject("Handle");
            handleGO.transform.SetParent(handleArea.transform, false);
            var hRect = handleGO.AddComponent<RectTransform>();
            hRect.sizeDelta = new Vector2(22, 22);
            var hImg = handleGO.AddComponent<Image>();
            hImg.color = KnobWhite;

            var slider = sliderGO.AddComponent<Slider>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = initialVal;
            slider.fillRect = fillRect;
            slider.handleRect = hRect;
            slider.targetGraphic = hImg;

            slider.onValueChanged.AddListener((v) =>
            {
                pctText.text = $"{Mathf.RoundToInt(v * 100f)}%";
                onChanged?.Invoke(v);
            });
        }

        private static Text CreateLabel(Transform parent, string name, string text, int size, FontStyle style, Color color,
            Vector2 pos, Vector2 sizeDelta, Font font, TextAnchor align)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchoredPosition = pos;
            rect.sizeDelta = sizeDelta;

            var t = go.AddComponent<Text>();
            t.font = font;
            t.text = text;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = color;
            t.alignment = align;
            t.raycastTarget = false;
            return t;
        }
    }
}
