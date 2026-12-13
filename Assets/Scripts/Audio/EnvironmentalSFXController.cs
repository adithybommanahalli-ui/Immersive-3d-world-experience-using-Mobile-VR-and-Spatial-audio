using System.Collections;
using UnityEngine;
using EnvironmentSystem;

namespace AudioSystem
{
    /// <summary>
    /// Coordinates Day/Night environmental sound transitions with DayNightCycleController
    /// and drives both the wide ambient bed and all SpatialAudioController emitters.
    /// </summary>
    public class EnvironmentalSFXController : MonoBehaviour
    {
        private AudioSource ambientBedSource;
        private EnvironmentAudioProfile currentProfile;
        private AudioSettingsController settings;
        private SpatialAudioController spatialController;
        private DayNightCycleController dayNightController;

        private float sceneFadeEnvelope = 0f;
        private float smoothedDayFactor = 0.85f;
        private Coroutine fadeCoroutine;

        public float CurrentDayFactor => smoothedDayFactor;

        public void Initialize(AudioSettingsController settingsCtrl, SpatialAudioController spatialCtrl)
        {
            settings = settingsCtrl;
            spatialController = spatialCtrl;

            if (ambientBedSource == null)
            {
                var bedGO = new GameObject("AmbientBed_Channel");
                bedGO.transform.SetParent(transform, false);
                ambientBedSource = bedGO.AddComponent<AudioSource>();
                ambientBedSource.playOnAwake = false;
                ambientBedSource.loop = true;
                ambientBedSource.spatialBlend = 0f;
                ambientBedSource.priority = 16;
                ambientBedSource.volume = 0f;
            }
        }

        public void BindDayNightController(DayNightCycleController controller)
        {
            dayNightController = controller;
            if (dayNightController != null)
            {
                smoothedDayFactor = dayNightController.CurrentDayFactor;
            }
        }

        public void LoadEnvironmentSFX(EnvironmentAudioProfile profile)
        {
            currentProfile = profile;
            if (dayNightController == null)
            {
                dayNightController = FindAnyObjectByType<DayNightCycleController>();
            }

            float initDay = dayNightController != null ? dayNightController.CurrentDayFactor : 0.85f;
            smoothedDayFactor = initDay;

            if (fadeCoroutine != null) StopCoroutine(fadeCoroutine);

            if (profile == null)
            {
                StopAllSFX(1.0f);
                return;
            }

            if (ambientBedSource != null)
            {
                if (profile.ambientBedClip != null)
                {
                    ambientBedSource.clip = profile.ambientBedClip;
                    ambientBedSource.time = 0f;
                    ambientBedSource.volume = 0f;
                    ambientBedSource.Play();
                }
                else
                {
                    ambientBedSource.Stop();
                    ambientBedSource.clip = null;
                }
            }

            if (spatialController != null)
            {
                spatialController.LoadSpatialSounds(profile.spatialSounds, initDay);
            }

            fadeCoroutine = StartCoroutine(FadeEnvelopeRoutine(1f, Mathf.Max(0.5f, profile.bgmFadeInSeconds * 0.85f)));
        }

        public void StopAllSFX(float fadeOutSeconds = 1.0f)
        {
            currentProfile = null;
            if (fadeCoroutine != null) StopCoroutine(fadeCoroutine);
            fadeCoroutine = StartCoroutine(FadeOutAndClearRoutine(fadeOutSeconds));
        }

        private IEnumerator FadeEnvelopeRoutine(float targetEnv, float duration)
        {
            float startEnv = sceneFadeEnvelope;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                sceneFadeEnvelope = Mathf.SmoothStep(startEnv, targetEnv, Mathf.Clamp01(elapsed / duration));
                yield return null;
            }
            sceneFadeEnvelope = targetEnv;
            fadeCoroutine = null;
        }

        private IEnumerator FadeOutAndClearRoutine(float duration)
        {
            float startEnv = sceneFadeEnvelope;
            float elapsed = 0f;
            float dur = Mathf.Max(0.05f, duration);

            while (elapsed < dur)
            {
                elapsed += Time.unscaledDeltaTime;
                sceneFadeEnvelope = Mathf.SmoothStep(startEnv, 0f, Mathf.Clamp01(elapsed / dur));
                yield return null;
            }

            sceneFadeEnvelope = 0f;
            if (ambientBedSource != null)
            {
                ambientBedSource.Stop();
                ambientBedSource.clip = null;
                ambientBedSource.volume = 0f;
            }
            if (spatialController != null)
            {
                spatialController.ClearSpatialSounds();
            }
            fadeCoroutine = null;
        }

        private void Update()
        {
            if (dayNightController == null && currentProfile != null)
            {
                dayNightController = FindAnyObjectByType<DayNightCycleController>();
            }

            float targetDay = dayNightController != null ? dayNightController.CurrentDayFactor : 0.85f;
            smoothedDayFactor = Mathf.Lerp(smoothedDayFactor, targetDay, Time.unscaledDeltaTime * 1.5f);

            float sfxScale = settings != null ? settings.EffectiveSFXScale : 0.85f;

            if (ambientBedSource != null && currentProfile != null && ambientBedSource.clip != null)
            {
                float bedBase = Mathf.Lerp(currentProfile.ambientBedNightVolume, currentProfile.ambientBedDayVolume, smoothedDayFactor);
                ambientBedSource.volume = bedBase * sfxScale * sceneFadeEnvelope;
            }

            if (spatialController != null)
            {
                spatialController.UpdateEmitters(smoothedDayFactor, sfxScale, sceneFadeEnvelope);
            }
        }
    }
}
