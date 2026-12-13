using System;
using UnityEngine;

namespace AudioSystem
{
    /// <summary>
    /// Manages persisted user audio preferences (Master, BGM, SFX volumes and Mute)
    /// using PlayerPrefs and notifies audio controllers immediately on change.
    /// </summary>
    public class AudioSettingsController : MonoBehaviour
    {
        private const string PREFS_MASTER = "Audio_MasterVolume";
        private const string PREFS_BGM = "Audio_BGMVolume";
        private const string PREFS_SFX = "Audio_SFXVolume";
        private const string PREFS_MUTED = "Audio_Muted";

        [SerializeField, Range(0f, 1f)] private float masterVolume = 0.85f;
        [SerializeField, Range(0f, 1f)] private float bgmVolume = 0.65f;
        [SerializeField, Range(0f, 1f)] private float sfxVolume = 0.85f;
        [SerializeField] private bool isMuted = false;

        public float MasterVolume => masterVolume;
        public float BGMVolume => bgmVolume;
        public float SFXVolume => sfxVolume;
        public bool IsMuted => isMuted;

        /// <summary>Effective multiplier for BGM (Master applied via AudioListener.volume).</summary>
        public float EffectiveBGMScale => isMuted ? 0f : bgmVolume;

        /// <summary>Effective multiplier for SFX (Master applied via AudioListener.volume).</summary>
        public float EffectiveSFXScale => isMuted ? 0f : sfxVolume;

        public event Action OnSettingsChanged;

        private void Awake()
        {
            LoadPreferences();
            ApplyMasterOutput();
        }

        public void LoadPreferences()
        {
            masterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PREFS_MASTER, 0.85f));
            bgmVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PREFS_BGM, 0.65f));
            sfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PREFS_SFX, 0.85f));
            isMuted = PlayerPrefs.GetInt(PREFS_MUTED, 0) == 1;
        }

        public void SetMasterVolume(float value)
        {
            masterVolume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(PREFS_MASTER, masterVolume);
            PlayerPrefs.Save();
            ApplyMasterOutput();
            OnSettingsChanged?.Invoke();
        }

        public void SetBGMVolume(float value)
        {
            bgmVolume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(PREFS_BGM, bgmVolume);
            PlayerPrefs.Save();
            OnSettingsChanged?.Invoke();
        }

        public void SetSFXVolume(float value)
        {
            sfxVolume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(PREFS_SFX, sfxVolume);
            PlayerPrefs.Save();
            OnSettingsChanged?.Invoke();
        }

        public void SetMuted(bool muted)
        {
            isMuted = muted;
            PlayerPrefs.SetInt(PREFS_MUTED, isMuted ? 1 : 0);
            PlayerPrefs.Save();
            ApplyMasterOutput();
            OnSettingsChanged?.Invoke();
        }

        public void ToggleMute()
        {
            SetMuted(!isMuted);
        }

        private void ApplyMasterOutput()
        {
            AudioListener.volume = isMuted ? 0f : masterVolume;
        }
    }
}
