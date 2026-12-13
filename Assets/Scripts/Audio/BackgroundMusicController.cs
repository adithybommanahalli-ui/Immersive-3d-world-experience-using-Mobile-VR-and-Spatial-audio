using System.Collections;
using UnityEngine;

namespace AudioSystem
{
    /// <summary>
    /// Dual-channel background music player supporting seamless looping, smooth fade-ins,
    /// smooth fade-outs, and non-overlapping crossfades between environments.
    /// </summary>
    public class BackgroundMusicController : MonoBehaviour
    {
        private AudioSource sourceA;
        private AudioSource sourceB;
        private AudioSource activeSource;
        private AudioSource outgoingSource;

        private float activeBaseVolume = 0.35f;
        private float activeFadeEnvelope = 0f;
        private float outgoingFadeEnvelope = 0f;
        private float outgoingBaseVolume = 0f;

        private Coroutine transitionCoroutine;
        private AudioSettingsController settings;

        public AudioClip CurrentClip => activeSource != null && activeSource.isPlaying ? activeSource.clip : null;

        public void Initialize(AudioSettingsController settingsController)
        {
            settings = settingsController;
            EnsureSources();
        }

        private void EnsureSources()
        {
            if (sourceA == null) sourceA = CreateBGMChannel("BGM_ChannelA");
            if (sourceB == null) sourceB = CreateBGMChannel("BGM_ChannelB");
            if (activeSource == null) activeSource = sourceA;
        }

        private AudioSource CreateBGMChannel(string channelName)
        {
            var go = new GameObject(channelName);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = true;
            src.spatialBlend = 0f; // 2D stereo music bed
            src.priority = 0;      // Highest priority so SFX never steal BGM voice
            src.volume = 0f;
            return src;
        }

        public void PlayBGM(AudioClip clip, float baseVolume, float fadeInSeconds = 2.0f, float fadeOutSeconds = 1.5f)
        {
            EnsureSources();

            if (clip == null)
            {
                StopBGM(fadeOutSeconds);
                return;
            }

            // If same clip is already active, update volume cleanly without restarting
            if (activeSource != null && activeSource.clip == clip && activeSource.isPlaying)
            {
                activeBaseVolume = Mathf.Clamp01(baseVolume);
                ApplyVolumes();
                return;
            }

            if (transitionCoroutine != null)
                StopCoroutine(transitionCoroutine);

            transitionCoroutine = StartCoroutine(CrossfadeRoutine(clip, Mathf.Clamp01(baseVolume), fadeInSeconds, fadeOutSeconds));
        }

        public void StopBGM(float fadeOutSeconds = 1.2f)
        {
            if (transitionCoroutine != null)
                StopCoroutine(transitionCoroutine);

            transitionCoroutine = StartCoroutine(FadeOutAllRoutine(fadeOutSeconds));
        }

        private IEnumerator CrossfadeRoutine(AudioClip nextClip, float nextBaseVolume, float fadeInSec, float fadeOutSec)
        {
            // Swap active/outgoing channels
            AudioSource prev = activeSource;
            AudioSource next = (prev == sourceA) ? sourceB : sourceA;

            outgoingSource = prev;
            outgoingBaseVolume = activeBaseVolume;
            outgoingFadeEnvelope = activeFadeEnvelope;

            activeSource = next;
            activeBaseVolume = nextBaseVolume;
            activeFadeEnvelope = 0f;

            activeSource.clip = nextClip;
            activeSource.time = 0f;
            activeSource.volume = 0f;
            activeSource.Play();

            float duration = Mathf.Max(fadeInSec, fadeOutSec, 0.1f);
            float elapsed = 0f;
            float startOutEnv = outgoingFadeEnvelope;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float inT = fadeInSec > 0.01f ? Mathf.Clamp01(elapsed / fadeInSec) : 1f;
                float outT = fadeOutSec > 0.01f ? Mathf.Clamp01(elapsed / fadeOutSec) : 1f;

                activeFadeEnvelope = Mathf.SmoothStep(0f, 1f, inT);
                outgoingFadeEnvelope = Mathf.SmoothStep(startOutEnv, 0f, outT);

                if (outgoingSource != null && outT >= 1f && outgoingSource.isPlaying)
                {
                    outgoingSource.Stop();
                    outgoingSource.clip = null;
                }

                ApplyVolumes();
                yield return null;
            }

            activeFadeEnvelope = 1f;
            outgoingFadeEnvelope = 0f;
            if (outgoingSource != null && outgoingSource.isPlaying)
            {
                outgoingSource.Stop();
                outgoingSource.clip = null;
            }
            outgoingSource = null;

            ApplyVolumes();
            transitionCoroutine = null;
        }

        private IEnumerator FadeOutAllRoutine(float fadeOutSec)
        {
            float startActiveEnv = activeFadeEnvelope;
            float startOutgoingEnv = outgoingFadeEnvelope;
            float dur = Mathf.Max(fadeOutSec, 0.05f);
            float elapsed = 0f;

            while (elapsed < dur)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / dur);
                activeFadeEnvelope = Mathf.SmoothStep(startActiveEnv, 0f, t);
                outgoingFadeEnvelope = Mathf.SmoothStep(startOutgoingEnv, 0f, t);
                ApplyVolumes();
                yield return null;
            }

            StopChannel(sourceA);
            StopChannel(sourceB);
            activeFadeEnvelope = 0f;
            outgoingFadeEnvelope = 0f;
            outgoingSource = null;
            transitionCoroutine = null;
        }

        private static void StopChannel(AudioSource src)
        {
            if (src != null)
            {
                src.Stop();
                src.clip = null;
                src.volume = 0f;
            }
        }

        public void RefreshVolume()
        {
            ApplyVolumes();
        }

        private void ApplyVolumes()
        {
            float scale = settings != null ? settings.EffectiveBGMScale : 0.65f;
            if (activeSource != null)
                activeSource.volume = activeBaseVolume * activeFadeEnvelope * scale;
            if (outgoingSource != null)
                outgoingSource.volume = outgoingBaseVolume * outgoingFadeEnvelope * scale;
        }
    }
}
